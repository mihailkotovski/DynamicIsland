using System.Windows;
using System.Windows.Media;

namespace DynamicIsland;

// Coordinates are in a 24 x 24 box. Time is in seconds, with matching poses at both ends.
internal readonly struct MenuArt(DrawingContext dc, Brush ink, double time)
{
    internal const double Duration = 1.6;
    static readonly Dictionary<string, Geometry> Shapes = [];

    static double Ease(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    double Step(double start, double end) => Ease((time - start) / (end - start));

    double Pulse(double start, double peak, double end) =>
        Step(start, peak) - Step(peak, end);

    static Geometry Shape(string data)
    {
        if (!Shapes.TryGetValue(data, out var shape))
        {
            shape = Geometry.Parse(data);
            shape.Freeze();
            Shapes.Add(data, shape);
        }
        return shape;
    }

    void Path(string data) => dc.DrawGeometry(ink, null, Shape(data));

    void Box(double x, double y, double w, double h, double r = .55) =>
        dc.DrawRoundedRectangle(ink, null, new Rect(x, y, w, h), r, r);

    void Dot(double x, double y, double radius) => dc.DrawEllipse(ink, null, new Point(x, y), radius, radius);

    void Move(double x, double y) => dc.PushTransform(new TranslateTransform(x, y));
    void Turn(double degrees, double x = 12, double y = 12) => dc.PushTransform(new RotateTransform(degrees, x, y));
    void Scale(double sx, double sy, double x = 12, double y = 12) => dc.PushTransform(new ScaleTransform(sx, sy, x, y));

    const string Spark = "M0 -1 Q.12 -.12 1 0 Q.12 .12 0 1 Q-.12 .12 -1 0 Q-.12 -.12 0 -1Z";

    void Glint(double x, double y, double radius)
    {
        if (radius <= 0) return;
        Move(x, y);
        Scale(radius, radius, 0, 0);
        Path(Spark);
        dc.Pop();
        dc.Pop();
    }

    internal void Draw(Glyph kind)
    {
        switch (kind)
        {
            case Glyph.Cat:
                Turn(-9 * Pulse(0, .35, .85) + 5 * Pulse(.65, 1, 1.5));
                Path("M2 5Q2 1 5 3L9 6Q12 5 15 6L19 3Q22 1 22 5V13Q22 22 12 22Q2 22 2 13Z " +
                     "M4 5L4 13Q4 20 12 20Q20 20 20 13L20 5L15.5 8Q12 7 8.5 8Z");
                double eye = 4 - 2.6 * Pulse(.2, .36, .51);
                Box(7.5, 12 - eye / 2, 2, eye, 1);
                Box(14.5, 12 - eye / 2, 2, eye, 1);
                Path("M10 15H14L12 17Z");
                dc.Pop();
                break;
            case Glyph.Timer:
                Box(8.5, 1, 7, 2.5);
                Turn(-45, 19.5, 5.5);
                Box(17.5, 4.3, 4, 2.4);
                dc.Pop();
                Turn(-25 * Pulse(0, .22, .45) + 360 * Step(.22, 1) + 18 * Pulse(.8, 1, 1.32), 12, 13.5);
                Path("M12 4.5 A9 9 0 1 1 12 22.5 A9 9 0 1 1 12 4.5Z M10.7 6.7 H13.3 V14.7 H10.7Z");
                dc.Pop();
                break;
            case Glyph.Record:
                Path("M12 1.5 A10.5 10.5 0 1 1 12 22.5 A10.5 10.5 0 1 1 12 1.5Z M12 4 A8 8 0 1 1 12 20 A8 8 0 1 1 12 4Z");
                Dot(12, 12, 5.6 - 2.8 * (Pulse(0, .23, .47) + Pulse(.5, .76, 1.06)) + .7 * Pulse(.76, 1.06, 1.3));
                break;
            case Glyph.Tray:
                double land = Pulse(.34, .54, .82) - .3 * Pulse(.54, .82, 1.1);
                Move(0, 1.6 * land);
                Path("M2 12 L5 4 H19 L22 12 V19 Q22 21 20 21 H4 Q2 21 2 19Z M5 12 H8 L9.5 15 H14.5 L16 12 H19 L17 6.5 H7Z");
                dc.Pop();
                Move(0, -6 * Pulse(0, .25, .55) + 1.5 * land);
                Box(8.5, 8.5, 7, 2.4);
                dc.Pop();
                break;
            case Glyph.Qr:
                for (int i = 0; i < 3; i++)
                {
                    double p = Pulse(i * .12, .31 + i * .12, .7 + i * .12);
                    Move(i == 1 ? 14 : 2, i == 2 ? 14 : 2);
                    Turn(90 * p, 4, 4);
                    Scale(1 - .4 * p, 1 - .4 * p, 4, 4);
                    Path("M0 0 H8 V8 H0Z M2.6 2.6 H5.4 V5.4 H2.6Z");
                    dc.Pop();
                    dc.Pop();
                    dc.Pop();
                }
                Turn(90 * Pulse(.36, .72, 1.15), 18, 18);
                Path("M14 14 H17 V19 H19 V22 H14Z M19 14 H22 V17 H19Z");
                dc.Pop();
                break;
            case Glyph.Mixer:
                for (int i = 0; i < 3; i++)
                {
                    double x = 5 + i * 7;
                    double y = (i == 1 ? 16 : 7) + (i == 1 ? -9 : 9) * Pulse(.12 * i, .45 + .12 * i, 1.1 + .12 * i);
                    Box(x - 1.15, 2, 2.3, y - 4.7);
                    Box(x - 2.8, y - 1.6, 5.6, 3.2);
                    Box(x - 1.15, y + 2.7, 2.3, 19.3 - y);
                }
                break;
            case Glyph.Gear:
                Turn(-16 * Pulse(0, .22, .44) + 90 * Step(.22, .82) + 12 * Pulse(.6, .82, 1.1) - 3 * Pulse(.82, 1.1, 1.35));
                Path("M10 1 H14 L14.7 3.8 15.9 4.3 18.4 2.9 21.1 5.6 19.7 8.1 20.2 9.3 23 10 V14 L20.2 14.7 19.7 15.9 21.1 18.4 18.4 21.1 15.9 19.7 14.7 20.2 14 23 H10 L9.3 20.2 8.1 19.7 5.6 21.1 2.9 18.4 4.3 15.9 3.8 14.7 1 14 V10 L3.8 9.3 4.3 8.1 2.9 5.6 5.6 2.9 8.1 4.3 9.3 3.8Z M12 7.7 A4.3 4.3 0 1 1 12 16.3 A4.3 4.3 0 1 1 12 7.7Z");
                dc.Pop();
                break;
            case Glyph.Look:
                double flick = Pulse(.24, .54, 1.22);
                Move(-2 * Pulse(0, .26, .55) + 1.6 * flick, 2.6 * Pulse(0, .26, .55) - 1.5 * flick);
                Turn(-14 * Pulse(0, .26, .55) + 12 * flick, 10, 10);
                Path("M3 3 L9 4.4 14.8 1.4 15.3 8 20 12.4 13.7 14.2 11 20 7.4 14.7 1 13.9 5 8.9Z M15 16.7 L17 14.8 22 20 20 22Z");
                dc.Pop();
                dc.Pop();
                Glint(3.5, 7, 2.5 * Pulse(.36, .6, .89));
                Glint(19.8, 3.7, 2.2 * Pulse(.5, .78, 1.1));
                break;
            case Glyph.Power:
                Move(0, 3 * Pulse(0, .35, .59) - Pulse(.35, .59, .97));
                Box(10.5, 1, 3, 11, 1);
                dc.Pop();
                double dip = Pulse(.23, .44, .75);
                Scale(1 + .08 * dip, 1 - .2 * dip, 12, 22);
                Path("M7.5 3.2 A10 10 0 1 0 16.5 3.2 L15.2 6 A7 7 0 1 1 8.8 6Z");
                dc.Pop();
                break;
            default:
                DrawSetting(kind);
                break;
        }
    }

    void DrawSetting(Glyph kind)
    {
        switch (kind)
        {
            case Glyph.Monitor:
                double rise = 2.4 * Pulse(.2, .53, .88) - Pulse(0, .2, .48);
                Move(0, -rise);
                Path("M2 4 H22 Q23 4 23 5 V17 H1 V5 Q1 4 2 4Z M4 7 V14 H20 V7Z");
                dc.Pop();
                Box(10, 17 - rise, 4, 2.5 + rise);
                Box(6, 19, 12, 2.5);
                break;
            case Glyph.Windows:
                for (int i = 0; i < 4; i++)
                {
                    double p = Pulse(i * .12, .32 + i * .12, .75 + i * .12);
                    double x = i is 1 or 2 ? 17.5 : 6.5, y = i < 2 ? 6.5 : 17.5;
                    Turn(90 * Step(.12 * i, .75 + .12 * i), x, y);
                    Box(x - 4.5 + 2.3 * p, y - 4.5 + 2.3 * p, 9 - 4.6 * p, 9 - 4.6 * p);
                    dc.Pop();
                }
                break;
            case Glyph.Quote:
                Turn(-9 * Pulse(0, .24, .52) + 7 * Pulse(.24, .52, .82) - 3 * Pulse(.52, .82, 1.18));
                Path("M4 3 H20 Q22 3 22 5 V16 Q22 18 20 18 H11 L5 22 V18 H4 Q2 18 2 16 V5 Q2 3 4 3Z M6 7 H11 V11 L8 14 H5.5 L7.5 11 H6Z M13 7 H18 V11 L15 14 H12.5 L14.5 11 H13Z");
                dc.Pop();
                break;
            case Glyph.Folder:
                Path("M2 7 V5 Q2 3 4 3 H9 L12 5 H20 Q22 5 22 7Z");
                double open = Pulse(.1, .52, 1.12);
                Scale(1 + .08 * open, 1 - .42 * open, 12, 21);
                Box(2, 9, 20, 12, 1.5);
                dc.Pop();
                if (open > 0) Box(5, 9, 14, 3 * open);
                break;
            case Glyph.Rim:
                double stretch = Pulse(0, .25, .6) - .55 * Pulse(.25, .6, 1.03);
                Scale(1 - .24 * stretch, 1 + .25 * stretch);
                Path("M7.5 5.5 H16.5 A6.5 6.5 0 0 1 16.5 18.5 H7.5 A6.5 6.5 0 0 1 7.5 5.5Z M7.5 8 H16.5 A4 4 0 0 1 16.5 16 H7.5 A4 4 0 0 1 7.5 8Z");
                Dot(8 + 8 * Pulse(0, .52, 1.12), 12, 2);
                dc.Pop();
                break;
            case Glyph.Volume:
                Path("M1 8 H5 L12 2 V22 L5 16 H1Z");
                Wave("M14 9 A4.3 4.3 0 0 1 14 15 L15.8 17 A7 7 0 0 0 15.8 7Z", 0);
                Wave("M17 5.5 A9 9 0 0 1 17 18.5 L19 20.5 A11.8 11.8 0 0 0 19 3.5Z", .18);
                break;
            case Glyph.Bell:
                double swing = -6 * Pulse(0, .12, .22) + 14 * Pulse(.12, .31, .45)
                    - 13 * Pulse(.31, .52, .66) + 10 * Pulse(.52, .73, .89)
                    - 8 * Pulse(.73, .96, 1.12) + 4 * Pulse(.96, 1.18, 1.42);
                Turn(swing, 12, 8);
                Path("M2 17 L3.5 15 V10 A8.5 8.5 0 0 1 20.5 10 V15 L22 17 V19 H2Z");
                dc.Pop();
                Move(-.22 * swing, 0);
                Path("M9.5 20.5 H14.5 A2.5 2.5 0 0 1 9.5 20.5Z");
                dc.Pop();
                double ring = Math.Abs(swing) / 14;
                if (ring > .35)
                {
                    dc.PushOpacity(ring);
                    if (swing < 0) Scale(-1, 1);
                    Path("M20 2 Q23 4 23.8 8 L22.5 8 Q22 5 19 3Z");
                    if (swing < 0) dc.Pop();
                    dc.Pop();
                }
                break;
            case Glyph.Expand:
                double inset = 2.85 * Pulse(0, .33, .71) - 1.1 * Pulse(.33, .71, 1.08);
                for (int i = 0; i < 4; i++)
                {
                    Turn(i * 90);
                    Move(inset, inset);
                    Path("M2 2 H8 V5 H5 V8 H2Z");
                    dc.Pop();
                    dc.Pop();
                }
                break;
            case Glyph.Update:
                double impact = Pulse(.35, .49, .72) - .4 * Pulse(.49, .72, 1.07);
                Move(0, 3.2 * Pulse(.23, .47, .77) - 1.8 * Pulse(0, .23, .45) - Pulse(.47, .77, 1.1));
                Path("M10.5 3 H13.5 V11 L17.5 7 19.5 9 12 16.5 4.5 9 6.5 7 10.5 11Z");
                dc.Pop();
                Box(3, 18.5 + 2 * impact, 18, 2.8);
                break;
            case Glyph.Gap:
                Box(2, 2, 20, 2.8);
                Move(0, 2 * Pulse(0, .22, .45) - 2.5 * Pulse(.22, .45, .73) + Pulse(.45, .73, 1.04));
                Path("M10.5 21 V12.5 L6.5 16.5 4.5 14.5 12 7 19.5 14.5 17.5 16.5 13.5 12.5 V21Z");
                dc.Pop();
                break;
            case Glyph.Battery:
                Path("M3 5 H18 Q20 5 20 7 V17 Q20 19 18 19 H3 Q1 19 1 17 V7 Q1 5 3 5Z M3.5 7.5 V16.5 H17.5 V7.5Z");
                Box(21, 9, 2, 6);
                Box(5, 9, 11 - 9 * Pulse(0, .36, 1.1), 6);
                break;
            case Glyph.Size:
                for (int i = 0; i < 2; i++)
                {
                    Turn(i * 180);
                    double shift = 1.65 * Pulse(0, .28, .58) - 1.6 * Pulse(.28, .58, 1.08);
                    Move(shift, shift);
                    Path("M3 3 H12 V6 H8 L11 9 9 11 6 8 V12 H3Z");
                    dc.Pop();
                    dc.Pop();
                }
                break;
            default:
                DrawEffects(kind);
                break;
        }
    }

    void Wave(string shape, double delay)
    {
        double p = Pulse(delay, delay + .23, delay + .59) + Pulse(delay + .59, delay + .82, delay + 1.23);
        dc.PushOpacity(1 - .83 * p);
        Move(-1.5 * p, 0);
        Path(shape);
        dc.Pop();
        dc.Pop();
    }

    void DrawEffects(Glyph kind)
    {
        switch (kind)
        {
            case Glyph.Bars:
                for (int i = 0; i < 5; i++)
                {
                    double t = time - i * .105;
                    double height = 10 + 5.7 * Math.Cos((i - 2) * 1.36 - 4 * Math.PI * Ease(t / 1.18));
                    Box(1 + i * 4.8, 12 - height * .63, 2.8, height * 1.26, .2);
                }
                break;
            case Glyph.Lines:
                for (int i = 0; i < 4; i++)
                {
                    double delay = i * .105;
                    double x = (i % 2 == 0 ? 1 : -1) * (Pulse(delay, delay + .3, delay + .65)
                             - Pulse(delay + .3, delay + .65, delay + 1.12));
                    Box(2 + i * 1.8 + x * 1.8 * i, 3 + i * 5, 20 - i * 3.6, 2.5, .25);
                }
                break;
            case Glyph.Sparkle:
            case Glyph.Stars:
                bool stars = kind == Glyph.Stars;
                double flash = Pulse(.18, .51, .96);
                Turn(90 * Step(.1, .84), stars ? 9 : 12, 12);
                Glint(stars ? 9 : 12, 12, (stars ? 8.5 : 11) - 4 * Pulse(0, .26, .55) + flash);
                dc.Pop();
                Glint(19, 5, (stars ? 4 : 0) + 2.7 * flash);
                Glint(18, 19, (stars ? 3.4 : 0) + 2.5 * Pulse(.39, .7, 1.16));
                break;
            case Glyph.Parting:
                double part = 3.5 * Pulse(.1, .53, 1.16);
                for (int i = 0; i < 2; i++)
                {
                    Turn(i * 180);
                    Box(5 - part, 6, 3, 12);
                    Box(9, 2, 6, 2.5);
                    dc.Pop();
                }
                Box(10.8, 4, 2.4, 16);
                break;
            case Glyph.PointerText:
            case Glyph.Bulge:
                double click = Pulse(.25, .48, .79);
                if (kind == Glyph.PointerText)
                {
                    Box(2, 3, 18 - 6 * click, 2.7);
                    Box(2, 8, 8 - 3 * click, 2.7);
                    Move(9 - click * 2, 5);
                    Scale(.74, .74, 0, 0);
                }
                else
                {
                    for (int i = 0; i < 4; i++)
                    {
                        double h = 3 + 4 * Pulse(i * .14, .3 + i * .14, .68 + i * .14);
                        Box(2 + 5.4 * i, 22 - h, 3.7, h);
                    }
                    Move(2 + 3 * Pulse(0, .46, 1.1), -1);
                    Scale(.76, .76, 0, 0);
                }
                Turn(11 * Pulse(0, .28, .58) - 6 * Pulse(.28, .58, .98));
                Scale(1 - .24 * click, 1 - .24 * click, 18, 21);
                Path("M4 1 L22 12 14.5 13 19 20 15.4 22.5 11 15 6 21Z");
                dc.Pop();
                dc.Pop();
                dc.Pop();
                dc.Pop();
                break;
            case Glyph.Segments:
                double play = 8 + 7 * Pulse(0, .63, 1.29);
                Box(1, 10.5, play - 6, 3);
                Dot(play, 12, 4);
                Box(play + 5, 10.5, 18 - play, 3);
                break;
            case Glyph.Drop:
                double splash = Pulse(.2, .5, .78) - .42 * Pulse(.5, .78, 1.17);
                Scale(1 + .21 * splash, 1 - .27 * splash, 12, 22);
                Path("M12 1 C10 4 4 9 4 14 A8 8 0 1 0 20 14 C20 9 14 4 12 1Z M7 14 H9 Q9.5 17 12 17 V19 Q7 19 7 14Z");
                dc.Pop();
                break;
            case Glyph.Pin:
                double jump = 4 * Pulse(.08, .39, .69) + 1.3 * Pulse(.69, .88, 1.12);
                Move(0, -jump * .5);
                Scale(1, 1 - jump / 17);
                Path("M12 1 A8 8 0 0 0 4 9 Q4 14 12 23 Q20 14 20 9 A8 8 0 0 0 12 1Z M12 5.5 A3.5 3.5 0 1 0 12 12.5 A3.5 3.5 0 1 0 12 5.5Z");
                dc.Pop();
                dc.Pop();
                break;
            case Glyph.Location:
                Turn(-35 * Pulse(0, .27, .57) + 19 * Pulse(.27, .57, .81) - 7 * Pulse(.57, .81, 1.24));
                Path("M1 11 L22 2 13 23 10.5 13.5Z");
                dc.Pop();
                break;
            case Glyph.Search:
                double sweep = Pulse(.3, .76, 1.4);
                Move(-2 * Pulse(0, .29, .55) + 1.4 * sweep, -1.5 * sweep);
                Turn(-17 * Pulse(0, .29, .6) + 14 * sweep, 10, 10);
                double gleam = 3.4 * Pulse(.65, .94, 1.23);
                var lens = Shape("M15 16.9 A8.5 8.5 0 1 1 16.9 15 L22.4 20.5 20.5 22.4Z");
                if (gleam > 0)
                {
                    var star = new GeometryGroup
                    {
                        Children = { Shape(Spark) },
                        Transform = new MatrixTransform(gleam, 0, 0, gleam, 7.5, 7.8)
                    };
                    lens = new GeometryGroup { FillRule = FillRule.EvenOdd, Children = { lens, star } };
                }
                dc.DrawGeometry(ink, null, lens);
                dc.Pop();
                dc.Pop();
                break;
            case Glyph.Sun or Glyph.Moon or Glyph.Cloud or Glyph.CloudSun or Glyph.CloudMoon
                or Glyph.Fog or Glyph.Rain or Glyph.Snow or Glyph.Storm:
                DrawWeather(kind);
                break;
        }
    }

    void DrawWeather(Glyph kind)
    {
        double floatUp = Pulse(0, .55, 1.21);
        if (kind is Glyph.Sun or Glyph.CloudSun or Glyph.CloudMoon or Glyph.Moon)
        {
            bool behind = kind is Glyph.CloudSun or Glyph.CloudMoon;
            if (behind)
            {
                Move(8.5 + floatUp, .8 - 1.2 * floatUp);
                Scale(.63, .63, 0, 0);
                dc.PushClip(Shape("M0 0 H24 V24 H20 Q18 15 11 14 Q8 8 0 8Z"));
            }
            if (kind is Glyph.Sun or Glyph.CloudSun)
            {
                Turn(90 * Step(0, 1.12));
                Dot(12, 12, 5.9);
                for (int i = 0; i < 8; i++)
                {
                    Turn(45 * i);
                    Box(10.85, 1, 2.3, 3.5);
                    dc.Pop();
                }
                dc.Pop();
            }
            else
            {
                Turn(-18 * floatUp + 7 * Pulse(.55, 1, 1.37));
                Path("M13 2 A10 10 0 1 0 22 14 A9 9 0 0 1 13 2Z");
                dc.Pop();
                Glint(17, 7, 4 * floatUp);
            }
            if (!behind) return;
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        bool low = kind is Glyph.CloudSun or Glyph.CloudMoon;
        Move(-floatUp, (low ? 3 : kind == Glyph.Cloud ? 0 : -4) - floatUp);
        Path("M6 19 A5 5 0 0 1 5 9.1 A7 7 0 0 1 18.4 10 A4.5 4.5 0 0 1 18 19Z");
        dc.Pop();
        if (kind == Glyph.Storm)
        {
            double bolt = Pulse(0, .28, .6) + Pulse(.6, .81, 1.16);
            Scale(1 + .6 * bolt, 1 + .24 * bolt, 12, 17);
            Path("M10 16 H15 L13 18.5 H16 L9 23 11 20 H8Z");
            dc.Pop();
        }
        if (kind == Glyph.Fog)
        {
            Box(4 + 2 * floatUp, 16.5, 16, 2);
            Box(6 - 3 * floatUp, 20, 12, 2);
        }
        if (kind is Glyph.Rain or Glyph.Snow)
        {
            for (int i = 0; i < 3; i++)
            {
                double fall = Pulse(.13 * i, .37 + .13 * i, .83 + .13 * i);
                double x = 6 + 6 * i, y = 18.5 + 2.7 * fall;
                if (kind == Glyph.Snow) Dot(x - fall, y, 1.65);
                else
                {
                    Turn(18, x, y);
                    Box(x - 1.2, y - 2, 2.4, 4, 1);
                    dc.Pop();
                }
            }
        }
    }
}
