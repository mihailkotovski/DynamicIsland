using System.Windows;
using System.Windows.Input;

namespace DynamicIsland;

public partial class MainWindow
{
    Native.Display? _display;
    readonly DelayedAction _hideAtEdge;
    bool _atEdge;

    bool CanHide => Settings.AutoHide && !_hovered && !_bubbleHovered && !EdgeZone.IsMouseOver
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
        if (Settings.Monitor != ModesView.Follow || _panel != Panel.None || _hovered || _bubbleHovered || _dragOver || _pickingArea) return;
        IntPtr active = Native.ActiveMonitor(_hwnd);
        if (active != IntPtr.Zero && active != _display?.Handle) CenterOnScreen();
    }

    void ModesChanged(string setting)
    {
        if (setting == nameof(Settings.Monitor)) CenterOnScreen();
        if (setting is nameof(Settings.Activities) or nameof(Settings.GameMode)) SyncActivities();
        if (setting == nameof(Settings.GameMode))
        {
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

        EdgeZone.SetVisible(Settings.AutoHide && (_atEdge || EdgeZone.IsMouseOver) && !_sentAway && !_hiddenByFullscreen && _panel == Panel.None);
        EdgeZone.Height = _atEdge ? 4 : Math.Max(4, Settings.Gap + 1);
    }

    void EdgeHover(object sender, MouseEventArgs e)
    {
        UpdateTargets();
        if (!_atEdge && _view == View.Media) UpdateLyric(true);
    }
}
