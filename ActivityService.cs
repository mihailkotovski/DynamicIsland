using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace DynamicIsland;

sealed record LiveTask(string Name, string Subtitle, string Value, int? Percent, bool IsDownload = false, bool Waiting = false);

sealed class ActivityService : IDisposable
{
    static readonly Regex Progress = new(@"(?<![\d.,])(100|[0-9]{1,2})(?:[.,]\d+)?\s*%", RegexOptions.CultureInvariant);
    static readonly Guid DownloadsId = new("374DE290-123F-4565-9164-39C4925E467B");
    static readonly TimeSpan Recent = TimeSpan.FromSeconds(30);

    delegate bool WindowCallback(IntPtr hwnd, IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback, IntPtr state);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int length);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder text, int length);
    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(in Guid id, uint flags, IntPtr token,
        [MarshalAs(UnmanagedType.LPWStr)] out string path);

    // A file held open by a browser can grow without its last-write timestamp changing.
    readonly Dictionary<string, (long Size, DateTime Seen)> _downloads = new(StringComparer.OrdinalIgnoreCase);
    FileSystemWatcher? _watcher;
    string _folder = "";
    DateTime _nextCheck;
    int _dirty = 1;
    volatile bool _disposed;

    public bool DownloadsChanged => Volatile.Read(ref _dirty) != 0;

    public void Dispose()
    {
        _disposed = true;
        Interlocked.Exchange(ref _watcher, null)?.Dispose();
    }

    void Watch(string folder)
    {
        FileSystemWatcher? watcher = null;
        try
        {
            watcher = new FileSystemWatcher(folder) { NotifyFilter = NotifyFilters.FileName };
            watcher.Filters.Add("*.crdownload");
            watcher.Filters.Add("*.part");
            watcher.Filters.Add("*.download");
            watcher.Created += Changed;
            watcher.Deleted += Changed;
            watcher.Renamed += Changed;
            watcher.Error += (_, _) =>
            {
                if (Interlocked.CompareExchange(ref _watcher, null, watcher) == watcher) watcher.Dispose();
                Interlocked.Exchange(ref _dirty, 1);
            };
            watcher.EnableRaisingEvents = true;
            Interlocked.Exchange(ref _watcher, watcher)?.Dispose();
            // The UI can turn off monitoring while the worker is opening the folder.
            if (_disposed) Interlocked.Exchange(ref _watcher, null)?.Dispose();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            watcher?.Dispose();
        }
    }

    void Changed(object sender, FileSystemEventArgs e) => Interlocked.Exchange(ref _dirty, 1);

    public LiveTask[] Read()
    {
        var tasks = new List<LiveTask>();
        var caption = new StringBuilder(512);
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || GetClassName(hwnd, caption, caption.Capacity) == 0) return true;
            string kind = caption.ToString();
            if (kind is not ("OperationStatusWindow" or "#32770" or "WinRAR")) return true;
            if (GetWindowText(hwnd, caption, caption.Capacity) == 0 || !caption.ToString().Contains('%')) return true;
            GetWindowThreadProcessId(hwnd, out uint id);
            try
            {
                using var owner = Process.GetProcessById((int)id);
                if (FromCaption(owner.ProcessName, caption.ToString()) is { } task) tasks.Add(task);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
            return true;
        }, IntPtr.Zero);

        try
        {
            DateTime now = DateTime.UtcNow;
            string folder = _folder;
            if (now >= _nextCheck && SHGetKnownFolderPath(in DownloadsId, 0x4000, IntPtr.Zero, out var current) == 0)
                folder = current;
            if (folder.Length > 0) tasks.AddRange(Downloads(folder, now));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return tasks.ToArray();
    }

    internal static LiveTask? FromCaption(string process, string caption)
    {
        string app = process.ToLowerInvariant();
        string? title = app switch
        {
            "explorer" => "Файлы",
            "7zg" or "7zfm" => "7-Zip",
            "winrar" => "WinRAR",
            "idman" or "fdm" => "Загрузка",
            _ => null,
        };
        Match match = Progress.Match(caption);
        if (title == null || !match.Success) return null;
        int progress = int.Parse(match.Groups[1].Value);
        return new(title, caption, progress + "%", progress, IsDownload: app is "idman" or "fdm");
    }

    internal IEnumerable<LiveTask> Downloads(string folder, DateTime now)
    {
        bool dirty = Interlocked.Exchange(ref _dirty, 0) != 0;
        if (_folder != folder)
        {
            Interlocked.Exchange(ref _watcher, null)?.Dispose();
            _folder = folder;
            _downloads.Clear();
            _nextCheck = default;
        }
        if (_watcher == null && (now >= _nextCheck || dirty)) Watch(folder);
        if (_watcher == null || now >= _nextCheck || dirty)
        {
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles())
            {
                if (file.Extension.ToLowerInvariant() is ".crdownload" or ".part" or ".download")
                    _downloads.TryAdd(file.Name, (file.Length, file.LastWriteTimeUtc));
            }
            if (now >= _nextCheck) _nextCheck = now + Recent;
        }
        foreach (string name in _downloads.Keys.ToArray())
        {
            var file = new FileInfo(Path.Combine(folder, name));
            if (!file.Exists)
            {
                _downloads.Remove(name);
                continue;
            }
            var previous = _downloads[name];
            DateTime changed = previous.Size != file.Length ? now : file.LastWriteTimeUtc;
            if (previous.Seen > changed) changed = previous.Seen;
            _downloads[file.Name] = (file.Length, changed);
            if (now - changed > Recent) continue;
            double megabytes = file.Length / 1048576d;
            string size = megabytes < 1 ? $"{file.Length / 1024} КБ" :
                megabytes < 1024 ? $"{megabytes:0.#} МБ" : $"{megabytes / 1024:0.#} ГБ";
            bool waiting = now - changed > TimeSpan.FromSeconds(5);
            yield return new(Path.GetFileNameWithoutExtension(file.Name), waiting ? "Нет новых данных" : "Загрузка",
                size, null, IsDownload: true, Waiting: waiting);
        }
    }
}
