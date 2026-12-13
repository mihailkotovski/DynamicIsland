using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace DynamicIsland;

public sealed class RowList : StackPanel
{
    const double Radius = 12;
    const double HoverOpacity = 0.12, PressOpacity = 0.21;
    const double PressInsetX = 5, PressInsetY = 2;
    const double AppearSquish = 0.6;
    const double HiddenBelow = 0.05;

    readonly RectangleGeometry _shape = new() { RadiusX = Radius, RadiusY = Radius };
    readonly SolidColorBrush _fill = new(Colors.White) { Opacity = 0 };

    readonly Spring _top = new(0), _bottom = new(0);
    readonly Spring _shown = new(0), _squish = new(0);
    readonly FrameLoop _loop;
    bool _lit, _pressed;

    public RowList()
    {
        _loop = new FrameLoop(Advance);
        AddHandler(Mouse.MouseMoveEvent, new MouseEventHandler((_, _) => UpdateHighlight()), true);
        AddHandler(Mouse.MouseDownEvent, new MouseButtonEventHandler((_, _) => UpdateHighlight()), true);
        AddHandler(Mouse.MouseUpEvent, new MouseButtonEventHandler((_, _) => UpdateHighlight()), true);
        AddHandler(Mouse.LostMouseCaptureEvent, new MouseEventHandler((_, _) => UpdateHighlight()), true);
        MouseEnter += (_, _) => UpdateHighlight();
        MouseLeave += (_, _) => UpdateHighlight();
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) Reset();
        };
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.DrawGeometry(_fill, null, _shape);
    }

    internal bool FollowRowMotion { get; set; }

    public void FollowPointer()
    {
        Mouse.Synchronize();
        UpdateHighlight();
    }

    internal Func<Visual, FrameworkElement?>? NestedRow { get; set; }

    void UpdateHighlight()
    {
        FrameworkElement? row = InternalChildren.OfType<ButtonBase>().FirstOrDefault(button => button.IsMouseOver);
        if (row == null && IsMouseOver && Mouse.DirectlyOver is Visual hit)
            row = NestedRow?.Invoke(hit);
        Highlight(row);
    }

    internal void Highlight(FrameworkElement? row)
    {
        if (row != null) MoveTo(row);

        bool lit = row != null;
        bool pressed = row is ButtonBase button ? button.IsPressed : row is { IsMouseCaptureWithin: true };
        if (lit != _lit) _shown.Tune(lit ? 420 : 90, lit ? 41 : 19);
        if (pressed != _pressed) _squish.Tune(pressed ? 700 : 380, pressed ? 44 : 16);
        _lit = lit;
        _pressed = pressed;
        _shown.Target = lit ? 1 : 0;
        _squish.Target = pressed ? 1 : 0;
        _loop.Start();
    }

    void MoveTo(FrameworkElement row)
    {
        if (FollowRowMotion) _shape.Transform = row.RenderTransform;
        var parent = VisualTreeHelper.GetParent(row);
        double top = parent == this ? VisualTreeHelper.GetOffset(row).Y : row.TranslatePoint(default, this).Y;
        double bottom = top + row.RenderSize.Height;
        // Clip a nested row to the viewport so it can't cover a pinned control.
        for (var node = parent; node != this && node != null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is not ScrollViewer scroll) continue;
            double start = scroll.TranslatePoint(default, this).Y;
            top = Math.Max(top, start);
            bottom = Math.Min(bottom, start + scroll.ActualHeight);
            break;
        }
        if (_shown.Value < HiddenBelow)
        {
            _top.Snap(top);
            _bottom.Snap(bottom);
            _squish.Value = AppearSquish;
            return;
        }

        if (top != _top.Target)
        {
            bool down = top > _top.Target;
            (down ? _bottom : _top).Tune(560, 36);
            (down ? _top : _bottom).Tune(230, 26);
        }
        _top.Target = top;
        _bottom.Target = bottom;
    }

    void Reset()
    {
        _lit = _pressed = false;
        _shown.Snap(0);
        _squish.Snap(0);
        ApplyHighlight();
    }

    internal bool Advance(double dt)
    {
        bool moving = _top.Advance(dt);
        moving |= _bottom.Advance(dt);
        moving |= _shown.Advance(dt);
        moving |= _squish.Advance(dt);
        ApplyHighlight();
        return moving;
    }

    void ApplyHighlight()
    {
        double x = PressInsetX * _squish.Value, y = PressInsetY * _squish.Value;
        _shape.Rect = new Rect(x, _top.Value + y,
            Math.Max(ActualWidth - x * 2, 0), Math.Max(_bottom.Value - _top.Value - y * 2, 0));
        _fill.Opacity = Math.Clamp(_shown.Value, 0, 1)
            * (HoverOpacity + (PressOpacity - HoverOpacity) * Math.Clamp(_squish.Value, 0, 1));
    }
}
