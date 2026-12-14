using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace DynamicIsland;

public partial class MainWindow
{
    internal MixerView MixerPage => (MixerView)GetView(View.Mixer);
    internal ModesView ModesPage => (ModesView)GetView(View.Modes);
    internal ActivitiesView ActivitiesPage => (ActivitiesView)GetView(View.Activities);
    internal KaraokeView KaraokePage => (KaraokeView)GetView(View.Karaoke);

    internal Grid MenuView => (Grid)GetView(View.Menu);
    Digits MenuTimer => (Digits)MenuView.FindName(nameof(MenuTimer));
    Icon MenuRecordIcon => (Icon)MenuView.FindName(nameof(MenuRecordIcon));
    Digits MenuRecord => (Digits)MenuView.FindName(nameof(MenuRecord));
    Digits MenuShelf => (Digits)MenuView.FindName(nameof(MenuShelf));
    Icon MenuWeatherIcon => (Icon)MenuView.FindName(nameof(MenuWeatherIcon));
    Digits MenuWeather => (Digits)MenuView.FindName(nameof(MenuWeather));

    internal Grid SettingsView => (Grid)GetView(View.Settings);
    TextBlock LyricsState => (TextBlock)SettingsView.FindName(nameof(LyricsState));
    TextBlock ActivityCount => (TextBlock)SettingsView.FindName(nameof(ActivityCount));
    Toggle RimSwitch => (Toggle)SettingsView.FindName(nameof(RimSwitch));
    Toggle AppVolumeSwitch => (Toggle)SettingsView.FindName(nameof(AppVolumeSwitch));
    Toggle NetworkSwitch => (Toggle)SettingsView.FindName(nameof(NetworkSwitch));
    Toggle WeatherSwitch => (Toggle)SettingsView.FindName(nameof(WeatherSwitch));
    Toggle FullscreenSwitch => (Toggle)SettingsView.FindName(nameof(FullscreenSwitch));
    Toggle AutostartSwitch => (Toggle)SettingsView.FindName(nameof(AutostartSwitch));
    TextBlock UpdateText => (TextBlock)SettingsView.FindName(nameof(UpdateText));

    internal Grid LyricsPage => (Grid)GetView(View.Lyrics);
    Toggle LyricsSwitch => (Toggle)LyricsPage.FindName(nameof(LyricsSwitch));
    Toggle LyricEffectsSwitch => (Toggle)LyricsPage.FindName(nameof(LyricEffectsSwitch));
    Toggle LyricPartingSwitch => (Toggle)LyricsPage.FindName(nameof(LyricPartingSwitch));
    Segments PointerLyricSegments => (Segments)LyricsPage.FindName(nameof(PointerLyricSegments));
    UniformGrid SourceChips => (UniformGrid)LyricsPage.FindName(nameof(SourceChips));

    internal Grid UpdatePage => (Grid)GetView(View.Update);
    StackPanel UpdateBody => (StackPanel)UpdatePage.FindName(nameof(UpdateBody));
    TextBlock UpdateVersion => (TextBlock)UpdatePage.FindName(nameof(UpdateVersion));
    TextBlock UpdateFrom => (TextBlock)UpdatePage.FindName(nameof(UpdateFrom));
    internal StackPanel UpdateNotes => (StackPanel)UpdatePage.FindName(nameof(UpdateNotes));
    Border UpdateNotesBox => (Border)UpdatePage.FindName(nameof(UpdateNotesBox));
    internal GradientStop UpdateNotesEdgeTop => (GradientStop)UpdatePage.FindName(nameof(UpdateNotesEdgeTop));
    GradientStop UpdateNotesEdgeBottom => (GradientStop)UpdatePage.FindName(nameof(UpdateNotesEdgeBottom));
    TextBlock UpdateNotesText => (TextBlock)UpdatePage.FindName(nameof(UpdateNotesText));
    internal TranslateTransform UpdateNotesMove => (TranslateTransform)UpdatePage.FindName(nameof(UpdateNotesMove));
    Button UpdateButton => (Button)UpdatePage.FindName(nameof(UpdateButton));
    Grid UpdateLoad => (Grid)UpdatePage.FindName(nameof(UpdateLoad));
    Ring UpdateRing => (Ring)UpdatePage.FindName(nameof(UpdateRing));
    TextBlock UpdateBytes => (TextBlock)UpdatePage.FindName(nameof(UpdateBytes));

    internal Grid LookView => (Grid)GetView(View.Look);
    internal GradientStop LookEdgeTop => (GradientStop)LookView.FindName(nameof(LookEdgeTop));
    GradientStop LookEdgeBottom => (GradientStop)LookView.FindName(nameof(LookEdgeBottom));
    internal RowList LookRows => (RowList)LookView.FindName(nameof(LookRows));
    internal TranslateTransform LookMove => (TranslateTransform)LookView.FindName(nameof(LookMove));
    Button SizeRow => (Button)LookView.FindName(nameof(SizeRow));
    Scrubber SizeSlider => (Scrubber)LookView.FindName(nameof(SizeSlider));
    Digits SizeText => (Digits)LookView.FindName(nameof(SizeText));
    Button GapRow => (Button)LookView.FindName(nameof(GapRow));
    Scrubber GapSlider => (Scrubber)LookView.FindName(nameof(GapSlider));
    Digits GapText => (Digits)LookView.FindName(nameof(GapText));
    Toggle GlassSwitch => (Toggle)LookView.FindName(nameof(GlassSwitch));
    internal Toggle BassSwitch => (Toggle)LookView.FindName(nameof(BassSwitch));
    Segments DotsSegments => (Segments)LookView.FindName(nameof(DotsSegments));
    Segments SeekStyleSegments => (Segments)LookView.FindName(nameof(SeekStyleSegments));
    Segments SeekHoverSegments => (Segments)LookView.FindName(nameof(SeekHoverSegments));
    TextBlock BackdropText => (TextBlock)LookView.FindName(nameof(BackdropText));
    Icon BackdropChevron => (Icon)LookView.FindName(nameof(BackdropChevron));
    Border BackdropTiles => (Border)LookView.FindName(nameof(BackdropTiles));
    UniformGrid BackdropStrip => (UniformGrid)LookView.FindName(nameof(BackdropStrip));
    TextBlock LyricChangeText => (TextBlock)LookView.FindName(nameof(LyricChangeText));
    Icon LyricChangeChevron => (Icon)LookView.FindName(nameof(LyricChangeChevron));
    Border LyricChangeTiles => (Border)LookView.FindName(nameof(LyricChangeTiles));
    UniformGrid LyricChangeStrip => (UniformGrid)LookView.FindName(nameof(LyricChangeStrip));
    TextBlock AccentText => (TextBlock)LookView.FindName(nameof(AccentText));
    UniformGrid AccentStrip => (UniformGrid)LookView.FindName(nameof(AccentStrip));

    internal Grid WeatherView => (Grid)GetView(View.Weather);
    StackPanel WeatherBody => (StackPanel)WeatherView.FindName(nameof(WeatherBody));
    Grid WeatherNow => (Grid)WeatherView.FindName(nameof(WeatherNow));
    Icon WeatherIcon => (Icon)WeatherView.FindName(nameof(WeatherIcon));
    Digits WeatherDegrees => (Digits)WeatherView.FindName(nameof(WeatherDegrees));
    TextBlock WeatherSky => (TextBlock)WeatherView.FindName(nameof(WeatherSky));
    TextBlock WeatherFeels => (TextBlock)WeatherView.FindName(nameof(WeatherFeels));
    TextBlock WeatherWind => (TextBlock)WeatherView.FindName(nameof(WeatherWind));
    UniformGrid WeatherHours => (UniformGrid)WeatherView.FindName(nameof(WeatherHours));
    StackPanel WeatherNote => (StackPanel)WeatherView.FindName(nameof(WeatherNote));
    TextBlock WeatherNoteTitle => (TextBlock)WeatherView.FindName(nameof(WeatherNoteTitle));
    TextBlock WeatherNoteText => (TextBlock)WeatherView.FindName(nameof(WeatherNoteText));
    Button WeatherAction => (Button)WeatherView.FindName(nameof(WeatherAction));
    TextBlock PlaceText => (TextBlock)WeatherView.FindName(nameof(PlaceText));

    internal Grid PlaceView => (Grid)GetView(View.Place);
    StackPanel PlaceBody => (StackPanel)PlaceView.FindName(nameof(PlaceBody));
    Icon PlaceAutoCheck => (Icon)PlaceView.FindName(nameof(PlaceAutoCheck));
    TextBlock PlaceHint => (TextBlock)PlaceView.FindName(nameof(PlaceHint));
    TextBox PlaceQuery => (TextBox)PlaceView.FindName(nameof(PlaceQuery));
    RowList PlaceResults => (RowList)PlaceView.FindName(nameof(PlaceResults));
    TextBlock PlaceStatus => (TextBlock)PlaceView.FindName(nameof(PlaceStatus));

    internal Grid QrView => (Grid)GetView(View.Qr);

    internal Grid TimerSetView => (Grid)GetView(View.TimerSet);
    internal Button LessButton => (Button)TimerSetView.FindName(nameof(LessButton));
    internal Digits SetupText => (Digits)TimerSetView.FindName(nameof(SetupText));
    TranslateTransform SetupMove => (TranslateTransform)TimerSetView.FindName(nameof(SetupMove));
    internal Button MoreButton => (Button)TimerSetView.FindName(nameof(MoreButton));
    internal UniformGrid Presets => (UniformGrid)TimerSetView.FindName(nameof(Presets));

    internal Grid RecordSetView => (Grid)GetView(View.RecordSet);
    StackPanel RecordSetWords => (StackPanel)RecordSetView.FindName(nameof(RecordSetWords));
    TextBlock RecordSetCaption => (TextBlock)RecordSetView.FindName(nameof(RecordSetCaption));
    TextBlock RecordSetTitle => (TextBlock)RecordSetView.FindName(nameof(RecordSetTitle));
    Button RecordStart => (Button)RecordSetView.FindName(nameof(RecordStart));

    internal Grid ShelfView => (Grid)GetView(View.Shelf);
    Button ShelfClear => (Button)ShelfView.FindName(nameof(ShelfClear));
    Rectangle ShelfZone => (Rectangle)ShelfView.FindName(nameof(ShelfZone));
    Button ShelfHint => (Button)ShelfView.FindName(nameof(ShelfHint));
    TextBlock ShelfHintText => (TextBlock)ShelfView.FindName(nameof(ShelfHintText));
    TextBlock ShelfHintMore => (TextBlock)ShelfView.FindName(nameof(ShelfHintMore));
    Border ShelfStrip => (Border)ShelfView.FindName(nameof(ShelfStrip));
    internal GradientStop ShelfEdgeLeft => (GradientStop)ShelfView.FindName(nameof(ShelfEdgeLeft));
    GradientStop ShelfEdgeRight => (GradientStop)ShelfView.FindName(nameof(ShelfEdgeRight));
    StackPanel ShelfTiles => (StackPanel)ShelfView.FindName(nameof(ShelfTiles));
    internal TranslateTransform ShelfMove => (TranslateTransform)ShelfView.FindName(nameof(ShelfMove));

    static void PrepareView(FrameworkElement view)
    {
        view.RenderTransformOrigin = new Point(0.5, 0.5);
        view.RenderTransform = CreateViewTransforms();
        view.Visibility = Visibility.Collapsed;
        view.Opacity = 0;
    }

    FrameworkElement GetView(View key)
    {
        if (_views.TryGetValue(key, out var existing)) return existing;
        // Each page gets its own namescope. Cache it before initializing its controls.
        var template = (DataTemplate)Host.Resources[key.ToString()];
        var view = (FrameworkElement)template.LoadContent();
        PrepareView(view);
        _views.Add(key, view);
        Host.Children.Add(view);
        switch (view)
        {
            case ModesView modes:
                modes.Back += () => ShowPanel(Panel.Settings);
                modes.Changed += ModesChanged;
                break;
            case MixerView mixer:
                mixer.Back += () => ShowPanel(Panel.Menu);
                break;
            case ActivitiesView activities:
                activities.Back += () => ShowPanel(Panel.Settings);
                activities.Changed += SyncActivities;
                activities.Refresh(_activities);
                break;
            case KaraokeView karaoke:
                karaoke.Back += () => ShowPanel(Panel.Player);
                karaoke.Seek += at =>
                {
                    if (_media.Seekable && _media.Duration > TimeSpan.Zero)
                        _media.Seek(Math.Clamp(at / _media.Duration, 0, 1));
                };
                break;
        }
        switch (key)
        {
            case View.Menu:
                MenuTimer.Foreground = _timerTint;
                MenuTimer.Text = _countdown.IsActive ? TimerText.Text : "";
                MenuRecord.Foreground = _recordTint;
                MenuRecord.Text = _obs.Recording ? RecordText.Text : "";
                MenuShelf.Text = _shelf.Items.Count > 0 ? _shelf.Items.Count.ToString() : "";
                SyncRecordIcon();
                SyncWeather();
                break;
            case View.Settings:
                UpdateSwitches(false);
                RefreshActivityCount();
                RefreshUpdatePage();
                break;
            case View.Lyrics: UpdateSwitches(false); break;
            case View.Update: RefreshUpdatePage(); break;
            case View.TimerSet: UpdatePresetSelection(); break;
            case View.RecordSet: SyncRecordSetPage(); break;
            case View.Look: RefreshLookPage(); break;
            case View.Weather:
                PrepareWeatherHours();
                SyncWeather();
                break;
            case View.Shelf: RefreshShelfTiles(); break;
        }
        return view;
    }
}
