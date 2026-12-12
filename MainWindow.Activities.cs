using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using static DynamicIsland.Motion;

namespace DynamicIsland;

public partial class MainWindow
{
    ActivityService _activityService = new();
    LiveTask[] _activities = [];
    bool _scanning;
    int _scanVersion;
    long _nextScan;

    bool HasActivity => _activities.Length > 0;
    bool ShowingActivityRing => HasActivity && _view == View.Media;

    void Activities_Click(object sender, RoutedEventArgs e) => ShowPanel(Panel.Activities);

    void ActivityRing_Down(object sender, MouseButtonEventArgs e) => e.Handled = true;

    void ActivityRing_Click(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        CancelGrab();
        SelectPanel(Panel.Activities);
        UpdateView();
    }

    void SyncActivities()
    {
        _scanVersion++;
        _nextScan = 0;
        if (!Settings.Activities || Settings.GameMode)
        {
            _activities = [];
            _activityService = new ActivityService();
        }
        else _ = ScanActivities();
        ShowActivities();
    }

    async Task ScanActivities()
    {
        if (_scanning || _clock.ElapsedMilliseconds < _nextScan) return;
        _scanning = true;
        int version = _scanVersion;
        try
        {
            var tasks = await Task.Run(_activityService.Read);
            if (version != _scanVersion || _activities.SequenceEqual(tasks)) return;
            _activities = tasks;
            ShowActivities();
            UpdateView();
        }
        catch (Exception ex) { App.Log(ex); }
        finally
        {
            _scanning = false;
            _nextScan = _clock.ElapsedMilliseconds + (Settings.Economy ? 4500 : HasActivity ? 800 : 1800);
        }
    }

    void ShowActivities()
    {
        ActivityCount.Text = HasActivity ? _activities.Length.ToString() : Settings.Activities ? "" : "Выкл";
        ActivitiesPage.Refresh(_activities);
        if (_view == View.Activities) UpdateTargets();
        if (!HasActivity) return;
        var task = _activities[0];
        LiveName.Text = task.Title + (_activities.Length > 1 ? "  +" + (_activities.Length - 1) : "");
        LiveValue.Text = task.Value;
        ActivityHit.ToolTip = task.Title + " · " + task.Value;
        LiveDownload.SetVisible(task.Percent == null);
        ActivityDownload.SetVisible(task.Percent == null);
        LiveRing.SetVisible(task.Percent != null);
        ActivityRing.SetVisible(task.Percent != null);
        if (task.Percent is not int percent) return;
        var fill = new DoubleAnimation(percent / 100d, Ms(300));
        LiveRing.BeginAnimation(Ring.ProgressProperty, fill);
        ActivityRing.BeginAnimation(Ring.ProgressProperty, fill);
    }
}
