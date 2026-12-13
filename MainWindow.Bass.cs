using System.Windows;

namespace DynamicIsland;

public partial class MainWindow
{
    const double BassNapSeconds = 25, BlinkSeconds = .19, GreetingSeconds = .65;
    readonly Spring _bassShown = new(0, 420, 36), _bassMusic = new(0, 320, 31);
    readonly Spring _bassClock = new(0, 340, 30), _bassGaze = new(0, 250, 28), _bassSleep = new(0, 150, 24);
    double _napAt, _nextBlink, _blinkAt = -1, _greetAt = -1;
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
            _napAt = now + BassNapSeconds;
        }
        if (show) _bassMusic.Target = music ? 1 : 0;
        if (!show || _hovered || music)
        {
            _bassSleep.Target = show && !_hovered && music && !_media.IsPlaying ? 1 : 0;
            _napAt = now + BassNapSeconds;
        }
        if (!show || !_hovered) _bassGaze.Target = 0;
        _bassShown.Target = show ? 1 : 0;
        _bassClock.Target = show && _hovered && !music ? 1 : 0;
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
        bool asleep = !_hovered && (_view == View.Media ? !_media.IsPlaying : now >= _napAt);
        if (asleep != (_bassSleep.Target == 1))
        {
            _bassSleep.Target = asleep ? 1 : 0;
            StartShapeLoop();
        }
        if (!asleep && !Settings.Economy && now >= _nextBlink)
        {
            _blinkAt = now;
            _nextBlink = now + 4 + 2 * Random.Shared.NextDouble();
            StartShapeLoop();
        }
    }

    bool BassAnimating
    {
        get
        {
            if (_bassShown.Target == 0) return false;
            double now = _clock.Elapsed.TotalSeconds;
            return now < _greetAt + GreetingSeconds || (now >= _blinkAt && now < _blinkAt + BlinkSeconds);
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
        Bass.Opacity = shown;
        Bass.Place(new(pill, Math.Max(0, _topGap.Value / scale), music, reveal, _bassGaze.Value,
            Math.Clamp(_bassSleep.Value, 0, 1), PulseAt(now - _blinkAt, BlinkSeconds),
            PulseAt(now - _greetAt, GreetingSeconds), pull));
    }
}
