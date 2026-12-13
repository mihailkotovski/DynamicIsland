using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static DynamicIsland.Motion;

namespace DynamicIsland;

public partial class ModesView : UserControl
{
    internal const string Follow = "active";
    public event Action? Back;
    internal event Action<string>? Changed;

    public ModesView() => InitializeComponent();

    internal void Refresh(bool animate)
    {
        AutoHideSwitch.Set(Settings.AutoHide, animate);
        foreach (var row in Rows.Children.OfType<RadioButton>())
            row.IsChecked = (IslandMode)row.Tag == Settings.Mode;
        RefreshMonitor(animate);
    }

    internal void RefreshMonitor(bool animate = true)
    {
        string label = Settings.Monitor switch
        {
            "" => "Основной",
            Follow => "Активное окно",
            var id => Native.Displays().FirstOrDefault(d => d.Id == id)?.Label ?? "Основной · резерв",
        };
        SetMonitorLabel(label, animate && SystemParameters.ClientAreaAnimation);
    }

    internal void SetMonitorLabel(string label, bool animate)
    {
        if (!animate || DisplayName.Text.Length == 0)
        {
            PreviousDisplay.BeginAnimation(OpacityProperty, null);
            PreviousMove.BeginAnimation(TranslateTransform.YProperty, null);
            DisplayName.BeginAnimation(OpacityProperty, null);
            DisplayMove.BeginAnimation(TranslateTransform.YProperty, null);
            DisplayName.Text = label;
            return;
        }
        if (DisplayName.Text == label) return;

        // A second click can arrive while the outgoing name is still more visible.
        if (DisplayName.Opacity >= PreviousDisplay.Opacity)
        {
            PreviousDisplay.Text = DisplayName.Text;
            PreviousMove.BeginAnimation(TranslateTransform.YProperty, Slide(DisplayMove.Y, -19, 170));
            PreviousDisplay.BeginAnimation(OpacityProperty, Slide(DisplayName.Opacity, 0, 145));
        }
        DisplayName.Text = label;
        DisplayMove.BeginAnimation(TranslateTransform.YProperty, Slide(20, 0, 270));
        DisplayName.BeginAnimation(OpacityProperty, Slide(0, 1, 230));

        static DoubleAnimation Slide(double from, double to, int ms) => new(from, to, Ms(ms))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop,
        };
    }

    void Back_Click(object sender, RoutedEventArgs e) => Back?.Invoke();

    void Monitor_Click(object sender, RoutedEventArgs e)
    {
        string[] choices = ["", Follow, .. Native.Displays().Select(d => d.Id)];
        Settings.Monitor = choices[(Array.IndexOf(choices, Settings.Monitor) + 1) % choices.Length];
        Changed?.Invoke(nameof(Settings.Monitor));
    }

    void AutoHide_Click(object sender, RoutedEventArgs e)
    {
        Settings.AutoHide = !Settings.AutoHide;
        AutoHideSwitch.Set(Settings.AutoHide, true);
        Changed?.Invoke(nameof(Settings.AutoHide));
    }

    void Mode_Click(object sender, RoutedEventArgs e)
    {
        var mode = (IslandMode)((RadioButton)sender).Tag;
        if (mode == Settings.Mode) return;
        Settings.Mode = mode;
        Changed?.Invoke(nameof(Settings.Mode));
    }
}
