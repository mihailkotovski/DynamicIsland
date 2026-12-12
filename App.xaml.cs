using System.Diagnostics;
using System.IO;
using System.Windows;

namespace DynamicIsland;

public partial class App : Application
{
    const string InstanceName = "DynamicIsland.SingleInstance";
    const string LogFileName = "DynamicIsland.log";
    static readonly TimeSpan PredecessorExitTimeout = TimeSpan.FromSeconds(10);

    Mutex? _mutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        _mutex = new Mutex(true, InstanceName, out bool isOnlyInstance);
        if (!isOnlyInstance && e.Args.Contains(Updater.RestartedFlag)) isOnlyInstance = WaitForPredecessor(_mutex);
        if (!isOnlyInstance)
        {
            Shutdown();
            return;
        }

        string[] eArgs = e.Args;
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            Log(args.Exception);
            args.Handled = true;
        };
        try
        {
            var window = new MainWindow();
            window.ContentRendered += OnFirstRender;
            window.Show();
        }
        catch (Exception ex)
        {
            Log(ex);
            Shutdown(1);
        }

        void OnFirstRender(object? sender, EventArgs e)
        {
            ((Window)sender!).ContentRendered -= OnFirstRender;
            if (eArgs is [Updater.RestartedFlag, var id] && Guid.TryParseExact(id, "N", out _)
                && EventWaitHandle.TryOpenExisting(ReadyName(id), out var ready))
            {
                using (ready) ready.Set();
            }
            Updater.CleanUp();
        }
    }

    static string ReadyName(string id) => "DynamicIsland.Ready." + id;

    internal async Task StartReplacementAsync(string path)
    {
        string id = Guid.NewGuid().ToString("N");
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, ReadyName(id));
        using var process = Process.Start(new ProcessStartInfo(path)
        {
            UseShellExecute = false,
            ArgumentList = { Updater.RestartedFlag, id },
        }) ?? throw new IOException("Windows did not start the update.");

        // The successor must be able to acquire the mutex before showing its first frame.
        _mutex!.ReleaseMutex();
        bool exited = await Task.Run(() =>
        {
            long started = Environment.TickCount64;
            while (!ready.WaitOne(100))
            {
                if (process.HasExited) return true;
                if (Environment.TickCount64 - started > 15000) break;
            }
            return false;
        });
        if (!exited) return;
        WaitForPredecessor(_mutex);
        throw new IOException("The update exited before its first frame.");
    }

    public static void Log(Exception ex)
    {
        try
        {
            File.AppendAllText(Path.Combine(Path.GetTempPath(), LogFileName),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch { }
    }

    static bool WaitForPredecessor(Mutex mutex)
    {
        try { return mutex.WaitOne(PredecessorExitTimeout); }
        catch (AbandonedMutexException) { return true; }
    }
}
