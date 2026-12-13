using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace DynamicIsland;

public partial class ActivityIndicator : UserControl
{
    readonly FrameLoop _loop;
    double _phase;

    public ActivityIndicator()
    {
        InitializeComponent();
        _loop = new FrameLoop(Advance);
        IsVisibleChanged += (_, _) => UpdateMotion();
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is LiveTask task)
            {
                Progress.SetVisible(task.Percent.HasValue);
                Download.SetVisible(task.IsDownload);
                ArrowScale.ScaleX = ArrowScale.ScaleY = task.Percent.HasValue ? 0.62 : 1;
                if (task.Percent is int percent)
                {
                    double target = percent / 100d;
                    double from = Progress.Progress;
                    Progress.BeginAnimation(Ring.ProgressProperty, null);
                    Progress.Progress = target;
                    if (IsVisible && SystemParameters.ClientAreaAnimation &&
                        e.OldValue is LiveTask { Percent: int } old && old.Name == task.Name && target > from)
                        Progress.BeginAnimation(Ring.ProgressProperty, new DoubleAnimation(from, target, Motion.Ms(300)));
                }
            }
            if (Moving(e.OldValue) != Moving(e.NewValue)) UpdateMotion();
        };
    }

    static bool Moving(object? task) => task is LiveTask { IsDownload: true, Waiting: false, Percent: not 100 };

    void UpdateMotion()
    {
        if (IsVisible && SystemParameters.ClientAreaAnimation && Moving(DataContext))
        {
            _loop.Start();
            return;
        }
        _loop.Stop();
        _phase = 0;
        Pose();
    }

    internal bool Advance(double dt)
    {
        _phase = (_phase + dt) % 1;
        Pose();
        return true;
    }

    void Pose()
    {
        // The tip leads the shaft into the dive and out of the rebound.
        double tip = -2.9 * Pulse(0, .27, .46) + 3.2 * Pulse(.27, .46, .74) - Pulse(.46, .74, 1);
        double tail = -1.6 * Pulse(0, .34, .53) + 4 * Pulse(.34, .53, .78) - .6 * Pulse(.53, .78, 1);
        double stretch = (tip - tail) / 11;
        ArrowMove.Y = tip;
        ArrowStretch.ScaleY = 1 + stretch;
        ArrowStretch.ScaleX = 1 - .5 * stretch;

        double impact = Pulse(.43, .535, .7) - .32 * Pulse(.535, .7, .92);
        TrayMove.Y = 1.6 * impact;
        TrayStretch.ScaleX = 1 + .11 * impact;
        TrayStretch.ScaleY = 1 - .22 * impact;
    }

    double Pulse(double start, double peak, double end)
    {
        if (_phase <= start || _phase >= end) return 0;
        double t = _phase < peak ? (_phase - start) / (peak - start) : (end - _phase) / (end - peak);
        return t * t * (3 - 2 * t);
    }
}
