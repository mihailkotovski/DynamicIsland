using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static DynamicIsland.Motion;

namespace DynamicIsland;

public sealed class Digits : ContentControl
{
    readonly StackPanel _cells = new() { Orientation = Orientation.Horizontal };
    readonly List<TextBlock?> _glyphs = [];
    Canvas? _leading;
    string _text = "";
    bool _rollingDown = true;

    public Digits()
    {
        Focusable = false;
        IsTabStop = false;
        UseLayoutRounding = false;
        Content = _cells;
    }

    public bool? RollDown { get; set; }
    public bool QuickRoll { get; set; }

    public string Text
    {
        get => _text;
        set
        {
            value ??= "";
            if (value == _text) return;
            _rollingDown = RollDown ?? IsDecrease(_text, value) ?? _rollingDown;
            _text = value;
            Render(value, IsVisible && (!QuickRoll || SystemParameters.ClientAreaAnimation));
        }
    }

    static bool? IsDecrease(string was, string next)
    {
        if (!was.Any(char.IsAsciiDigit) || !next.Any(char.IsAsciiDigit)) return null;
        string a = string.Concat(was.Where(char.IsAsciiDigit)).TrimStart('0');
        string b = string.Concat(next.Where(char.IsAsciiDigit)).TrimStart('0');
        int order = a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.CompareOrdinal(a, b);
        return order == 0 ? null : order > 0;
    }

    double TravelDistance => Math.Round(FontSize * (QuickRoll ? .86 : .5));
    double BlurRadius => QuickRoll ? 2.5 : Math.Clamp(FontSize * .4, 4, 12);

    void Render(string text, bool animate)
    {
        if (_leading != null && (!animate || text.Length != _glyphs.Count))
        {
            _cells.Children.Remove(_leading);
            _leading = null;
        }
        while (_glyphs.Count > text.Length)
        {
            var cell = (Grid)_cells.Children[0];
            _cells.Children.RemoveAt(0);
            if (animate && QuickRoll && _glyphs.Count == text.Length + 1 && _glyphs[0] is { } digit)
            {
                // A zero-width canvas lets the tens digit roll out while the new time recenters.
                _leading = new Canvas { Children = { cell } };
                Canvas.SetLeft(cell, -_cells.ActualWidth);
                _cells.Children.Add(_leading);
                AnimateOut(cell, digit);
            }
            _glyphs.RemoveAt(0);
        }
        while (_glyphs.Count < text.Length)
        {
            _cells.Children.Insert(0, new Grid());
            _glyphs.Insert(0, null);
        }

        for (int i = 0; i < text.Length; i++)
        {
            string symbol = text[i].ToString();
            TextBlock? old = _glyphs[i];
            if (old?.Text == symbol) continue;
            if (animate && QuickRoll && old is { Opacity: < .65 })
            {
                // Retarget a digit still rolling in instead of restarting its fade on every wheel tick.
                old.Text = symbol;
                continue;
            }

            var cell = (Grid)_cells.Children[i];
            var next = new TextBlock { Text = symbol, RenderTransform = new TranslateTransform() };
            Typography.SetNumeralAlignment(next, FontNumeralAlignment.Tabular);
            _glyphs[i] = next;

            if (!animate) cell.Children.Clear();
            else if (QuickRoll && cell.Children.Count > 1) cell.Children.RemoveAt(0);
            cell.Children.Add(next);
            if (!animate) continue;

            if (old != null) AnimateOut(cell, old);
            AnimateIn(next);
        }
    }

    void AnimateOut(Grid cell, TextBlock glyph)
    {
        glyph.AnimateBlur(0, BlurRadius, Ms(QuickRoll ? 150 : 220), keep: true);
        ((TranslateTransform)glyph.RenderTransform).BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(_rollingDown ? TravelDistance : -TravelDistance, Ms(QuickRoll ? 245 : 260))
            {
                EasingFunction = new CubicEase { EasingMode = QuickRoll ? EasingMode.EaseOut : EasingMode.EaseIn }
            });

        var fade = new DoubleAnimation(0, Ms(QuickRoll ? 150 : 200));
        fade.Completed += (_, _) =>
        {
            cell.Children.Remove(glyph);
            if (_leading != null && cell.Parent == _leading && cell.Children.Count == 0)
            {
                _cells.Children.Remove(_leading);
                _leading = null;
            }
        };
        glyph.BeginAnimation(OpacityProperty, fade);
    }

    void AnimateIn(TextBlock glyph)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        glyph.AnimateBlur(BlurRadius, 0, Ms(QuickRoll ? 165 : 320), ease);
        ((TranslateTransform)glyph.RenderTransform).BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(_rollingDown ? -TravelDistance : TravelDistance, 0, Ms(QuickRoll ? 245 : 380)) { EasingFunction = ease });
        glyph.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Ms(QuickRoll ? 155 : 260))
        {
            EasingFunction = QuickRoll ? new QuadraticEase { EasingMode = EasingMode.EaseOut } : null
        });
    }
}
