using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace DynamicIsland;

sealed record LiveTask(string Name, string Subtitle, string Value, int? Percent, bool IsDownload = false, bool Waiting = false);

sealed class ActivityService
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
            if (SHGetKnownFolderPath(in DownloadsId, 0x4000, IntPtr.Zero, out string folder) == 0)
                tasks.AddRange(Downloads(folder, DateTime.UtcNow));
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
        var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles())
        {
            if (file.Extension.ToLowerInvariant() is not (".crdownload" or ".part" or ".download")) continue;
            present.Add(file.Name);
            DateTime changed = file.LastWriteTimeUtc;
            if (_downloads.TryGetValue(file.Name, out var previous))
            {
                if (previous.Size != file.Length) changed = now;
                else if (previous.Seen > changed) changed = previous.Seen;
            }
            _downloads[file.Name] = (file.Length, changed);
            if (now - changed > Recent) continue;
            double megabytes = file.Length / 1048576d;
            string size = megabytes < 1 ? $"{file.Length / 1024} КБ" :
                megabytes < 1024 ? $"{megabytes:0.#} МБ" : $"{megabytes / 1024:0.#} ГБ";
            bool waiting = now - changed > TimeSpan.FromSeconds(5);
            yield return new(Path.GetFileNameWithoutExtension(file.Name), waiting ? "Нет новых данных" : "Загрузка",
                size, null, IsDownload: true, Waiting: waiting);
        }
        foreach (string key in _downloads.Keys.Where(k => !present.Contains(k)).ToArray()) _downloads.Remove(key);
    }
}
