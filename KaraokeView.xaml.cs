using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DynamicIsland;

public partial class KaraokeView : UserControl
{
    const double EdgeFade = 44;
    const double InactiveOpacity = 0.48;

    sealed class Row : Button
    {
        public readonly TranslateTransform Shift = new();
        public readonly Spring Offset = LyricMotion.ScrollSpring();
        public double Delay;
        public double Top => VisualTreeHelper.GetOffset(this).Y;

        public Row() => RenderTransform = Shift;
    }

    readonly List<Row> _wave = [];
    readonly Spring _offset = LyricMotion.ScrollSpring();
    double Limit => Math.Max(0, Rows.ActualHeight - Scroll.ActualHeight);
    readonly FrameLoop _loop;
    bool _snapScroll;
    TimeSpan _start, _length;
    LyricsService.Line[] _lines = [];
    int _current = -1;
    long _manualUntil;
    bool _canSeek, _effects;
    public event Action? Back;
    public event Action<TimeSpan>? Seek;

    public KaraokeView()
    {
        InitializeComponent();
        Rows.FollowRowMotion = true;
        _loop = new FrameLoop(Step);
        Scroll.SizeChanged += (_, _) => RefreshEdges();
        Rows.SizeChanged += (_, _) => RefreshEdges();
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) { _loop.Stop(); _manualUntil = 0; }
            else
            {
                _snapScroll = true;
                Dispatcher.InvokeAsync(() => { if (IsVisible) FollowCurrent(); }, System.Windows.Threading.DispatcherPriority.Loaded);
            }
        };
    }

    internal void ReleaseRows()
    {
        _loop.Stop();
        ResetWave();
        _current = -1;
        _lines = [];
        Rows.Children.Clear();
    }

    internal void Update(string name, bool seekable, bool pending, TimeSpan duration,
        TimeSpan at, int current, LyricsService.Line[] lines)
    {
        Track.Text = name;
        Empty.SetVisible(lines.Length == 0);
        Empty.Text = pending ? "Ищу текст…" : "Нет синхронного текста";
        if (!ReferenceEquals(_lines, lines) || _canSeek != seekable || _effects != Settings.LyricEffects)
        {
            _current = -1;
            _canSeek = seekable;
            _effects = Settings.LyricEffects;
            _lines = lines;
            ResetWave();
            Rows.Children.Clear();
            _manualUntil = 0;
            _snapScroll = true;
            _offset.Snap(0);
            PlaceRows();
            double scale = LyricMotion.RestScale;
            foreach (var line in lines)
            {
                var label = new Lyric(line.Text, karaoke: true)
                {
                    Opacity = InactiveOpacity,
                    RenderTransformOrigin = new Point(0, 0.5),
                    RenderTransform = new ScaleTransform(scale, scale),
                    Margin = new Thickness(0, 7, 0, 7),
                };
                var button = new Row
                {
                    Style = (Style)FindResource("RowButton"), Height = double.NaN, Content = label,
                    Tag = line.Time, Cursor = _canSeek ? Cursors.Hand : Cursors.Arrow,
                };
                button.Click += Line_Click;
                Rows.Children.Add(button);
            }
            if (IsVisible) Scroll.UpdateLayout();
        }

        if (_current != current)
        {
            if (_current >= 0) Highlight(_current, false);
            _current = current;
            if (current >= 0) Highlight(current, true);
            if (_manualUntil == 0 && IsVisible) FollowCurrent(wave: true);
        }
        if (_manualUntil > 0 && Environment.TickCount64 >= _manualUntil) FollowCurrent();
        Hint.Text = _manualUntil > 0 ? "Вернуться к текущей строке"
            : !_canSeek ? "Перемотка недоступна" : "Нажмите на строку для перехода";
        Follow.SetVisible(lines.Length > 0);
        if (current < 0) return;
        var end = current + 1 < lines.Length ? lines[current + 1].Time : duration;
        _start = lines[current].Time;
        _length = TimeSpan.FromSeconds(Math.Max(0.3, (end - _start).TotalSeconds));
        Fill(at);
    }

    Lyric Label(int index) => (Lyric)((Button)Rows.Children[index]).Content;

    internal void Fill(TimeSpan at)
    {
        if (_current >= 0) Label(_current).Progress = Math.Clamp((at - _start) / _length, 0, 1);
    }

    void Highlight(int index, bool active)
    {
        Lyric line = Label(index);
        var duration = Motion.Ms(!IsVisible || _snapScroll ? 0 : LyricMotion.FadeMs);
        LyricMotion.Highlight(line, (ScaleTransform)line.RenderTransform, active, duration, InactiveOpacity, 0.64);
    }

    internal void FollowCurrent(bool wave = false)
    {
        _manualUntil = 0;
        double target = 0;
        if (_current >= 0)
        {
            var row = (Row)Rows.Children[_current];
            target = row.Top + (row.ActualHeight - Scroll.ActualHeight) / 2;
        }
        target = Math.Clamp(target, 0, Limit);
        if (_snapScroll)
        {
            _snapScroll = false;
            ResetWave();
            _offset.Snap(target);
            PlaceRows();
            return;
        }

        // Long seeks move the list together so staggered rows can't overlap.
        if (!wave || Math.Abs(target - _offset.Value) >= Scroll.ActualHeight / 2)
            ReleaseWave();
        else if (target != _offset.Target) StartWave(target);
        _offset.Target = target;
        _loop.Start();
    }

    void StartWave(double target)
    {
        ReleaseWave();
        bool up = target > _offset.Value;
        double top = Math.Min(target, _offset.Value);
        double bottom = Math.Max(target, _offset.Value) + Scroll.ActualHeight;
        for (int i = 0; i < Rows.Children.Count; i++)
        {
            var row = (Row)Rows.Children[i];
            if (row.Top > bottom) break;
            if (row.Top + row.ActualHeight < top) continue;
            double delay = LyricMotion.Delay(i, _current, up);
            if (delay == 0) continue;
            if (!_wave.Contains(row))
            {
                row.Offset.Snap(_offset.Value);
                _wave.Add(row);
            }
            row.Delay = delay;
        }
    }

    void ReleaseWave()
    {
        foreach (var row in _wave) row.Delay = 0;
    }

    void ResetWave()
    {
        foreach (var row in _wave) row.Shift.Y = 0;
        _wave.Clear();
    }

    internal bool Step(double dt)
    {
        bool moving = _offset.Advance(dt);
        foreach (var row in _wave)
        {
            // Continue toward the previous target until the new wave reaches this row.
            double wait = Math.Min(dt, row.Delay);
            if (wait > 0) row.Offset.Advance(wait);
            row.Delay -= wait;
            double elapsed = dt - wait;
            if (elapsed > 0)
            {
                row.Offset.Target = _offset.Target;
                moving |= row.Offset.Advance(elapsed);
            }
            else moving = true;
            row.Shift.Y = _offset.Value - row.Offset.Value;
        }
        if (!moving) ResetWave();
        PlaceRows();
        return moving;
    }

    void PlaceRows()
    {
        ScrollMove.Y = -Math.Clamp(_offset.Value, 0, Limit);
        RefreshEdges();
    }

    internal void RefreshEdges()
    {
        double height = Scroll.ActualHeight;
        if (height <= 0) return;
        // Keep text and hover in the same fade, only where more lyrics are hidden.
        double fade = Math.Min(EdgeFade, height / 2);
        EdgeMask.EndPoint = new Point(0, height);
        EdgeMask.GradientStops[1].Offset = Math.Clamp(-ScrollMove.Y, 0, fade) / height;
        EdgeMask.GradientStops[2].Offset = 1 - Math.Clamp(Limit + ScrollMove.Y, 0, fade) / height;
    }

    void Scroll_Wheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        ScrollBy(-Math.Sign(e.Delta) * 90);
    }

    internal void ScrollBy(double distance)
    {
        double target = Math.Clamp(_offset.Target + distance, 0, Limit);
        if (target == _offset.Target) return;
        ReleaseWave();
        _manualUntil = Environment.TickCount64 + 5000;
        _offset.Target = target;
        _loop.Start();
    }

    void Line_Click(object sender, RoutedEventArgs e)
    {
        if (!_canSeek) return;
        _manualUntil = 0;
        if (Rows.Children.IndexOf((Button)sender) == _current) FollowCurrent();
        Seek?.Invoke((TimeSpan)((Button)sender).Tag);
    }

    void Follow_Click(object sender, RoutedEventArgs e) => FollowCurrent();
    void Back_Click(object sender, RoutedEventArgs e) => Back?.Invoke();
}
