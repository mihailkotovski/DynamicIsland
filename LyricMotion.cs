using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DynamicIsland;

static class LyricMotion
{
    const double LineStagger = 0.04;
    public const int FadeMs = 300;
    public static double RestScale => Settings.LyricEffects ? 0.94 : 1;

    public static Spring ScrollSpring() => new(0, 170, 22);

    public static double Delay(int row, int current, bool up)
    {
        int behind = 1 + (up ? row - current : current - row);
        return Math.Clamp(behind, 0, 5) * LineStagger;
    }

    public static void Highlight(Lyric line, ScaleTransform scale, bool active, Duration duration,
        double restOpacity, double unsungOpacity)
    {
        double size = active ? 1 : RestScale;
        double opacity = active ? 1 : restOpacity;
        double unsung = active ? unsungOpacity : 1;
        if (duration.TimeSpan == TimeSpan.Zero)
        {
            line.BeginAnimation(UIElement.OpacityProperty, null);
            line.BeginAnimation(Lyric.UnsungProperty, null);
            scale.AnimateScale(null);
            line.Opacity = opacity;
            line.Unsung = unsung;
            scale.ScaleX = scale.ScaleY = size;
            return;
        }

        line.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(opacity, duration));
        line.BeginAnimation(Lyric.UnsungProperty, new DoubleAnimation(unsung, duration));
        scale.AnimateScale(new DoubleAnimation(size, duration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
    }
}
