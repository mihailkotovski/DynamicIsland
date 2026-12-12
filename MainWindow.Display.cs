using System.Windows;
using System.Windows.Input;

namespace DynamicIsland;

public partial class MainWindow
{
    Native.Display? _display;
    readonly DelayedAction _hideAtEdge;
    const double EdgeOpenDistance = 28;
    readonly Spring _edgeShown = new(0, 300, 30), _edgePull = new(0, 440, 26);
    Point _edgeStart;
    bool _atEdge, _edgeDragged;

    bool CanHide => Settings.AutoHide && !_hovered && !_bubbleHovered
        && _grab == Grab.None && _panel == Panel.None && _transientView == null && !_dragOver
        && !_ringing && _forcedView == null && _view != View.Loading;
    bool IsConcealed => !_ringing && (_hiddenByFullscreen || _sentAway || _atEdge);

    void DisplaySettingsChanged(object? sender, EventArgs e) => Dispatcher.InvokeAsync(CenterOnScreen);

    void CenterOnScreen()
    {
        var screens = Native.Displays();
        _display = ChooseDisplay(screens, Settings.Monitor, Native.ActiveMonitor(_hwnd), _display?.Handle);
        if (_display != null) Native.CenterAtTop(_hwnd, _display);
        _glass.Place();
        if (_view == View.Modes) ModesPage.RefreshMonitor();
        CheckFullscreen();
    }

    internal static Native.Display? ChooseDisplay(Native.Display[] screens, string preference, IntPtr active, IntPtr? last)
    {
        var primary = screens.FirstOrDefault(d => d.Primary) ?? screens.FirstOrDefault();
        return preference == ModesView.Follow
            ? screens.FirstOrDefault(d => d.Handle == active)
                ?? screens.FirstOrDefault(d => d.Handle == last) ?? primary
            : screens.FirstOrDefault(d => d.Id == preference) ?? primary;
    }

    void FollowWindow()
    {
        if (Settings.Monitor != ModesView.Follow || _panel != Panel.None || _hovered || _bubbleHovered
            || EdgeZone.IsMouseOver || EdgeZone.IsMouseCaptured || _dragOver || _pickingArea) return;
        IntPtr active = Native.ActiveMonitor(_hwnd);
        if (active != IntPtr.Zero && active != _display?.Handle) CenterOnScreen();
    }

    void ModesChanged(string setting)
    {
        if (setting == nameof(Settings.Monitor)) CenterOnScreen();
        if (setting == nameof(Settings.Mode))
        {
            SyncActivities();
            SyncBackdrop();
            SyncGlass(true);
            UpdatePointerLyric();
        }
        UpdateView();
        UpdateTargets();
    }

    void RefreshMixer()
    {
        double old = MixerPage.Height;
        MixerPage.Refresh(_audio);
        if (old != MixerPage.Height && _view == View.Mixer) UpdateTargets();
    }

    void Mixer_Click(object sender, RoutedEventArgs e) => ShowPanel(Panel.Mixer);
    void Modes_Click(object sender, RoutedEventArgs e) => ShowPanel(Panel.Modes);

    void HideAtEdge()
    {
        if (!CanHide) return;
        _atEdge = true;
        UpdateTargets();
    }

    void UpdateEdge()
    {
        if (!CanHide)
        {
            _hideAtEdge.Cancel();
            _atEdge = false;
        }
        else if (!_atEdge) _hideAtEdge.Schedule(TimeSpan.FromSeconds(2));

        bool show = _atEdge && !_sentAway && !_hiddenByFullscreen;
        Root.IsHitTestVisible = !_atEdge;
        if (!show && EdgeZone.IsMouseCaptured) EdgeZone.ReleaseMouseCapture();
        EdgeZone.IsHitTestVisible = show;
        _edgeShown.Target = show ? 1 : 0;
        if (_sentAway || _hiddenByFullscreen) _edgeShown.Snap(0);
    }

    void PlaceEdge()
    {
        double shown = Math.Clamp(_edgeShown.Value, 0, 1);
        EdgeZone.SetVisible(shown > 0);
        if (shown == 0) return;
        double progress = Math.Clamp(_edgePull.Value / EdgeOpenDistance, 0, 1);
        EdgeMove.Y = _edgePull.Value - (1 - shown) * EdgeZone.Height;
        EdgeHandle.Width = 84 + 24 * progress;
        EdgeZone.Opacity = shown * (0.78 + 0.22 * progress);
    }

    void Edge_Down(object sender, MouseButtonEventArgs e)
    {
        if (!EdgeZone.CaptureMouse()) return;
        _edgeStart = e.GetPosition(this);
        _edgeDragged = false;
    }

    void Edge_Move(object sender, MouseEventArgs e)
    {
        if (!EdgeZone.IsMouseCaptured) return;
        Vector movement = e.GetPosition(this) - _edgeStart;
        _edgeDragged |= movement.Length >= DragThreshold;
        double down = Math.Max(0, movement.Y);
        _edgePull.Snap(down <= EdgeOpenDistance ? down : EdgeOpenDistance + RubberBand(down - EdgeOpenDistance, MaxPull));
        PlaceEdge();
    }

    void Edge_LostCapture(object sender, MouseEventArgs e)
    {
        _edgePull.Target = 0;
        StartShapeLoop();
    }

    void Edge_Up(object sender, MouseButtonEventArgs e)
    {
        if (!EdgeZone.IsMouseCaptured) return;
        Vector movement = e.GetPosition(this) - _edgeStart;
        EdgeZone.ReleaseMouseCapture();
        FinishEdgePull(movement, _edgeDragged);
    }

    internal void FinishEdgePull(Vector movement, bool dragged)
    {
        if (movement.Y >= EdgeOpenDistance) ToggleMenu();
        else if (!dragged && movement.Length < DragThreshold)
        {
            _atEdge = false;
            UpdateTargets();
            if (_view == View.Media) UpdateLyric(true);
        }
    }
}
