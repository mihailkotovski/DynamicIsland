using System.Windows;
using System.Windows.Controls;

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
        GameModeSwitch.Set(Settings.GameMode, animate);
        EconomySwitch.Set(Settings.Economy, animate);
        ActivitiesSwitch.Set(Settings.Activities, animate);
        RefreshMonitor();
    }

    internal void RefreshMonitor()
    {
        DisplayName.Text = Settings.Monitor switch
        {
            "" => "Основной",
            Follow => "Активное окно",
            var id => Native.Displays().FirstOrDefault(d => d.Id == id)?.Label ?? "Основной · резерв",
        };
    }

    void Back_Click(object sender, RoutedEventArgs e) => Back?.Invoke();

    void Monitor_Click(object sender, RoutedEventArgs e)
    {
        string[] choices = ["", Follow, .. Native.Displays().Select(d => d.Id)];
        Settings.Monitor = choices[(Array.IndexOf(choices, Settings.Monitor) + 1) % choices.Length];
        Changed?.Invoke(nameof(Settings.Monitor));
    }

    void Toggle_Click(object sender, RoutedEventArgs e)
    {
        string setting = (string)((Button)sender).Tag;
        switch (setting)
        {
            case nameof(Settings.AutoHide): Settings.AutoHide = !Settings.AutoHide; break;
            case nameof(Settings.GameMode): Settings.GameMode = !Settings.GameMode; break;
            case nameof(Settings.Economy): Settings.Economy = !Settings.Economy; break;
            case nameof(Settings.Activities): Settings.Activities = !Settings.Activities; break;
        }
        Refresh(true);
        Changed?.Invoke(setting);
    }
}
