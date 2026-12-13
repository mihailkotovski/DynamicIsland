using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace DynamicIsland;

public sealed class Lyric : FrameworkElement
{
    readonly bool _karaoke;
    double FontSize => _karaoke ? 19 : 14;
    internal const double KaraokeLineHeight = 24;
    double LineHeight => _karaoke ? KaraokeLineHeight : 18;
    int MaxLines => _karaoke ? int.MaxValue : 2;
    const double SweepEdge = 26;
    const double RowEdgeSlack = 0.5;
    const double PartedRowSlack = 4;
    const char FirstJoinedLetter = '֐', LastJoinedLetter = 'ࣿ';

    const int DotCount = 3;
    const double DotSize = 6, DotGap = 5, DotInset = 1;
    const double SpentDimming = 1.75;
    const double FadeShare = 0.3;
    const double BreathSwell = 0.24;
    const double BreathSeconds = 1.8;

    static readonly Stopwatch Clock = Stopwatch.StartNew();
    static readonly double[] MaskOffsets = [0, 0, 1, 1];

    public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        nameof(Progress), typeof(double), typeof(Lyric), new FrameworkPropertyMetadata(0.0, (d, _) => ((Lyric)d).UpdateFill()));

    public static readonly DependencyProperty UnsungProperty = DependencyProperty.Register(
        nameof(Unsung), typeof(double), typeof(Lyric),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((Lyric)d).UpdateFill()));

    readonly string _words;
    readonly bool _wordless;
    readonly SolidColorBrush[] _dots = [];
    readonly ScaleTransform _breath = new(1, 1);
    FormattedText? _text;
    double[] _rowWidths = [];
    LinearGradientBrush[] _masks = [];
    Parting? _parting;
    FormattedText[] _letters = [];
    Point[] _letterOrigins = [];
    int[] _letterRows = [];
    bool _partMoving, _partPrepared;
    Typeface Face => new((FontFamily)GetValue(TextElement.FontFamilyProperty), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    public Lyric(string words, bool karaoke = false)
    {
        _karaoke = karaoke;
        _words = words;
        _wordless = karaoke ? string.IsNullOrWhiteSpace(words) : IsWordless(words);
        if (_wordless) _dots = Enumerable.Range(0, DotCount).Select(_ => new SolidColorBrush(Colors.White)).ToArray();
    }

    public static bool IsWordless(string words) => !words.Any(char.IsLetterOrDigit);

    public double Progress
    {
        get => (double)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    public double Unsung
    {
        get => (double)GetValue(UnsungProperty);
        set => SetValue(UnsungProperty, value);
    }

    protected override Size MeasureOverride(Size available)
    {
        double width = double.IsInfinity(available.Width) ? 0 : available.Width;
        if (_wordless)
        {
            UpdateFill();
            return new Size(width, LineHeight);
        }

        ReleaseParting();
        _text = new FormattedText(_words, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Face, FontSize, Brushes.White,
            VisualTreeHelper.GetDpi(this).PixelsPerDip)
        {
            MaxTextWidth = Math.Max(width, 1),
            MaxLineCount = MaxLines,
            Trimming = _karaoke ? TextTrimming.None : TextTrimming.CharacterEllipsis,
            LineHeight = LineHeight,
        };

        int rows = Math.Clamp((int)Math.Round(_text.Height / LineHeight), 1, MaxLines);
        _rowWidths = new double[rows];
        _masks = new LinearGradientBrush[rows];
        if (_karaoke && rows == 1) _rowWidths[0] = _text.Width;
        else if (_karaoke && _text.BuildHighlightGeometry(new Point()) is { } layout)
        {
            // Intersect each visual line through its middle. Adjacent lines can share one outline.
            for (int i = 0; i < rows; i++)
            {
                var strip = new RectangleGeometry(new Rect(0, (i + 0.5) * LineHeight, width, 1));
                var bounds = Geometry.Combine(layout, strip, GeometryCombineMode.Intersect, null).Bounds;
                _rowWidths[i] = bounds.IsEmpty ? _text.Width : bounds.Right;
            }
        }
        else if (_text.BuildHighlightGeometry(new Point()) is { } boxes)
        {
            Rect bounds = boxes.Bounds;
            foreach (Point point in boxes.GetFlattenedPathGeometry().Figures.SelectMany(figure => figure.Points()))
            {
                if (point.Y < bounds.Top + RowEdgeSlack) _rowWidths[0] = Math.Max(_rowWidths[0], point.X);
                if (point.Y > bounds.Bottom - RowEdgeSlack) _rowWidths[^1] = Math.Max(_rowWidths[^1], point.X);
            }
        }
        for (int i = 0; i < rows; i++)
        {
            _masks[i] = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, EndPoint = new Point(Math.Max(width, 1), 0) };
            foreach (double offset in MaskOffsets) _masks[i].GradientStops.Add(new GradientStop(Colors.Black, offset));
        }
        UpdateFill();
        return new Size(width, rows * LineHeight);
    }

    public bool Part(Point? pointer, double dt)
    {
        if (!_partPrepared && !_karaoke && _text != null && pointer is { } at &&
            at.Y >= -2 * LineHeight && at.Y <= _masks.Length * LineHeight + 2 * LineHeight)
        {
            _partPrepared = true;
            PrepareParting(Face, _text.MaxTextWidth, _masks.Length);
        }
        if (_parting == null) return false;
        bool moving = _parting.Advance(pointer, dt);
        if (moving || _partMoving) InvalidateVisual();
        _partMoving = moving;
        return moving;
    }

    internal void ReleaseParting()
    {
        if (!_partPrepared) return;
        _partPrepared = _partMoving = false;
        _parting = null;
        _letters = [];
        _letterOrigins = [];
        _letterRows = [];
        InvalidateVisual();
    }

    void PrepareParting(Typeface face, double width, int rows)
    {
        if (_words.Any(letter => letter is >= FirstJoinedLetter and <= LastJoinedLetter)) return;

        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var whole = new FormattedText(_words, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, FontSize, Brushes.White, pixelsPerDip)
        {
            MaxTextWidth = Math.Max(width, 1),
            LineHeight = LineHeight,
        };
        if (whole.Height > rows * LineHeight + RowEdgeSlack) return;

        int[] starts = StringInfo.ParseCombiningCharacters(_words);
        var letters = new List<FormattedText>();
        var origins = new List<Point>();
        var rowsOf = new List<int>();
        var middles = new List<Point>();
        for (int i = 0; i < starts.Length; i++)
        {
            int start = starts[i], length = (i + 1 < starts.Length ? starts[i + 1] : _words.Length) - start;
            if (char.IsWhiteSpace(_words[start]) || whole.BuildHighlightGeometry(new Point(), start, length) is not { } shape) continue;

            Rect box = shape.Bounds;
            int row = Math.Clamp((int)((box.Top + box.Height / 2) / LineHeight), 0, rows - 1);
            letters.Add(new FormattedText(_words.Substring(start, length), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                face, FontSize, Brushes.White, pixelsPerDip) { LineHeight = LineHeight });
            origins.Add(new Point(box.Left, row * LineHeight));
            rowsOf.Add(row);
            middles.Add(new Point(box.Left + box.Width / 2, (row + 0.5) * LineHeight));
        }
        _letters = [.. letters];
        _letterOrigins = [.. origins];
        _letterRows = [.. rowsOf];
        _parting = new Parting([.. middles]);
        _partMoving = false;
    }

    void UpdateFill()
    {
        if (_wordless)
        {
            UpdateDots();
            return;
        }

        double width = _masks.Length > 0 ? _masks[0].EndPoint.X : 0;
        Color unsung = Colors.Black.WithAlpha(Math.Clamp(Unsung, 0, 1));
        double at = Math.Clamp(Progress, 0, 1) * (_rowWidths.Sum() + SweepEdge * _rowWidths.Length);
        for (int i = 0; i < _masks.Length; i++)
        {
            double from = Math.Clamp(at, 0, _rowWidths[i] + SweepEdge) - SweepEdge;
            at -= _rowWidths[i] + SweepEdge;
            GradientStopCollection stops = _masks[i].GradientStops;
            stops[1].Offset = Math.Clamp(from / width, 0, 1);
            stops[2].Offset = Math.Clamp((from + SweepEdge) / width, 0, 1);
            stops[2].Color = stops[3].Color = unsung;
        }
    }

    void UpdateDots()
    {
        double spent = Math.Clamp(1 - SpentDimming * (1 - Unsung), 0, 1);
        double left = (1 - Math.Clamp(Progress, 0, 1)) * DotCount;
        for (int i = 0; i < DotCount; i++)
            _dots[i].Opacity = spent + (1 - spent) * Math.Clamp((left - i) / FadeShare, 0, 1);

        double breath = (1 - Math.Cos(Clock.Elapsed.TotalSeconds * 2 * Math.PI / BreathSeconds)) / 2;
        _breath.ScaleX = _breath.ScaleY = 1 + BreathSwell * (1 - spent) * breath;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_wordless) DrawDots(dc);
        else if (_text != null) DrawWords(dc, _text);
    }

    void DrawDots(DrawingContext dc)
    {
        for (int i = 0; i < DotCount; i++)
        {
            dc.PushTransform(new TranslateTransform(DotInset + DotSize / 2 + i * (DotSize + DotGap), LineHeight / 2));
            dc.PushTransform(_breath);
            dc.DrawEllipse(_dots[i], null, new Point(), DotSize / 2, DotSize / 2);
            dc.Pop();
            dc.Pop();
        }
    }

    void DrawWords(DrawingContext dc, FormattedText text)
    {
        if (Unsung >= 1)
        {
            DrawRow(dc, text, null);
            return;
        }

        double slack = _parting == null ? 0 : PartedRowSlack;
        for (int i = 0; i < _masks.Length; i++)
        {
            dc.PushClip(new RectangleGeometry(new Rect(0, i * LineHeight - slack, ActualWidth, LineHeight + 2 * slack)));
            dc.PushOpacityMask(_masks[i]);
            DrawRow(dc, text, i);
            dc.Pop();
            dc.Pop();
        }
    }

    void DrawRow(DrawingContext dc, FormattedText text, int? row)
    {
        if (_parting == null)
        {
            dc.DrawText(text, new Point());
            return;
        }

        for (int i = 0; i < _letters.Length; i++)
            if (row == null || _letterRows[i] == row) dc.DrawText(_letters[i], _letterOrigins[i] + _parting[i]);
    }
}
