using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static DynamicIsland.Shades;

namespace DynamicIsland;

// Draw only the features. The island keeps its own surface, glass, rim and hit area.
public sealed class BassMascot : FrameworkElement
{
    internal const double FaceInset = 36;
    internal readonly record struct Pose(Rect Pill, double Gap, double Music, double Clock, double Gaze,
        double Sleep, double Blink, double Smile, PullLayout Pull = default, BassGesture.Frame Gesture = default);

    internal readonly record struct PullLayout(double Stack, double Lift, double Zoom)
    {
        internal static PullLayout FromHeight(double height)
        {
            double extra = Math.Max(0, height - 34);
            // Separate the two rows vertically before bringing both to the center.
            double t = Math.Clamp((extra - 6) / 14, 0, 1);
            double stack = t * t * (3 - 2 * t);
            double lift = Math.Min(extra * .85, height * .19);
            return new(stack, lift, stack * Math.Min(extra / 66, 1));
        }
    }

    static readonly Brush Ice = Frozen(new LinearGradientBrush(Colors.White, Color.FromRgb(144, 212, 255), 90));
    static readonly Brush EarBlue = Frozen(new SolidColorBrush(Color.FromRgb(105, 166, 242)));
    static readonly Pen EarEdge = Frozen(new Pen(new LinearGradientBrush(
        Color.FromRgb(211, 226, 249), Color.FromRgb(69, 84, 119), 90), .95) { LineJoin = PenLineJoin.Round });
    static readonly Pen Whisker = Stroke(White(.62), 1.25);
    static readonly Pen Lip = Stroke(Brushes.White, 1.65);
    static readonly Pen Lid = Stroke(Brushes.White, 2.15);
    static readonly Geometry Mouth = Frozen(Geometry.Parse("M-4.3 6 Q-2.15 9.2 0 6 Q2.15 9.2 4.3 6"));
    static readonly Geometry Closed = Frozen(Geometry.Parse("M-14 0 Q-10 4.5 -6 0 M6 0 Q10 4.5 14 0"));
    static readonly Geometry Happy = Frozen(Geometry.Parse("M-14 0 Q-10 -5 -6 0 M6 0 Q10 -5 14 0"));
    static readonly Geometry Heart = Frozen(Geometry.Parse("M0 3 C-8 -2 -3 -6 0 -3 C3 -6 8 -2 0 3"));
    static readonly Brush Pink = Frozen(new SolidColorBrush(Color.FromRgb(255, 119, 161)));
    static readonly Geometry Shell = Frozen(Geometry.Parse("M-14 .5 L-2 -7.25 Q.4 -8.45 1 -6.5 L3.5 .5"));
    static readonly Geometry Inner = Frozen(Geometry.Parse("M-8 .2 L-1.2 -4.5 L.5 .2 Z"));

    static Pen Stroke(Brush brush, double width) =>
        Frozen(new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });

    Pose _pose;
    BassRhythm.Frame _dance;
    readonly TranslateTransform _breath = new(), _origin = new(), _heart = new();
    readonly MatrixTransform _face = new(), _leftEar = new(), _rightEar = new();
    bool _activity;
    internal Equalizer Meter { get; set; } = null!;

    public BassMascot()
    {
        IsVisibleChanged += (_, _) => Breathe();
    }

    void Breathe()
    {
        bool sleeping = IsVisible && !Activity && !Settings.Economy && _pose.Sleep > .95;
        if (sleeping == _breath.HasAnimatedProperties) return;
        _breath.BeginAnimation(TranslateTransform.YProperty, sleeping ? new DoubleAnimation(0, -1.05, Motion.Ms(1850))
        {
            AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        } : null);
    }

    internal void Dance(BassRhythm.Frame frame)
    {
        if (_dance == frame) return;
        _dance = frame;
        InvalidateVisual();
    }

    internal bool Activity
    {
        get => _activity;
        set
        {
            if (_activity == value) return;
            _activity = value;
            Breathe();
            InvalidateVisual();
        }
    }

    internal void Place(Pose pose)
    {
        if (_pose == pose) return;
        _pose = pose;
        Breathe();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        Rect pill = _pose.Pill;
        if (pill.Width < 64) return;
        double half = pill.Width / 2, mid = pill.Height / 2;
        double music = _pose.Music, clock = _pose.Clock * (1 - music);
        double playing = music * (1 - _pose.Sleep);
        BassGesture.Frame g = _pose.Gesture;
        _origin.X = pill.Left + half;
        _origin.Y = pill.Top;
        dc.PushTransform(_origin);
        DrawEars(dc, half, playing);

        if (!Activity)
        {
            PullLayout pull = _pose.Pull;
            double x = (music * (half - FaceInset) + 23 * clock + 2.3 * _pose.Gaze) * (1 - pull.Stack);
            double look = g.Look * (1 - clock);
            double sway = playing * _dance.Sway;
            double nod = playing * _dance.Nod;
            double angle = 6 * look + 3.2 * sway + 8 * g.Shake;
            x += 3.4 * look + 1.8 * sway + 2.4 * g.Shake;
            double y = mid - 1.5 + _pose.Sleep - pull.Lift + 3.1 * nod - 1.2 * g.Yawn;
            double size = 1 - .19 * clock * (1 - pull.Stack) - .05 * music + .3 * pull.Zoom;
            dc.PushTransform(_breath);
            var face = Matrix.Identity;
            face.Scale(size, size * (1 - .12 * nod));
            if (angle != 0) face.Rotate(angle);
            face.Translate(x, y);
            _face.Matrix = face;
            dc.PushTransform(_face);
            DrawFace(dc, music);
            dc.Pop();
            dc.Pop();
        }
        dc.Pop();
    }

    void DrawEars(DrawingContext dc, double half, double playing)
    {
        double room = Math.Clamp(_pose.Gap - 1.4, 0, 19);
        if (room <= 1) return;
        for (int side = -1; side <= 1; side += 2)
        {
            BassGesture.Frame g = _pose.Gesture;
            double flick = Math.Max(0, side * g.Ear);
            double band = Meter.Level(side < 0 ? 0 : 4);
            double fold = .42 * _pose.Sleep + .09 * _pose.Smile + .56 * g.Yawn +
                .32 * playing * (1 - band) + .38 * flick;
            if (side > 0) fold += .17 * _pose.Blink;
            fold = Math.Min(.86, fold);
            double h = room * (1 - fold);
            double tip = half * .58 + 4 * fold + 2 * flick + side * 2 * g.Shake;
            MatrixTransform ear = side < 0 ? _leftEar : _rightEar;
            ear.Matrix = new Matrix(side * (10 + .5 * h) / 14, 0, 0, h / 8, side * tip, 0);
            dc.PushTransform(ear);
            dc.DrawGeometry(Brushes.Black, EarEdge, Shell);
            dc.PushOpacity(.78);
            dc.DrawGeometry(_pose.Music > .5 ? Meter.Fill : EarBlue, null, Inner);
            if (g.Tint > 0)
            {
                dc.PushOpacity(g.Tint);
                dc.DrawGeometry(Meter.Fill.Color.R > Meter.Fill.Color.B ? EarBlue : Pink, null, Inner);
                dc.Pop();
            }
            dc.Pop();
            dc.Pop();
        }
    }

    void DrawFace(DrawingContext dc, double music)
    {
        BassGesture.Frame g = _pose.Gesture;
        double sleepy = Math.Max(_pose.Sleep, g.Squint);
        double happy = Math.Max(_pose.Smile, g.Enjoy);
        double shut = Math.Max(sleepy, happy);
        double open = Math.Max(0, 1 - 1.9 * shut) * (1 - .86 * _pose.Blink);
        if (shut > .3)
        {
            dc.PushOpacity(Math.Min(1, (shut - .3) * 3.2));
            dc.DrawGeometry(null, Lid, sleepy > happy ? Closed : Happy);
            dc.Pop();
        }
        if (g.Yawn > 0)
        {
            dc.PushOpacity(1 - g.Yawn);
            dc.DrawGeometry(null, Lip, Mouth);
            dc.Pop();
            dc.PushOpacity(g.Yawn);
            dc.DrawEllipse(null, Lip, new Point(0, 6), 3.2, 4.1 * g.Yawn);
            dc.Pop();
        }
        else dc.DrawGeometry(null, Lip, Mouth);
        for (int side = -1; side <= 1; side += 2)
        {
            double twitch = 2.1 * side * g.Whiskers;
            dc.DrawLine(Whisker, new(18 * side, 2), new(22 * side, 1 + twitch));
            dc.DrawLine(Whisker, new(18 * side, 5), new(21.5 * side, 6 + twitch));
            if (open < .08) continue;
            for (int n = -1; n <= 1; n++)
            {
                int band = n == 0 ? 0 : (side < 0 ? 2 : 3) + n;
                double rest = n == 0 ? 11 : 5.5;
                double level = Meter.Level(band);
                double h = (rest + music * (3 + 11 * level - rest)) * open;
                double x = side * (10 + 3.8 * n);
                DrawBar(dc, x, h, music);
            }
        }
        if (_pose.Smile > .15)
        {
            dc.PushOpacity(_pose.Smile);
            _heart.X = 20;
            _heart.Y = -5 - 2 * _pose.Smile;
            dc.PushTransform(_heart);
            dc.DrawGeometry(Pink, null, Heart);
            dc.Pop();
            dc.Pop();
        }
    }

    void DrawBar(DrawingContext dc, double x, double height, double music)
    {
        var rect = new Rect(x - 1.35, -height / 2, 2.7, height);
        if (music > .5 && Meter.Dots)
        {
            int dots = Math.Max(1, (int)Math.Round(height / 3.4));
            for (int i = 0; i < dots; i++)
                dc.DrawEllipse(Meter.Fill, null, new(x, (i - (dots - 1) / 2.0) * 3.4), 1.3, Math.Min(1.3, height / 2));
            return;
        }
        dc.DrawRoundedRectangle(music > .5 ? Meter.Fill : Ice, null, rect, 1.35, 1.35);
    }
}
