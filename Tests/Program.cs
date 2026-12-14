using System.IO;
using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DynamicIsland;

static class Program
{
    static int _passed;

    static void Check(bool success, string scenario)
    {
        if (!success) throw new InvalidOperationException(scenario);
        Console.WriteLine($"PASS  {scenario}");
        _passed++;
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            Run(args);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    static void Run(string[] args)
    {
        if (args.Contains("--measure-lyrics"))
        {
            MeasureLyrics();
            return;
        }
        Timers();
        Displays();
        PlayerMotion();
        if (args.Contains("--overlay")) Overlay();
        if (args.Contains("--devices"))
        {
            using var audio = new AudioService();
            var channels = audio.Channels();
            int count = channels.Count;
            var apps = channels.Where(c => c.ProcessId > 0).ToArray();
            Console.WriteLine($"Loaded {apps.Count(c => MixerView.LoadIcon(c) != null)} of {apps.Length} audio app icons");
            Console.WriteLine($"Detected {Native.Displays().Length} display(s), {count} channels, volume callback active = {audio.Listening}");
            if (count > 0) Check(audio.Listening, "volume callback registered");
        }
        Files().GetAwaiter().GetResult();
        Lyrics().GetAwaiter().GetResult();
        Pages(args.Contains("--render"));
        Console.WriteLine($"{_passed} passed");
    }

    static void MeasureLyrics()
    {
        var size = new Size(340, double.PositiveInfinity);
        for (int pass = 0; pass < 4; pass++)
        {
            var rows = new Canvas();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            long start = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
            {
                var row = new Lyric($"Строка {i} для проверки прокрутки текста песни в плеере") { Width = 340 };
                rows.Children.Add(row);
                row.Measure(size);
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
            Console.WriteLine($"100 player rows: {allocated / 1048576d:F2} MiB allocated, {clock.Elapsed.TotalMilliseconds:F1} ms");
            GC.KeepAlive(rows);
        }
    }

    static void PlayerMotion()
    {
        const double dt = 1.0 / 60;
        var size = new Size(260, 20);
        foreach (bool solid in new[] { true, false })
        foreach (var hover in Enum.GetValues<SeekHover>())
        {
            var bar = new LineBar { Solid = solid };
            if (!solid) bar.SetLines([0, .4, .8], ["first", "second", "third"]);
            bar.Measure(size);
            bar.Arrange(new Rect(size));
            bool Settles(double? x)
            {
                for (int i = 0; i < 180; i++)
                    if (!bar.Advance(dt, x, hover)) return true;
                return false;
            }
            Check(Settles(null) && bar.Advance(dt, 55, hover) && Settles(55) &&
                bar.Advance(dt, null, hover) && Settles(null), $"bar settles on hover and leave ({hover}, solid={solid})");
            bar.Arrange(new Rect(size));
            Check(!bar.Advance(dt, null, hover) && bar.IsArrangeValid, "paused bar skips redraw");
        }
        var row = new Lyric("Весна, свет и ветер") { Width = 340 };
        row.Measure(new Size(340, double.PositiveInfinity));
        row.Arrange(new Rect(row.DesiredSize));
        var pointer = new Point(35, 8);
        Check(!row.Part(null, dt) && row.Part(pointer, dt), "player creates letter motion on demand");
        row.ReleaseParting();
        Check(!row.Part(null, dt) && row.Part(pointer, dt), "player can recreate released letters");
    }

    static void Overlay()
    {
        static void Pump(int milliseconds)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        foreach (var shape in Enum.GetValues<PointerLyricShape>())
        {
            bool over = false;
            using var overlay = new PointerLyric(new FontFamily("Segoe UI"), () => over);
            overlay.ShowLine("Строка для проверки движения", 0, 5, shape);
            Native.Hide(overlay.Handle);
            Pump(1250);
            var source = System.Windows.Interop.HwndSource.FromHwnd(overlay.Handle);
            var root = (ContainerVisual)source.RootVisual;
            var bounds = root.DescendantBounds;
            var image = new RenderTargetBitmap(1024, 512, 96, 96, PixelFormats.Pbgra32);
            image.Render(root);
            byte[] pixels = new byte[image.PixelWidth * image.PixelHeight * 4];
            image.CopyPixels(pixels, image.PixelWidth * 4, 0);
            Check(!bounds.IsEmpty && pixels.Any(b => b > 100), $"pointer {shape} renders visible glyphs");
            overlay.ShowLine("Следующая строчка", 1, 5, shape);
            Pump(600);
            Check(root.Children.Count == 1, $"pointer {shape} discards the outgoing line");
            over = true;
            Pump(1100);
            Check(overlay.Text.Length == 0, "pointer overlay releases hidden line after fade");
            overlay.ShowLine("Hidden", 1, 5);
            Check(overlay.Text.Length == 0, "hovering the island keeps the overlay asleep");
            over = false;
            overlay.ShowLine("Resume", 2, 5);
            Native.Hide(overlay.Handle);
            Check(overlay.Text == "Resume", "pointer overlay wakes after hover");
        }
    }

    sealed class Clock : TimeProvider
    {
        public long Seconds;
        public override long TimestampFrequency => 1;
        public override long GetTimestamp() => Seconds;
    }

    static void Timers()
    {
        var clock = new Clock();
        var timer = new Countdown(clock);
        timer.Start(TimeSpan.FromSeconds(10));
        clock.Seconds = 4;
        timer.Toggle();
        clock.Seconds = 40;
        Check(timer.Remaining.TotalSeconds == 6 && !timer.IsRunning, "pause retains remaining time");
        timer.Toggle();
        clock.Seconds = 47;
        Check(timer.Remaining == TimeSpan.Zero, "resume and expire");
        Check(!MainWindow.CanInterrupt(true, false, false, false), "volume cannot interrupt alarm");
        Check(!MainWindow.CanInterrupt(true, false, true, false), "forced notification cannot interrupt alarm");
        Check(MainWindow.CanInterrupt(true, true, true, true), "alarm in game mode");
        Check(!MainWindow.CanInterrupt(false, true, false, false), "game mode suppresses toasts");
    }

    static void Displays()
    {
        var primary = new Native.Display(1, "main", new(0, 0, 1920, 1080), true);
        var left = new Native.Display(2, "left", new(-2560, -180, 2560, 1440), false);
        Native.Display[] both = [left, primary];
        Check(MainWindow.ChooseDisplay(both, "", 2, null) == primary, "primary by default");
        Check(MainWindow.ChooseDisplay(both, "left", 1, null) == left, "pinned screen");
        Check(MainWindow.ChooseDisplay([primary], "left", 1, 2) == primary, "disconnected screen fallback");
        Check(MainWindow.ChooseDisplay(both, ModesView.Follow, 2, 1) == left, "follow active monitor");
        Check(MainWindow.ChooseDisplay(both, ModesView.Follow, 0, 2) == left, "keep monitor while interacting");
        Check(Settings.ResolveMode(-1, false, false) == IslandMode.Normal &&
            Settings.ResolveMode(-1, false, true) == IslandMode.Economy &&
            Settings.ResolveMode(-1, true, false) == IslandMode.Game, "restore legacy modes");
        Check(Settings.ResolveMode(-1, true, true) == IslandMode.Game, "preserve quiet mode for conflicting legacy switches");
        Check(Enum.GetValues<IslandMode>().All(mode => Settings.ResolveMode((int)mode, true, true) == mode),
            "saved mode overrides both legacy flags");
    }

    static async Task Files()
    {
        string folder = Directory.CreateTempSubdirectory("island-tests-").FullName;
        string path = Path.Combine(folder, "test.bin");
        try
        {
            File.WriteAllText(path, "old");
            File.WriteAllText(path + ".new", "new");
            try { await Updater.ReplaceExeAsync(path, async () => { await Task.Yield(); throw new InvalidOperationException(); }); }
            catch (InvalidOperationException) { }
            Check(File.ReadAllText(path) == "old", "launch failure restores original");
            try { await Updater.ReplaceExeAsync(path, () => Task.CompletedTask); }
            catch (IOException) { }
            Check(File.ReadAllText(path) == "old", "missing update restores original");
            File.WriteAllText(path + ".new", "new");
            await Updater.ReplaceExeAsync(path, () => Task.CompletedTask);
            Check(File.ReadAllText(path) == "new" && File.ReadAllText(path + ".old") == "old", "successful swap retains backup");
            File.WriteAllText(path + ".part", "data");
            using var service = new ActivityService();
            var now = DateTime.UtcNow;
            Check(service.Downloads(folder, now).Single() is { Percent: null, IsDownload: true, Waiting: false, Name: "test.bin" },
                "browser download shows file name without guessing progress");
            Check(service.Downloads(folder, now.AddSeconds(6)).Single().Waiting, "unchanged download stops moving");
            Check(!service.Downloads(folder, now.AddMinutes(2)).Any(), "ignore stale partial files");
            File.AppendAllText(path + ".part", "more data");
            Check(!service.Downloads(folder, now.AddMinutes(3)).Single().Waiting, "growth resumes the download indicator");
            File.Move(path + ".part", path + ".new");
            Check(SpinWait.SpinUntil(() => service.DownloadsChanged, 3000) &&
                !service.Downloads(folder, now.AddMinutes(3)).Any(), "rename completes a browser download");
            File.Move(path + ".new", path + ".crdownload");
            File.SetLastWriteTimeUtc(path + ".crdownload", now.AddMinutes(3));
            Check(SpinWait.SpinUntil(() => service.DownloadsChanged, 3000) &&
                service.Downloads(folder, now.AddMinutes(3)).Single().Name == "test.bin",
                "new partial file wakes the watcher before the fallback scan");
            File.Delete(path + ".crdownload");
            Check(!service.Downloads(folder, now.AddMinutes(3)).Any(), "remove a cancelled download");
        }
        finally
        {
            foreach (string suffix in new[] { "", ".old", ".new", ".part", ".crdownload" }) File.Delete(path + suffix);
            Directory.Delete(folder);
        }

        Check(ActivityService.FromCaption("explorer", "Выполнено 37%")?.Percent == 37, "Explorer progress");
        Check(ActivityService.FromCaption("7zG", "82 % Extract")?.Percent == 82, "archive progress");
        Check(ActivityService.FromCaption("IDMan", "62% demo.zip") is { IsDownload: true, Percent: 62 }, "download with known progress");
        Check(ActivityService.FromCaption("unknown", "50%") == null, "ignore unrelated windows");
    }

    sealed class FakeLyrics : HttpMessageHandler
    {
        public int Count;
        public readonly TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (Interlocked.Increment(ref Count) == 1)
            {
                Started.SetResult();
                using var callback = token.Register(() => Cancelled.TrySetResult());
                await Task.Delay(Timeout.Infinite, token);
            }
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent("""[{"duration":100,"syncedLyrics":"[00:02.00]two\n[00:00.00]one"}]""")
            };
        }
    }

    static async Task Lyrics()
    {
        var fake = new FakeLyrics();
        using var http = new HttpClient(fake);
        var lyrics = new LyricsService(http);
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lyrics.Changed += () => { if (!lyrics.IsPending) done.TrySetResult(); };
        var wait = TimeSpan.FromSeconds(5);
        lyrics.Track("old", "artist", LyricSource.Lrclib);
        await fake.Started.Task.WaitAsync(wait);
        lyrics.Track("new", "artist", LyricSource.Lrclib);
        await fake.Cancelled.Task.WaitAsync(wait);
        await done.Task.WaitAsync(wait);
        var duration = TimeSpan.FromSeconds(100);
        Check(lyrics.LinesFor(duration)[0].Text == "one", "cancel previous track and sort timestamps");
        lyrics.Track("", "", LyricSource.Lrclib);
        Check(lyrics.LinesFor(duration).Length == 0, "disable lyrics");
        lyrics.Track("new", "artist", LyricSource.Lrclib);
        Check(!lyrics.IsPending && fake.Count == 2 && lyrics.LinesFor(duration).Length == 2, "cached lyrics avoid HTTP");
    }

    static IEnumerable<T> Descendants<T>(DependencyObject item) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(item); i++)
        {
            var child = VisualTreeHelper.GetChild(item, i);
            if (child is T found) yield return found;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

    static void WrappedLyrics(KaraokeView page)
    {
        var line = (Lyric)((Button)page.Rows.Children[0]).Content;
        page.RefreshEdges();
        Check(line.ActualHeight == 48, "long phrase wraps onto two lines");
        Point origin = line.TranslatePoint(new Point(), page);

        int Brightest(int row)
        {
            var image = new RenderTargetBitmap((int)page.Width, (int)page.Height, 96, 96, PixelFormats.Pbgra32);
            image.Render(page);
            var box = new Int32Rect((int)origin.X, (int)origin.Y + 24 * row, (int)line.ActualWidth, 24);
            byte[] pixels = new byte[box.Width * box.Height * 4];
            image.CopyPixels(box, pixels, box.Width * 4, 0);
            return pixels.Max();
        }

        int first = Brightest(0), second = Brightest(1);
        Check(first > 235 && second is > 100 and < 185,
            $"first row lights up while second row stays dim ({first}, {second})");
        page.Fill(TimeSpan.FromSeconds(2.5));
        Check(Brightest(1) > 235, "second row lights up later");
        page.Fill(TimeSpan.FromSeconds(1));
        Check(Brightest(1) < 185, "seeking back resets second row");
    }

    static void KaraokeEdges(KaraokeView page, LyricsService.Line[] lines, bool render)
    {
        Button Row(int index) => (Button)page.Rows.Children[index];
        double Top(int index) => Row(index).TranslatePoint(new Point(), page.Scroll).Y;
        void Go(int index)
        {
            page.Update("Караоке", true, false, TimeSpan.FromSeconds(45), lines[index].Time, index, lines);
            page.FollowCurrent(wave: true);
        }
        void Settle()
        {
            for (int i = 0; i < 180; i++) if (!page.Step(1.0 / 60)) return;
            throw new InvalidOperationException("lyrics did not settle");
        }

        void Hover(int index, bool top, bool clipped)
        {
            page.Rows.Highlight(Row(index));
            for (int i = 0; i < 120 && page.Rows.Advance(1.0 / 60); i++) { }
            var image = new RenderTargetBitmap((int)page.Width, (int)page.Height, 96, 96, PixelFormats.Pbgra32);
            image.Render(page);
            int Alpha(int inset)
            {
                var p = page.Scroll.TranslatePoint(new Point(320, top ? inset : page.Scroll.ActualHeight - inset - 1), page);
                var pixel = new byte[4];
                image.CopyPixels(new Int32Rect((int)p.X, (int)p.Y, 1, 1), pixel, 4, 0);
                return pixel[3];
            }
            int edge = Alpha(0), mid = Alpha(10), inner = Alpha(20);
            string side = top ? "top" : "bottom";
            if (render && clipped) RenderPage(page, top ? "KaraokeHoverTop" : "KaraokeHoverBottom");
            Check(clipped ? edge < 3 && edge < mid && mid < inner : edge >= 28 && Math.Abs(inner - edge) <= 1,
                $"{side} hover {(clipped ? "fades when clipped" : "stays solid at song boundary")} ({edge}, {mid}, {inner})");
            page.Rows.Highlight(null);
            for (int i = 0; i < 120 && page.Rows.Advance(1.0 / 60); i++) { }
        }

        page.FollowCurrent();
        Check(Math.Abs(Top(0)) < 1, "first line starts at top");
        Hover(0, top: true, clipped: false);
        Go(5);
        Settle();
        var before = Top(5);
        double next = Top(6);
        Go(6);
        page.Step(0.03);
        Check(Top(5) < before && Math.Abs(Top(6) - next) < 0.01, "previous line leads the wave");
        page.Step(0.04);
        Check(Top(6) < next, "current line follows after the stagger");
        Settle();
        Check(Math.Abs(Top(6) + Row(6).ActualHeight / 2 - page.Scroll.ActualHeight / 2) < 1, "current line settles at center");
        if (render) RenderPage(page, "KaraokeMiddle");
        page.ScrollBy(Top(4) + Row(4).ActualHeight - 26);
        Settle();
        Hover(4, top: true, clipped: true);
        page.ScrollBy(Top(11) + 26 - page.Scroll.ActualHeight);
        Settle();
        Hover(11, top: false, clipped: true);
        page.FollowCurrent();
        Settle();
        Go(5);
        before = Top(6);
        next = Top(5);
        page.Step(0.03);
        Check(Top(6) > before && Math.Abs(Top(5) - next) < 0.01, "wave reverses on backward seek");
        Settle();
        Go(6);
        page.Step(0.05);
        Go(7);
        page.Step(0.04);
        Go(6);
        Settle();
        Check(Math.Abs(Top(6) + Row(6).ActualHeight / 2 - page.Scroll.ActualHeight / 2) < 1, "fast line changes settle correctly");
        Go(7);
        page.Step(0.03);
        page.ScrollBy(-90);
        Settle();
        Check(Math.Abs(Top(7) + Row(7).ActualHeight / 2 - page.Scroll.ActualHeight / 2 - 90) < 1, "wheel overrides a moving wave");
        page.FollowCurrent();
        Settle();
        Check(Math.Abs(Top(7) + Row(7).ActualHeight / 2 - page.Scroll.ActualHeight / 2) < 1, "resume following after manual scroll");
        int last = lines.Length - 1;
        page.ScrollBy(90);
        Settle();
        before = Top(last);
        Row(last).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Go(last);
        Check(Math.Abs(Top(last) - before) < 0.01, "clicking the last lyric does not jump");
        page.Step(0.08);
        Check(Top(last) < before && Top(last) + Row(last).ActualHeight > page.Scroll.ActualHeight,
            "last lyric scrolls through an intermediate position");
        Settle();
        double bottom = Top(last) + Row(last).ActualHeight;
        Check(Math.Abs(bottom - page.Scroll.ActualHeight) < 1, "last line ends at bottom");
        Hover(last, top: false, clipped: false);
        if (render) RenderPage(page, "KaraokeEnd");
        before = Top(0);
        Go(0);
        page.Step(0.05);
        Check(Top(0) > before && Top(0) < 0, "backward seek also animates");
        Settle();
        Check(Math.Abs(Top(0)) < 1, "backward seek ends at the first line");
    }

    static void RenderPage(FrameworkElement view, string name)
    {
        var image = new RenderTargetBitmap((int)view.Width, (int)view.Height, 96, 96, PixelFormats.Pbgra32);
        var background = new DrawingVisual();
        using (var dc = background.RenderOpen())
            dc.DrawRectangle(Brushes.Black, null, new Rect(view.RenderSize));
        image.Render(background);
        image.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = File.Create(Path.Combine(AppContext.BaseDirectory, name + ".png"));
        encoder.Save(stream);
    }

    static void TimerSetup(MainWindow window)
    {
        var presets = window.Presets;
        var buttons = presets.Children.OfType<Button>().ToArray();
        void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        bool Highlighted(Button button)
        {
            var page = window.TimerSetView;
            page.UpdateLayout();
            var image = new RenderTargetBitmap((int)page.Width, (int)page.Height, 96, 96, PixelFormats.Pbgra32);
            image.Render(page);
            var sample = button.TranslatePoint(new Point(button.ActualWidth / 2, 4), page);
            var pixel = new byte[4];
            image.CopyPixels(new Int32Rect((int)sample.X, (int)sample.Y, 1, 1), pixel, 4, 0);
            return pixel[3] > 45;
        }

        Check(buttons.All(button =>
        {
            var label = Descendants<ContentPresenter>(button).Single();
            double left = label.TranslatePoint(default, button).X;
            double right = button.ActualWidth - left - label.ActualWidth;
            return Math.Min(left, right) >= 7;
        }), "timer preset labels have clearance on both sides");
        Check(Highlighted(buttons[3]), "timer starts with 25 minutes highlighted");
        foreach (var button in buttons)
        {
            Click(button);
            Check(window.SetupText.Text == button.Tag + ":00" && Highlighted(button), $"timer preset {button.Tag}");
        }

        Click(buttons[1]);
        var less = window.LessButton;
        var more = window.MoreButton;
        Click(less);
        Check(window.SetupText.Text == "9:00" && !buttons.Any(Highlighted), "custom minutes clear the preset");
        Click(more);
        Check(window.SetupText.Text == "10:00" && Highlighted(buttons[1]), "stepping back restores the preset");
        for (int i = 0; i < 10; i++) Click(less);
        Check(window.SetupText.Text == "1:00", "timer stops at one minute");
        for (int i = 0; i < 99; i++) Click(more);
        Check(window.SetupText.Text == "99:00", "timer stops at 99 minutes");
        Click(buttons[3]);
        window.TimerSetView.UpdateLayout();
    }

    static void ModeAnimation(ModesView page)
    {
        var toggle = page.AutoHideSwitch;
        toggle.Set(!Settings.AutoHide, false);
        double before = toggle.ThumbPosition;
        page.Refresh(true);
        page.RefreshMonitor();
        Check(before == toggle.ThumbPosition, "monitor refresh preserves toggle starting position");
        page.Refresh(false);
        Check(before != toggle.ThumbPosition, "toggle has distinct end position");

        var choices = page.Rows.Children.OfType<RadioButton>().ToArray();
        Check(choices.Length == 3 && (IslandMode)choices.Single(row => row.IsChecked == true).Tag == Settings.Mode,
            "one active mode on open");
        foreach (var choice in choices)
        {
            choice.IsChecked = true;
            Check(choices.Single(row => row.IsChecked == true) == choice, $"exclusive selection of {choice.Tag}");
        }

        page.SetMonitorLabel("Основной", false);
        page.SetMonitorLabel("Активное окно", true);
        Check(page.PreviousDisplay.Text == "Основной" && page.DisplayName.Text == "Активное окно" &&
            page.DisplayMove.HasAnimatedProperties && page.PreviousMove.HasAnimatedProperties,
            "old and new monitor names slide together");
        const string screen = "Экран 12 · 3840×2160";
        page.SetMonitorLabel(screen, true);
        page.SetMonitorLabel(screen, true);
        Check(page.DisplayName.Text == screen && page.DisplayMove.HasAnimatedProperties,
            "rapid monitor changes keep the latest selection");
        page.SetMonitorLabel(screen, false);
        Check(page.PreviousDisplay.Opacity == 0 && page.DisplayName.Opacity == 1 && page.DisplayMove.Y == 0,
            "reopening the page clears unfinished transitions");
        page.UpdateLayout();
        Check(Descendants<TextBlock>(page).Where(text => text.ActualWidth > 0).All(text =>
        {
            var sample = new TextBlock { Text = text.Text, FontFamily = text.FontFamily, FontSize = text.FontSize,
                FontWeight = text.FontWeight };
            sample.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return sample.DesiredSize.Width <= text.ActualWidth + 1;
        }), "mode details and monitor resolution fit their rows");
        page.Refresh(false);
        page.UpdateLayout();
    }

    static void MixerHighlight(MixerView page, Scrubber[] sliders, bool render)
    {
        var rows = page.Rows;
        void Settle()
        {
            for (int i = 0; i < 120 && rows.Advance(1.0 / 60); i++) { }
        }
        int Alpha(int index)
        {
            var image = new RenderTargetBitmap((int)page.Width, (int)page.Height, 96, 96, PixelFormats.Pbgra32);
            image.Render(page);
            var point = sliders[index].TranslatePoint(new Point(0, 12), page);
            var pixel = new byte[4];
            image.CopyPixels(new Int32Rect(16, (int)point.Y, 1, 1), pixel, 4, 0);
            return pixel[3];
        }
        Check(Alpha(0) == 0, "mixer starts without a highlight");
        rows.Highlight(rows.NestedRow!(sliders[0]));
        Settle();
        Check(Alpha(0) >= 28 && Alpha(3) == 0, "master hover covers the row");
        rows.Highlight(rows.NestedRow(sliders[3]));
        rows.Advance(.06);
        Check(Alpha(1) >= 28, "highlight travels from master to app");
        Settle();
        Check(Alpha(0) == 0 && Alpha(3) >= 28, "app hover settles on the selected row");
        if (render) RenderPage(page, "MixerHover");
        rows.Highlight(null);
        Settle();
        Check(Alpha(3) == 0, "hover fades on leave");
    }

    static void MenuIcons(IEnumerable<Glyph> kinds)
    {
        static byte[] Frame(Glyph kind, double time)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) new MenuArt(dc, Brushes.White, time).Draw(kind);
            var image = new RenderTargetBitmap(24, 24, 96, 96, PixelFormats.Pbgra32);
            image.Render(visual);
            var pixels = new byte[24 * 24 * 4];
            image.CopyPixels(pixels, 24 * 4, 0);
            return pixels;
        }

        Glyph[] weather = [Glyph.Sun, Glyph.Moon, Glyph.Cloud, Glyph.CloudSun, Glyph.CloudMoon,
            Glyph.Rain, Glyph.Snow, Glyph.Storm, Glyph.Fog];
        foreach (var kind in kinds.Union(weather))
        {
            var rest = Frame(kind, 0);
            var end = Frame(kind, MenuArt.Duration);
            Check(rest.Any(value => value != 0) && !rest.SequenceEqual(Frame(kind, .36)) &&
                rest.Zip(end, (a, b) => Math.Abs(a - b)).Sum() < 256,
                $"{kind} animates and settles back to its original silhouette");
        }
    }

    static void BassBeats()
    {
        var rhythm = new BassRhythm();
        Check(Enumerable.Range(0, 10).All(_ => rhythm.Advance(.22, .02) == default),
            "quiet music does not trigger a beat");
        var hit = Enumerable.Range(0, 40).Select(i => rhythm.Advance(i == 0 ? .43 : .95, .02)).ToArray();
        Check(hit.Max(f => f.Nod) > .95 && hit.Skip(13).All(f => f.Nod == 0),
            "a rising kick produces one nod, sustained bass does not retrigger it");
        for (int i = 0; i < 12; i++) rhythm.Advance(.05, .02);
        for (int i = 0; i < 15; i++) rhythm.Advance(.85, .02);
        Check(hit[15].Sway > .5 && rhythm.Advance(.85, .02).Sway < -.5, "successive beats alternate the sway");
        rhythm.Reset();
        Check(rhythm.Advance(0, .02) == default, "pausing clears the groove");
    }

    static void BassFrames()
    {
        var eq = new Equalizer { Bars = 8, Few = 5 };
        var bass = new BassMascot { Meter = eq };
        var bounds = new Rect(0, 0, 210, 154);
        var idle = new BassMascot.Pose(new Rect(46, 24, 118, 34), 8, 0, 0, 0, 0, 0, 0);
        var music = idle with { Pill = new Rect(0, 24, 210, 34), Music = 1 };

        byte[] Frame(BassMascot.Pose pose, Int32Rect area)
        {
            bass.Place(pose);
            bass.Measure(bounds.Size);
            bass.Arrange(bounds);
            bass.UpdateLayout();
            var image = new RenderTargetBitmap((int)bounds.Width, (int)bounds.Height, 96, 96, PixelFormats.Pbgra32);
            image.Render(bass);
            var pixels = new byte[area.Width * area.Height * 4];
            image.CopyPixels(area, pixels, area.Width * 4, 0);
            return pixels;
        }

        var face = new Int32Rect(81, 24, 48, 34);
        var resting = Frame(idle, face);
        var leftEar = new Int32Rect(0, 12, 105, 12);
        var rightEar = new Int32Rect(105, 12, 105, 12);
        var flick = idle with { Gesture = new BassGesture(BassGesture.Kind.Twitch, 0, -1).At(.07) };
        Check(!Frame(idle, leftEar).SequenceEqual(Frame(flick, leftEar)) &&
            Frame(idle, rightEar).SequenceEqual(Frame(flick, rightEar)), "only the chosen ear twitches");
        var look = new BassGesture(BassGesture.Kind.Look, 0);
        Check(look.At(.6).Look > 0 && look.At(1.7).Look < 0 && look.At(look.Duration) == default &&
            !resting.SequenceEqual(Frame(idle with { Gesture = look.At(.6) }, face)), "Bass looks both ways and settles");
        var yawn = idle with { Gesture = new BassGesture(BassGesture.Kind.Yawn, 0).At(1.1) };
        Check(!Frame(idle, leftEar).SequenceEqual(Frame(yawn, leftEar)) &&
            Frame(yawn, new(102, 47, 6, 4)).Any(b => b != 0), "the yawn folds the ears and opens the mouth");
        var asleep = idle with { Sleep = 1 };
        var dream = asleep with { Gesture = new BassGesture(BassGesture.Kind.Dream, 0).At(.15) };
        Check(!Frame(asleep, rightEar).SequenceEqual(Frame(dream, rightEar)) &&
            !Frame(asleep, face).SequenceEqual(Frame(dream, face)), "a dream moves whiskers and one ear");
        Check(resting.Any(b => b != 0) && !resting.SequenceEqual(Frame(idle with { Sleep = 1 }, face)),
            "Bass closes his eyes at rest");
        foreach (int gap in new[] { 0, 2, 8, 18 })
            Check(!Frame(idle with { Gap = gap }, new(0, 0, 210, 24 - gap)).Any(b => b != 0),
                $"Bass stays within the {gap}px top gap");
        Check(!Frame(idle with { Clock = 1, Gaze = -1 }, new(62, 31, 44, 20)).Any(b => b != 0),
            "the clock has room when Bass moves aside");
        foreach (int height in new[] { 54, 100, 130 })
        {
            var pull = BassMascot.PullLayout.FromHeight(height);
            var stretched = idle with { Pill = new Rect(33, 24, 144, height), Clock = 1, Pull = pull };
            int middle = 24 + height / 2;
            Check(pull.Stack == 1 && pull.Zoom > 0 &&
                Frame(stretched, new(94, 26, 22, middle - 26)).Any(b => b != 0) &&
                !Frame(stretched, new(46, middle, 118, height / 2)).Any(b => b != 0),
                $"Bass stays above the centered clock during a pull to {height}px");
        }
        Check(BassMascot.PullLayout.FromHeight(34) == default, "cancelled pull restores the compact layout");
        Check(!Frame(music, new(7, 30, 138, 22)).Any(b => b != 0), "Bass leaves the cover and lyrics clear");
        Check(!Frame(idle, new(90, 16, 30, 8)).Any(b => b != 0) &&
            !Frame(idle, new(46, 28, 12, 26)).Any(b => b != 0) &&
            !Frame(idle, new(152, 28, 12, 26)).Any(b => b != 0), "Bass leaves the space between ears and the pill ends clear");
        var eyes = new Int32Rect(152, 30, 44, 22);
        var silent = Frame(music, eyes);
        var enjoy = music with { Gesture = new BassGesture(BassGesture.Kind.Enjoy, 0).At(.6) };
        Check(!silent.SequenceEqual(Frame(enjoy, eyes)) && !Frame(enjoy, new(188, 27, 11, 11)).Any(b => b != 0),
            "music can close the eyes happily without the greeting heart");
        var shake = music with { Gesture = new BassGesture(BassGesture.Kind.Shake, 0).At(.18) };
        var tint = Frame(shake, rightEar);
        Check(Enumerable.Range(0, tint.Length / 4).Any(i => tint[i * 4 + 2] > tint[i * 4 + 1] + 30)
            && !silent.SequenceEqual(Frame(shake, eyes)), "track change tints the ears and shakes the face");
        bass.Dance(new(1, -1));
        Check(!Frame(shake with { Gaze = -1 }, new(0, 27, 145, 28)).Any(b => b != 0),
            "even a shake with a nod and gaze leaves the lyrics clear");
        bass.Dance(default);
        var low = new float[SpectrumAnalyzer.Bands];
        low[0] = 1;
        var left = Frame(music, leftEar);
        var right = Frame(music, rightEar);
        eq.Tick(low, 0, true, 0, .05);
        bass.InvalidateVisual();
        Check(!left.SequenceEqual(Frame(music, leftEar)) && right.SequenceEqual(Frame(music, rightEar)),
            "a bass-only signal raises the low-frequency ear independently");
        eq.Bars = 8; // Reset the meter so the previous bass note cannot bleed into the treble test.
        var high = new float[SpectrumAnalyzer.Bands];
        high[^1] = 1;
        eq.Tick(high, 0, true, 0, .05);
        bass.InvalidateVisual();
        Check(left.SequenceEqual(Frame(music, leftEar)) && !right.SequenceEqual(Frame(music, rightEar)),
            "a treble-only signal raises the other ear independently");
        if (eq.Tick(null, .8, true, .5, .04)) bass.InvalidateVisual();
        Check(!silent.SequenceEqual(Frame(music, eyes)), "Bass uses current EQ levels");
        bass.Activity = true;
        Check(!Frame(music, eyes).Any(b => b != 0), "activity ring replaces the face without resizing the island");
        bass.Activity = false;
        Check(Frame(music, eyes).Any(b => b != 0), "Bass returns when the activity ends");
    }

    static void RowListLayouts(MainWindow window, FrameworkElement[] pages)
    {
        var root = (Visual)window.Content;
        var original = VisualTreeHelper.GetDpi(root);
        void SetDpi(DpiScale dpi)
        {
            VisualTreeHelper.SetRootDpi(root, dpi);
            // Offscreen DPI changes don't invalidate cached row measurements.
            foreach (var child in Descendants<UIElement>(root)) child.InvalidateMeasure();
        }

        foreach (double scale in new[] { 1, 1.25, 1.5, 1.75, 2 })
        {
            SetDpi(new DpiScale(scale, scale));
            foreach (var page in pages)
            {
                page.Visibility = Visibility.Visible;
                var size = new Size(page.Width, page.Height);
                page.Measure(size);
                page.Arrange(new Rect(size));
                foreach (var rows in Descendants<RowList>(page))
                    Check(VisualTreeHelper.GetDpi(rows).DpiScaleY == scale && VisualTreeHelper.GetClip(rows) == null,
                        $"{page.Name} row highlights fit at {scale:P0}");
                page.Visibility = Visibility.Collapsed;
            }
        }
        SetDpi(original);
    }

    static void Pages(bool render)
    {
        var app = new Application();
        BassBeats();
        BassFrames();
        var window = new MainWindow();
        int initialViews = window.Host.Children.Count;
        Check(initialViews == 16 && window.Height < 100, "compact startup defers menu pages");
        var modes = window.ModesPage;
        modes.Refresh(false);
        Check(window.Host.Children.Count == initialViews + 1 && window.ModesPage == modes,
            "first access creates a single reusable page");
        List<AudioService.Channel> channels = [new(null, "Общая громкость", 100, false),
            new(0, "Системные звуки", 100, false), new((uint)Environment.ProcessId, "DynamicIsland", 100, false),
            new(1, "Discord", 80, false), new(2, "Firefox", 100, true), new(3, "Music", 48, false)];
        window.MixerPage.ShowChannels(channels);
        LiveTask[] tasks = [new("Demo.zip", "Загрузка", "126 МБ", null, IsDownload: true), new("Файлы", "Выполнено 42%", "42%", 42)];
        window.ShowActivities(tasks);
        Check(window.Host.Children.Count == initialViews + 2, "activity changes leave hidden pages unloaded");
        Check(window.LiveName.Text == "Demo.zip" && window.LiveMore.Text == "+1" && window.LiveValue.Text == "126 МБ"
            && ReferenceEquals(window.MediaIndicator.DataContext, tasks[0]), "compact and media indicators share the leading download");
        Check(window.PlayerLyricBox.ToolTip == null && AutomationProperties.GetHelpText(window.PlayerLyricBox) == "Караоке",
            "karaoke help stays accessible without a hover popup");
        var lines = Enumerable.Range(0, 15).Select(i => new LyricsService.Line(TimeSpan.FromSeconds(i * 3), "Строка для проверки " + i)).ToArray();
        lines[0] = new(TimeSpan.Zero, "Swag, всё горит в пепле Blackberry slims'ов");
        window.KaraokePage.Update("Караоке", true, false, TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(1), 0, lines);
        Check(MainWindow.LineAt(lines, TimeSpan.FromSeconds(6)) == 2, "exact karaoke timestamp");
        Check(MainWindow.LineAt(lines, TimeSpan.FromSeconds(-1)) == -1, "before first lyric");
        TimeSpan? sought = null;
        window.KaraokePage.Seek += at => sought = at;
        ((Button)window.KaraokePage.Rows.Children[4]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(sought == TimeSpan.FromSeconds(12), "line click seeks to its timestamp");
        var menuKinds = new HashSet<Glyph>();
        FrameworkElement[] pages = [window.ModesPage, window.KaraokePage, window.MixerPage,
            window.ActivityView, window.ActivitiesPage, window.MenuView, window.SettingsView, window.LookView,
            window.LyricsPage, window.WeatherView, window.PlaceView, window.UpdatePage, window.QrView, window.TimerSetView, window.RecordSetView, window.ShelfView];
        Check(window.Host.Children.Count == 31, "all views load once");
        Check(!window.LookEdgeTop.IsFrozen && !window.LookMove.IsFrozen &&
            !window.ShelfEdgeLeft.IsFrozen && !window.ShelfMove.IsFrozen &&
            !window.UpdateNotesEdgeTop.IsFrozen && !window.UpdateNotesMove.IsFrozen,
            "lazy pages retain mutable masks and transforms");
        foreach (FrameworkElement view in pages)
        {
            view.Visibility = Visibility.Visible;
            view.Opacity = 1;
            var size = new Size(view.Width, view.Height);
            view.Measure(size);
            view.Arrange(new Rect(size));
            view.UpdateLayout();
            Check(view.ActualWidth == view.Width && view.ActualHeight == view.Height, view.Name + " layout");
            Check(view.ToolTip == null && Descendants<FrameworkElement>(view).All(element => element.ToolTip == null),
                view.Name + " has no hover tooltips");
            var icons = Descendants<Icon>(view).Where(icon => icon.Style == window.Resources["RowIcon"]
                || icon.Kind == Glyph.Search).ToArray();
            if (icons.Length > 0)
            {
                Check(icons.All(icon => icon.MotionSource is { } source && source.IsAncestorOf(icon)),
                    view.Name + " icons respond to their containing rows");
                menuKinds.UnionWith(icons.Select(icon => icon.Kind));
            }
            if (view == window.KaraokePage) WrappedLyrics(window.KaraokePage);
            if (view == window.ModesPage) ModeAnimation(window.ModesPage);
            if (view == window.LookView)
            {
                var rows = window.LookRows;
                Check(rows.ActualHeight + rows.Margin.Top + rows.Margin.Bottom <= view.ActualHeight,
                    "appearance settings fit without scrolling when previews are closed");
                var bassRow = Descendants<Button>(rows).Single(button => button.IsAncestorOf(window.BassSwitch));
                Check(bassRow.ToolTip == null && !string.IsNullOrWhiteSpace(AutomationProperties.GetHelpText(bassRow)),
                    "Bass help stays accessible without a hover popup");
            }
            if (view == window.TimerSetView) TimerSetup(window);
            if (view == window.MixerPage)
            {
                var sliders = Descendants<Scrubber>(view).ToArray();
                Check(sliders.Select(slider => slider.ThumbPosition).SequenceEqual(channels.Select(c => c.Percent / 100d)), "mixer sliders reflect levels");
                var buttons = Descendants<Button>(view).Where(b => b.Style == window.Resources["PlainButton"]).ToArray();
                Check(buttons.Select(b => b.Content).SequenceEqual(new object[] { Glyph.Loud, Glyph.Windows, Glyph.Rim, "D", "F", "M" }),
                    "mixer distinguishes master, system, island and apps without icons");
                MixerHighlight(window.MixerPage, sliders, render);
                channels[3] = channels[3] with { Percent = 62 };
                window.MixerPage.ShowChannels(channels);
                Check(sliders[3].ThumbPosition == .62 && sliders.SequenceEqual(Descendants<Scrubber>(view)), "volume refresh preserves mixer controls");
                using var process = System.Diagnostics.Process.GetCurrentProcess();
                var icon = MixerView.LoadIcon(new((uint)process.Id, process.ProcessName, 100, false));
                Check(icon is { IsFrozen: true }, "Windows executable icon is available across threads");
                buttons[5].SetCurrentValue(ContentControl.ContentProperty, icon);
                view.UpdateLayout();
                Check(Descendants<Image>(buttons[5]).Any(image => image.Source == icon), "mixer renders shell images");
            }
            if (view == window.ActivitiesPage)
            {
                var indicators = Descendants<ActivityIndicator>(view).ToArray();
                Check(indicators[1].Progress.Progress == .42 && indicators[1].Download.Visibility == Visibility.Collapsed,
                    "file operations show actual progress");
                var download = indicators[0];
                Check(download.Progress.Visibility == Visibility.Collapsed && download.Download.Visibility == Visibility.Visible,
                    "unknown download size uses an arrow without a ring");
                download.Advance(.22);
                double start = download.ArrowMove.Y;
                tasks[0] = tasks[0] with { Value = "128 МБ" };
                window.ShowActivities(tasks);
                view.UpdateLayout();
                Check(window.ActivityHit.ToolTip == null && window.ActivityView.ToolTip == null &&
                    AutomationProperties.GetHelpText(window.ActivityHit) == "Demo.zip · 128 МБ\nЗагрузка" &&
                    AutomationProperties.GetHelpText(window.ActivityView) == AutomationProperties.GetHelpText(window.ActivityHit),
                    "activity updates refresh accessible details without hover popups");
                Check(Descendants<ActivityIndicator>(view).First() == download && download.ArrowMove.Y == start,
                    "size refresh keeps the arrow in motion");
                download.Advance(.17);
                Check(download.ArrowMove.Y > start && download.ArrowStretch.ScaleY > 1 && download.TrayMove.Y == 0,
                    "arrow stretches during the dive, before impact");
                download.Advance(.13);
                Check(download.TrayMove.Y > 1 && download.ArrowStretch.ScaleY < 1, "tray yields as the arrow compresses");
                download.Advance(.17);
                Check(download.TrayMove.Y < 0 && download.ArrowMove.Y < 0, "tray and arrow rebound");
                download.Advance(.31);
                Check(Math.Abs(download.ArrowMove.Y) < .001 && Math.Abs(download.ArrowStretch.ScaleY - 1) < .001 &&
                    download.TrayMove.Y == 0 && download.Arrow.Opacity == 1, "cycle returns to rest without blinking");
                download.Advance(.52);
                window.ShowActivities([tasks[0] with { Waiting = true }, tasks[1]]);
                view.UpdateLayout();
                Check(download.ArrowMove.Y == 0 && download.ArrowStretch.Value.IsIdentity &&
                    download.TrayMove.Y == 0 && download.TrayStretch.Value.IsIdentity, "waiting restores the resting pose");
                window.ShowActivities(tasks);
                view.UpdateLayout();
            }
            if (render) RenderPage(view, view.Name);
            if (view == window.MixerPage)
            {
                var mixer = window.MixerPage;
                mixer.ShowChannels([.. channels, new(4, "Player", 50, false), new(5, "Browser", 20, false)]);
                var full = new Size(mixer.Width, mixer.Height);
                mixer.Measure(full);
                mixer.Arrange(new Rect(full));
                mixer.Scroll.ScrollToVerticalOffset(24);
                mixer.UpdateLayout();
                var first = Descendants<Scrubber>(mixer.Apps).First();
                mixer.Rows.Highlight(mixer.Rows.NestedRow!(first));
                for (int i = 0; i < 120 && mixer.Rows.Advance(1.0 / 60); i++) { }
                var image = new RenderTargetBitmap((int)full.Width, (int)full.Height, 96, 96, PixelFormats.Pbgra32);
                image.Render(mixer);
                int y = (int)mixer.Scroll.TranslatePoint(default, mixer).Y;
                var pixels = new byte[4 * 18];
                image.CopyPixels(new Int32Rect(30, y - 9, 1, 18), pixels, 4, 0);
                Check(mixer.Scroll.VerticalOffset == 24 && pixels[3] == 0 && pixels[^1] >= 28,
                    "partly scrolled highlight stays below master");
            }
            if (view == window.KaraokePage)
            {
                KaraokeEdges(window.KaraokePage, lines, render);
                window.KaraokePage.ReleaseRows();
                Check(window.KaraokePage.Rows.Children.Count == 0, "release hidden karaoke rows");
                window.KaraokePage.Update("Караоке", true, false, TimeSpan.FromSeconds(45), lines[4].Time, 4, lines);
                Check(window.KaraokePage.Rows.Children.Count == lines.Length, "reopen karaoke on the same song");
            }
            view.Visibility = Visibility.Collapsed;
        }
        window.MixerPage.ShowChannels(channels);
        RowListLayouts(window, pages);
        window.ShowActivities([]);
        Check(AutomationProperties.GetHelpText(window.ActivityHit) == "" && AutomationProperties.GetHelpText(window.ActivityView) == "",
            "finished activities clear accessible details");
        Check(menuKinds.Contains(Glyph.Gear) && menuKinds.Contains(Glyph.Search), "menu and search use motion icons");
        MenuIcons(menuKinds);
        static void Click(FrameworkElement page, string label)
        {
            var button = Descendants<Button>(page).Single(b => b.Content is Grid grid &&
                grid.Children.OfType<TextBlock>().Any(text => text.Text == label));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        Check(!Descendants<TextBlock>(window.MenuView).Concat(Descendants<TextBlock>(window.ModesPage))
            .Any(text => text.Text == "Текущие операции"), "no duplicate entries in menu or modes");
        Click(window.SettingsView, "Текущие операции");
        Check(window.ActivitiesPage.Visibility == Visibility.Visible, "open activities via settings");
        Descendants<Button>(window.ActivitiesPage).First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(window.SettingsView.Visibility == Visibility.Visible, "activities return to settings");
        Click(window.SettingsView, "Экран и режимы");
        Check(window.ModesPage.Visibility == Visibility.Visible, "open modes via settings");
        var list = (RowList)window.ModesPage.Content;
        ((Button)list.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click(window.SettingsView, "Экран и режимы");
        Check(list.Children.Cast<UIElement>().All(row => row.RenderTransform is TranslateTransform { HasAnimatedProperties: true }),
            "mode rows slide individually from settings");
        window.FinishEdgePull(new Vector(50, 1), true);
        window.FinishEdgePull(new Vector(0, 14), true);
        window.FinishEdgePull(new Vector(0, 0), true);
        Check(window.MenuView.Visibility == Visibility.Collapsed, "horizontal, short and cancelled pulls keep menu closed");
        window.FinishEdgePull(new Vector(3, 35), true);
        Check(window.Height > 600, "window expands for the open menu");
        Check(window.MenuView.Visibility == Visibility.Visible && window.MenuView.IsHitTestVisible,
            "downward pull on the strip opens the main menu");
        app.Shutdown();
    }
}
