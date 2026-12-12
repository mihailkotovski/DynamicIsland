using System.Windows;
using System.Windows.Controls;

namespace DynamicIsland;

public partial class ActivitiesView : UserControl
{
    public event Action? Changed, Back;

    public ActivitiesView() => InitializeComponent();

    internal void Refresh(LiveTask[] tasks)
    {
        EnabledSwitch.Set(Settings.Activities, IsVisible);
        Tasks.ItemsSource = tasks;
        Height = 96 + Math.Max(68, 54 * Math.Min(tasks.Length, 5));
        Hint.SetVisible(tasks.Length == 0);
        Hint.Text = !Settings.Activities ? "Следить за окнами операций и файлами в папке «Загрузки» на этом компьютере."
            : Settings.GameMode ? "Отслеживание приостановлено в игровом режиме."
            : "Пока нет операций. Здесь появятся загрузки и прогресс работы с файлами.";
    }

    void Enable_Click(object sender, RoutedEventArgs e)
    {
        Settings.Activities = !Settings.Activities;
        Changed?.Invoke();
    }

    void Back_Click(object sender, RoutedEventArgs e) => Back?.Invoke();
}
