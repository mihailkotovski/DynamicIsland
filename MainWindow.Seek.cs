using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static DynamicIsland.Motion;

namespace DynamicIsland;

public partial class MainWindow
{
    const double SeekTrackWidth = 260;
    const double SeekHeight = 6, SeekDragHeight = 12, MinSeekHeight = 2;
    const double SeekSettledFraction = 0.02;
    const double SeekHoldSeconds = 1;
    const int NoSeconds = -1;
    const string NoTime = "–:––";

    readonly Spring _seekFill = new(0, 170, 26), _seekHeight = new(SeekHeight, 420, 26);
    readonly FrameLoop _seekLoop;
    bool _scrubbing;
    double _scrubFraction, _scrubHeldUntil;
    (int At, int Left) _seekLabel = (NoSeconds, NoSeconds);
    LyricsService.Line[] _seekLinesFrom = [];
    TimeSpan _seekLinesSpan;
    bool _seekLined;
    (TimeSpan Position, TimeSpan Duration, double Progress, bool Counted) _lastSeekState;

    (TimeSpan, TimeSpan, double, bool) SeekState => (_media.Position, _media.Duration, _media.Progress, _media.HasBarPosition);

    void RefreshSeek()
    {
        if (!IsConcealed && !_seekLoop.Running && (_media.IsPlaying || SeekState != _lastSeekState ||
            !ReferenceEquals(_playerLines, _seekLinesFrom))) _seekLoop.Start();
    }

    void WakeSeek()
    {
        if (_view == View.MediaBig && !IsConcealed) _seekLoop.Start();
    }

    void StartSeekLoop()
    {
        _seekFill.Value = _seekFill.Velocity = 0;
        _seekLoop.Start();
    }

    bool AdvanceSeek(double dt)
    {
        if (_view == View.Karaoke && !_scrubbing)
        {
            if (IsConcealed || !_media.IsPlaying) return false;
            KaraokePage.Fill(LyricTime);
            return true;
        }
        if ((_view != View.MediaBig || IsConcealed) && !_scrubbing) return false;

        double now = _clock.Elapsed.TotalSeconds;
        TimeSpan duration = _media.Duration;
        bool known = duration.TotalSeconds >= 1;
        bool counted = known || _media.HasBarPosition;
        double played = _media.Progress;
        if (!_scrubbing && now < _scrubHeldUntil && Math.Abs(played - _scrubFraction) < SeekSettledFraction) _scrubHeldUntil = 0;
        double shown = _scrubbing || now < _scrubHeldUntil ? _scrubFraction : played;

        double track = SeekArea.ActualWidth > 0 ? SeekArea.ActualWidth : SeekTrackWidth;
        _seekFill.Target = track * shown;
        _seekHeight.Target = _scrubbing ? SeekDragHeight : SeekHeight;
        bool moving = _seekFill.Advance(dt) | _seekHeight.Advance(dt);
        MarkLineStarts(duration);
        double? pointer = SeekArea.IsMouseOver || _scrubbing ? Mouse.GetPosition(SeekArea).X : null;
        if (!_seekLined || SeekPlain.Opacity > 0) moving |= AdvanceBar(SeekPlain);
        if (_seekLined || SeekLines.Opacity > 0) moving |= AdvanceBar(SeekLines);
        FillSungLine();
        AdvancePlayerLyrics(now, dt);

        TimeSpan at = known ? duration * shown : _media.Position;
        var label = counted ? ((int)at.TotalSeconds, known ? (int)(duration - at).TotalSeconds : NoSeconds) : (NoSeconds, NoSeconds);
        if (label != _seekLabel)
        {
            _seekLabel = label;
            PosText.Text = counted ? FormatTime(at) : NoTime;
            RemText.Text = known ? "-" + FormatTime(duration - at) : NoTime;
        }
        if (moving || _media.IsPlaying || _scrubbing || now < _scrubHeldUntil || _playerScrolling) return true;
        _lastSeekState = SeekState;
        return false;

        bool AdvanceBar(LineBar bar)
        {
            bar.Thickness = Math.Max(_seekHeight.Value, MinSeekHeight);
            bar.Fill = Math.Clamp(_seekFill.Value, 0, track);
            return bar.Advance(dt, pointer, Settings.SeekHover);
        }
    }

    void MarkLineStarts(TimeSpan duration)
    {
        if (ReferenceEquals(_playerLines, _seekLinesFrom) && duration == _seekLinesSpan) return;

        _seekLinesFrom = _playerLines;
        _seekLinesSpan = duration;
        double seconds = duration.TotalSeconds;
        SeekLines.SetLines(seconds < 1 ? [] : _playerLines.Select(line => line.Time.TotalSeconds / seconds).ToArray(),
            _playerLines.Select(line => line.Text).ToArray());
        SyncSeekStyle(true);
    }

    void SyncSeekStyle(bool animate)
    {
        bool lined = Settings.LineBar && SeekLines.HasMarks;
        if (lined == _seekLined) return;

        _seekLined = lined;
        WakeSeek();
        Duration time = Ms(animate ? 260 : 0);
        SeekLines.BeginAnimation(OpacityProperty, new DoubleAnimation(lined ? 1 : 0, time));
        SeekPlain.BeginAnimation(OpacityProperty, new DoubleAnimation(lined ? 0 : 1, time));
    }

    static string FormatTime(TimeSpan t) =>
        t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

    double SeekFraction(MouseEventArgs e)
    {
        double x = e.GetPosition(SeekArea).X;
        if (_seekLined) x = SeekLines.Snap(x);
        return Math.Clamp(x / SeekArea.ActualWidth, 0, 1);
    }

    void Seek_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (SeekArea.ActualWidth <= 0 || !_media.Seekable) return;

        _scrubbing = true;
        WakeSeek();
        _scrubFraction = SeekFraction(e);
        _seekFill.Tune(900, 60);
        PosText.Foreground = RemText.Foreground = Brushes.White;
        SeekArea.CaptureMouse();
    }

    void Seek_MouseMove(object sender, MouseEventArgs e)
    {
        WakeSeek();
        if (_scrubbing) _scrubFraction = SeekFraction(e);
    }

    void Seek_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!_scrubbing) return;

        EndScrub();
        _scrubHeldUntil = _clock.Elapsed.TotalSeconds + SeekHoldSeconds;
        _media.Seek(_scrubFraction);
        SeekArea.ReleaseMouseCapture();
    }

    void Seek_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (_scrubbing) EndScrub();
    }

    void EndScrub()
    {
        _scrubbing = false;
        _seekFill.Tune(170, 26);
        PosText.Foreground = RemText.Foreground = _dim;
    }
}
