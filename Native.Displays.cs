using System.Runtime.InteropServices;
using System.Windows;

namespace DynamicIsland;

static partial class Native
{
    internal sealed record Display(IntPtr Handle, string Id, Int32Rect Bounds, bool Primary)
    {
        public string Label => $"Экран {Id.Replace(@"\\.\DISPLAY", "")} · {Bounds.Width}×{Bounds.Height}";
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MonitorDetails
    {
        public int Size;
        public RECT Bounds, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
    }

    delegate bool MonitorCallback(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);

    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorCallback callback, IntPtr data);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode)]
    static extern bool GetMonitorDetails(IntPtr monitor, ref MonitorDetails info);

    public static Display[] Displays()
    {
        var list = new List<Display>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) =>
        {
            var info = new MonitorDetails { Size = Marshal.SizeOf<MonitorDetails>() };
            if (GetMonitorDetails(monitor, ref info))
            {
                RECT box = info.Bounds;
                list.Add(new(monitor, info.Name, new(box.Left, box.Top, box.Right - box.Left, box.Bottom - box.Top),
                    (info.Flags & MONITORINFOF_PRIMARY) != 0));
            }
            return true;
        }, IntPtr.Zero);
        return list.OrderBy(d => d.Id).ToArray();
    }

    public static IntPtr ActiveMonitor(IntPtr self)
    {
        var window = GetForegroundWindow();
        return window == self || window == IntPtr.Zero || window == GetShellWindow() || IsToolWindow(window)
            ? IntPtr.Zero : MonitorFromWindow(window, MONITOR_DEFAULTTONEAREST);
    }

    public static void CenterAtTop(IntPtr hwnd, Display display)
    {
        if (!GetWindowRect(hwnd, out RECT window)) return;
        Int32Rect bounds = display.Bounds;
        int x = bounds.X + (bounds.Width - (window.Right - window.Left)) / 2;
        if (window.Left != x || window.Top != bounds.Y)
            SetWindowPos(hwnd, IntPtr.Zero, x, bounds.Y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }
}
