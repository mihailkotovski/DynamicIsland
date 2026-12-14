namespace DynamicIsland;

// Short, mutually exclusive expressions. Time is measured on the island's clock.
internal readonly record struct BassGesture(BassGesture.Kind Action, double Start, int Side = 1)
{
    internal enum Kind { None, Twitch, Look, Yawn, Dream, Enjoy, Shake }

    internal readonly record struct Frame(double Ear = 0, double Whiskers = 0, double Look = 0,
        double Yawn = 0, double Squint = 0, double Enjoy = 0, double Shake = 0, double Tint = 0);

    internal double Duration => Action switch
    {
        Kind.Twitch => .42,
        Kind.Look => 2.45,
        Kind.Yawn => 2,
        Kind.Dream => .8,
        Kind.Enjoy => 1.65,
        Kind.Shake => .72,
        _ => 0
    };

    internal Frame At(double now)
    {
        if (Action == Kind.None || now <= Start || now >= Start + Duration) return default;
        double t = (now - Start) / Duration;
        return Action switch
        {
            Kind.Twitch => new(Ear: Side * Flick(t)),
            Kind.Look => new(Look: Side * (Window(t, 0, .17, .36, .51) - .8 * Window(t, .44, .6, .82, 1))),
            Kind.Yawn => new(Yawn: Window(t, .12, .5, .61, .83), Squint: Window(t, 0, .32, .88, 1)),
            Kind.Dream => new(Ear: Side * Flick(t), Whiskers: Side * Math.Sin(t * Math.Tau * 3) * Math.Sin(t * Math.PI)),
            Kind.Enjoy => new(Enjoy: Window(t, 0, .18, .8, 1)),
            Kind.Shake => new(Shake: Math.Sin(t * Math.Tau * 3) * Window(t, 0, .12, .22, .82),
                Tint: Window(t, 0, .14, .32, 1)),
            _ => default
        };
    }

    static double Flick(double t) => Window(t, 0, .16, .19, .45) + .55 * Window(t, .46, .6, .62, 1);

    static double Window(double t, double start, double up, double down, double end)
    {
        double x = Math.Clamp(Math.Min((t - start) / (up - start), (end - t) / (end - down)), 0, 1);
        return x * x * (3 - 2 * x);
    }
}

internal sealed class BassRhythm
{
    internal readonly record struct Frame(double Nod, double Sway);

    readonly Spring _sway = new(0, 65, 14);
    double _average, _strength, _sinceBeat = 1;
    int _side = -1;
    bool _armed = true;

    internal Frame Advance(double low, double dt)
    {
        // Compare the fast EQ envelope to a slower baseline. A sustained note only hits once.
        _sinceBeat += dt;
        double rise = low - _average;
        _average += rise * (1 - Math.Exp(-dt / .22));
        if (rise < .04) _armed = true;
        if (_armed && _sinceBeat >= .24 && low > .36 && rise > .12)
        {
            _armed = false;
            _sinceBeat = 0;
            _strength = 0;
            _side = -_side;
        }
        if (_sinceBeat < .09)
        {
            // The smoothed EQ may take several frames to reach the peak of a kick.
            _strength = Math.Max(_strength, Math.Clamp((low - .52) * 2.6, 0, 1));
            _sway.Target = _side * (.6 + .4 * _strength);
        }
        if (_sinceBeat > .58) _sway.Target = 0;
        _sway.Advance(dt);
        double nod = _sinceBeat < .24 ? _strength * Math.Sin(Math.PI * _sinceBeat / .24) : 0;
        return new(nod, _sway.Value);
    }

    internal void Reset()
    {
        _sway.Snap(0);
        _sinceBeat = 1;
        _average = 0;
        _side = -1;
        _armed = true;
    }
}
