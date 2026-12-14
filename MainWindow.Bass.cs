using System.Windows;
using static DynamicIsland.BassGesture.Kind;

namespace DynamicIsland;

public partial class MainWindow
{
    const double BassNapSeconds = 25, YawnLead = 1.35, BlinkSeconds = .19, GreetingSeconds = .65;
    readonly Spring _bassShown = new(0, 420, 36), _bassMusic = new(0, 320, 31);
    readonly Spring _bassClock = new(0, 340, 30), _bassGaze = new(0, 250, 28), _bassSleep = new(0, 150, 24);
    double _napAt, _nextBlink, _blinkAt = -1, _greetAt = -1;
    enum BassMode { Hidden, Alert, Idle, Playing, Paused }
    BassMode _bassMode;
    BassGesture _gesture;
    readonly BassRhythm _rhythm = new();
    double _nextEar, _nextLook, _nextDream, _nextEnjoy, _trackUntil;
    bool _pullingBass;

    static bool BassEnabled => Settings.Bass && !Settings.GameMode;

    static bool TryMediaSpot(View view, out MediaSpot spot)
    {
        if (!MediaSpots.TryGetValue(view, out spot)) return false;
        if (view == View.Media && BassEnabled)
            spot = spot with { BarsRight = BassMascot.FaceInset - spot.BarsWidth / 2 };
        return true;
    }

    void AimBass()
    {
        bool show = BassEnabled && !IsConcealed && _view is View.Idle or View.Media;
        bool music = _view == View.Media;
        if (show && !music && _grab == Grab.Pull) _pullingBass = true;
        double now = _clock.Elapsed.TotalSeconds;
        if (show && _bassShown.Target == 0)
        {
            if (_bassShown.Value < BarelyVisible) _bassMusic.Snap(music ? 1 : 0);
            _nextBlink = now + 3;
        }
        if (show) _bassMusic.Target = music ? 1 : 0;
        UpdateBassMode(now, show);
        if (!show || !_hovered) _bassGaze.Target = 0;
        _bassShown.Target = show ? 1 : 0;
        _bassClock.Target = show && _hovered && !music ? 1 : 0;
    }

    void UpdateBassMode(double now, bool show)
    {
        BassMode mode = !show ? BassMode.Hidden : _hovered || _grab == Grab.Pull ? BassMode.Alert
            : _view == View.Idle ? BassMode.Idle : _media.IsPlaying ? BassMode.Playing : BassMode.Paused;
        if (mode == _bassMode) return;
        bool stillAsleep = mode == BassMode.Idle && _bassMode == BassMode.Paused && _bassSleep.Target == 1;
        _bassMode = mode;
        _gesture = default;
        _bassSleep.Target = stillAsleep ? 1 : 0;
        _napAt = mode switch
        {
            BassMode.Idle => stillAsleep ? now : now + BassNapSeconds,
            BassMode.Paused => now + (Settings.Economy ? 0 : YawnLead),
            _ => double.PositiveInfinity
        };
        _nextEar = now + 3 + Random.Shared.NextDouble() * 4;
        _nextLook = now + 7 + Random.Shared.NextDouble() * 5;
        _nextDream = _napAt + 6 + Random.Shared.NextDouble() * 8;
        _nextEnjoy = now + 9 + Random.Shared.NextDouble() * 7;
        StartShapeLoop();
    }

    void QueueBassShake()
    {
        if (!BassEnabled || Settings.Economy) return;
        // A track toast hides the face. Let the compact island finish returning first.
        _trackUntil = _clock.Elapsed.TotalSeconds + ToastSeconds + 1.5;
        StartShapeLoop();
    }

    void GreetBass()
    {
        _greetAt = _clock.Elapsed.TotalSeconds;
        _nextBlink = _greetAt + 4;
    }

    // The existing low-rate ticker wakes the shape loop only for a brief expression.
    void TickBass()
    {
        double now = _clock.Elapsed.TotalSeconds;
        UpdateBassMode(now, true);
        bool asleep = now >= _napAt;
        if (asleep != (_bassSleep.Target == 1))
        {
            _bassSleep.Target = asleep ? 1 : 0;
            StartShapeLoop();
        }
        if (Settings.Economy || Bass.Activity || now < _gesture.Start + _gesture.Duration) return;
        static int Side() => Random.Shared.Next(2) == 0 ? -1 : 1;
        if (!asleep && now >= _napAt - YawnLead)
            _gesture = new(Yawn, now);
        else if (asleep && now >= _nextDream)
        {
            _gesture = new(Dream, now, Side());
            _nextDream = now + 12 + Random.Shared.NextDouble() * 16;
        }
        else if (_bassMode == BassMode.Idle && now < _napAt - 4 && now >= _nextLook)
        {
            _gesture = new(Look, now, Side());
            _nextLook = now + 10 + Random.Shared.NextDouble() * 6;
        }
        else if (_bassMode == BassMode.Idle && now < _napAt - 2 && now >= _nextEar)
        {
            _gesture = new(Twitch, now, Side());
            _nextEar = now + 5 + Random.Shared.NextDouble() * 5;
        }
        else if (_bassMode == BassMode.Playing && now >= _nextEnjoy && Eq.Level(0) > .25)
        {
            _gesture = new(Enjoy, now);
            _nextEnjoy = now + 14 + Random.Shared.NextDouble() * 12;
        }
        else if (!asleep && now >= _nextBlink)
        {
            _blinkAt = now;
            _nextBlink = now + 4 + 2 * Random.Shared.NextDouble();
        }
        else return;
        StartShapeLoop();
    }

    bool BassAnimating
    {
        get
        {
            if (_bassShown.Target == 0) return false;
            double now = _clock.Elapsed.TotalSeconds;
            return now < _gesture.Start + _gesture.Duration || now < _greetAt + GreetingSeconds ||
                (now >= _blinkAt && now < _blinkAt + BlinkSeconds);
        }
    }

    static double PulseAt(double seconds, double duration) =>
        seconds <= 0 || seconds >= duration ? 0 : Math.Sin(Math.PI * seconds / duration);

    void PlaceBass(Rect pill, double scale)
    {
        if (!BassEnabled && Bass.Visibility == Visibility.Collapsed && IdleClock.Opacity == 1) return;
        // Keep following the spring on release, including a cancelled pull.
        if (!BassEnabled || IdleView.Visibility != Visibility.Visible ||
            (_grab != Grab.Pull && pill.Height <= IdleView.Height)) _pullingBass = false;
        var pull = _pullingBass ? BassMascot.PullLayout.FromHeight(pill.Height) : default;
        double reveal = Math.Clamp(_bassClock.Value, pull.Stack, 1);
        double music = Math.Clamp(_bassMusic.Value, 0, 1);
        // Stay beside the outgoing title until its 140 ms fade is almost over.
        if (_view == View.Idle) music = 1 - Math.Pow(1 - music, 3);
        double shown = Math.Clamp(_bassShown.Value, 0, 1) * Math.Clamp((pill.Width - 64) / 42, 0, 1)
            * (_pullingBass ? IdleView.Opacity : Math.Clamp((54 - pill.Height) / 20, 0, 1));
        IdleClockMove.X = BassEnabled ? (-25 + 4 * reveal) * (1 - pull.Stack) : 0;
        IdleClockMove.Y = pull.Lift / FitScaleOf(IdleView).ScaleY;
        IdleClockScale.ScaleX = IdleClockScale.ScaleY = 1 + pull.Zoom;
        IdleClock.Opacity = BassEnabled ? Math.Clamp((reveal - .7) / .3, 0, 1) : 1;
        Eq.Opacity = BassEnabled && _view == View.Idle ? 0 : 1 - shown * music;
        Bass.SetVisible(shown > .001);
        if (shown <= .001) return;

        double now = _clock.Elapsed.TotalSeconds;
        if (_trackUntil > now && _view == View.Media && shown > .85 && music > .95 && !Bass.Activity && !Settings.Economy)
        {
            _trackUntil = 0;
            _gesture = new(Shake, now);
        }
        Bass.Opacity = shown;
        Bass.Place(new(pill, Math.Max(0, _topGap.Value / scale), music, reveal, _bassGaze.Value,
            Math.Clamp(_bassSleep.Value, 0, 1), PulseAt(now - _blinkAt, BlinkSeconds),
            PulseAt(now - _greetAt, GreetingSeconds), pull, _gesture.At(now)));
    }
}
