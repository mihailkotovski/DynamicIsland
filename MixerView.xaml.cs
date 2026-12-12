using System.Windows;
using System.Windows.Controls;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Media;

namespace DynamicIsland;

public partial class MixerView : UserControl
{
    sealed class Row(AudioService.Channel channel) : INotifyPropertyChanged
    {
        public AudioService.Channel Channel { get; private set; } = channel;
        ImageSource? _picture;
        public event PropertyChangedEventHandler? PropertyChanged;
        public void Update(AudioService.Channel channel)
        {
            if (Channel == channel) return;
            Channel = channel;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        }

        public void SetPicture(ImageSource picture)
        {
            _picture = picture;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Badge)));
        }

        public string Name => Channel.Name;
        public string Label => Channel.Percent + "%";
        public object Badge => Channel.ProcessId switch
        {
            null => Channel.Muted || Channel.Percent == 0 ? Glyph.Mute : Channel.Percent < 50 ? Glyph.Quiet : Glyph.Loud,
            0 => Glyph.Windows,
            _ when Channel.ProcessId == Environment.ProcessId => Glyph.Rim,
            _ => (object?)_picture ?? StringInfo.GetNextTextElement(Name).ToUpperInvariant(),
        };
        public Brush Tint => Channel.Muted ? Brushes.Salmon : Brushes.White;
    }

    Row[]? _rows;
    AudioService? _audio;
    public event Action? Back;
    public MixerView()
    {
        InitializeComponent();
        Rows.NestedRow = hit => Master.IsAncestorOf(hit) ? Master : Apps.ContainerFromElement(hit) as FrameworkElement;
    }

    void Scroll_Changed(object sender, ScrollChangedEventArgs e)
    {
        if (Rows.IsMouseOver) Rows.FollowPointer();
    }

    internal void Refresh(AudioService audio)
    {
        if (IsMouseCaptureWithin) return;
        _audio = audio;
        ShowChannels(audio.Channels());
    }

    internal void ShowChannels(List<AudioService.Channel> channels)
    {
        if (_rows != null && _rows.Length == channels.Count &&
            _rows.Zip(channels).All(pair => pair.First.Channel.ProcessId == pair.Second.ProcessId && pair.First.Name == pair.Second.Name))
        {
            for (int i = 0; i < _rows.Length; i++) _rows[i].Update(channels[i]);
            return;
        }
        var existing = (_rows ?? []).ToDictionary(r => (r.Channel.ProcessId, r.Name));
        var pending = new List<(Row Row, AudioService.Channel Channel)>();
        var rows = channels.Select(channel =>
        {
            if (existing.TryGetValue((channel.ProcessId, channel.Name), out var row))
                row.Update(channel);
            else
            {
                row = new Row(channel);
                if (channel.ProcessId is > 0 && channel.ProcessId != Environment.ProcessId)
                    pending.Add((row, channel));
            }
            return row;
        }).ToArray();
        _rows = rows;
        if (pending.Count > 0)
            ShellImages.RunInBackground(() =>
            {
                foreach (var (row, channel) in pending)
                    if (LoadIcon(channel) is { } icon) Dispatcher.InvokeAsync(() => row.SetPicture(icon));
            });
        Master.Content = rows.FirstOrDefault(r => r.Channel.ProcessId == null);
        Master.SetVisible(Master.Content != null);
        var apps = rows.Where(r => r.Channel.ProcessId.HasValue).ToArray();
        Apps.ItemsSource = apps;
        Hint.Text = Master.Content == null ? "Нет устройства вывода" : "Запустите звук в приложении";
        Hint.SetVisible(apps.Length == 0);
        Height = 98 + 42 * Math.Clamp(apps.Length, 1, 6);
    }

    internal static ImageSource? LoadIcon(AudioService.Channel channel)
    {
        if (channel.ProcessId is not uint id) return null;
        try
        {
            using var process = Process.GetProcessById((int)id);
            if (process.ProcessName != channel.Name) return null;
            return process.MainModule?.FileName is { } path ? ShellImages.Icon(path, 40) : null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or ArgumentException or UnauthorizedAccessException)
        {
            // Protected apps and sessions that ended during lookup keep their initial.
            return null;
        }
    }

    void Back_Click(object sender, RoutedEventArgs e) => Back?.Invoke();

    void Slider_Changed(object? sender, EventArgs e)
    {
        if (sender is not Scrubber { DataContext: Row row } slider) return;
        _audio?.SetChannel(row.Channel.ProcessId, (int)slider.Value, false);
        row.Update(row.Channel with { Percent = (int)slider.Value, Muted = false });
    }

    void Mute_Click(object sender, RoutedEventArgs e)
    {
        if (_audio == null || sender is not Button { DataContext: Row row }) return;
        _audio.SetChannel(row.Channel.ProcessId, null, !row.Channel.Muted);
        Refresh(_audio);
    }
}
