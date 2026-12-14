using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;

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
            _activityService.Dispose();
            _activityService = new ActivityService();
            ShowActivities([]);
            return;
        }
        _ = ScanActivities();
        ShowActivities(_activities);
    }

    async Task ScanActivities()
    {
        if (_scanning || (_clock.ElapsedMilliseconds < _nextScan && !_activityService.DownloadsChanged)) return;
        _scanning = true;
        int version = _scanVersion;
        try
        {
            var tasks = await Task.Run(_activityService.Read);
            if (version != _scanVersion || _activities.SequenceEqual(tasks)) return;
            ShowActivities(tasks);
            UpdateView();
        }
        catch (Exception ex) { App.Log(ex); }
        finally
        {
            _scanning = false;
            if (version == _scanVersion)
                _nextScan = _clock.ElapsedMilliseconds + (Settings.Economy ? 4500 : HasActivity ? 800 : 1800);
        }
    }

    void RefreshActivityCount() => ActivityCount.Text = HasActivity ? _activities.Length.ToString() :
        !Settings.Activities ? "Выкл" : Settings.GameMode ? "Пауза" : "Вкл";

    internal void ShowActivities(LiveTask[] tasks)
    {
        _activities = tasks;
        if (_views.ContainsKey(View.Settings)) RefreshActivityCount();
        if (_views.ContainsKey(View.Activities)) ActivitiesPage.Refresh(_activities);
        if (_view == View.Activities) UpdateTargets();
        var task = _activities.FirstOrDefault();
        LiveIndicator.DataContext = MediaIndicator.DataContext = task;
        string help = task == null ? "" : $"{task.Name} · {task.Value}\n{task.Subtitle}";
        AutomationProperties.SetHelpText(ActivityHit, help);
        AutomationProperties.SetHelpText(ActivityView, help);
        if (task == null) return;
        LiveName.Text = task.Name;
        LiveMore.Text = _activities.Length > 1 ? "+" + (_activities.Length - 1) : "";
        LiveValue.Text = task.Value;
    }
}
