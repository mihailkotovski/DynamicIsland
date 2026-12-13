using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DynamicIsland;

sealed partial class LyricsService
{
    public readonly record struct Line(TimeSpan Time, string Text);

    sealed record Candidate(double Duration, double End, Line[] Lines);

    delegate Task<Candidate[]> Source(string title, string artist, CancellationToken token);

    const string SearchUrl = "https://lrclib.net/api/search?";
    const string OwnAgent = "DynamicIsland/1.0";
    const string TitleSeparator = " - ";
    const double DurationTolerance = 4;
    const double EndSlack = 1;
    const double MinTimeline = 1;
    const double RestretchAfter = 0.5;
    const double MinUsualDuration = 30;
    const double MinStretch = 0.5, MaxStretch = 2;
    const int Attempts = 2;
    const int RetryDelayMs = 1500;
    const int MaxMinutes = 24 * 60;

    static readonly Line[] None = [];
    static readonly HttpClient SharedClient = CreateClient();
    readonly HttpClient _http;
    readonly Source[] _sources;

    public LyricsService(HttpClient? client = null)
    {
        _http = client ?? SharedClient;
        _sources = [FromLrclib, FromDeezer, FromNetEase, FromQqMusic, FromKugou, FromPaxsenix];
    }

    const string Rework = @"remix|rmx|sped\s*up|speed\s*up|slowed|reverb|nightcore|hardstyle|phonk|bootleg|mashup|ремикс";

    static readonly Regex Noise = new(
        @"\s*[\(\[][^\)\]]*\b(official|video|audio|lyrics?|visuali[sz]er|remaster(ed)?|hd|hq|4k|mv|feat|ft|prod|edit|mix|version|cover|клип|премьера|"
        + Rework + @")\b[^\)\]]*[\)\]]",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex Reworked = new(@"\b(" + Rework + @")\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex ReworkTail = new(@"\s*[-–—+]?\s*\b(" + Rework + @")\b.*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex Pipes = new(@"\s*\|[^|]*\|\s*|\s+\|\s.*$", RegexOptions.Compiled);
    static readonly Regex Channel = new(@"\s*-\s*Topic$|\s*VEVO$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex Stamped = new(@"^((?:\[\d+:\d+(?:\.\d+)?\])+)(.*)$", RegexOptions.Compiled);
    static readonly Regex Stamp = new(@"\[(\d+):(\d+(?:\.\d+)?)\]", RegexOptions.Compiled);

    Candidate[][] _found = [];
    Line[] _stretched = None;
    double _stretchedFor;
    bool _reworked;
    string _trackKey = "";
    const int CacheSize = 24, MaxCachedLines = 12_000;
    int _cachedLines;
    readonly Dictionary<string, Candidate[][]> _cache = [];
    readonly Queue<(string Key, int Lines)> _order = new();
    CancellationTokenSource? _request;

    public event Action? Changed;

    public bool IsPending { get; private set; }

    public void Track(string title, string artist, LyricSource sources)
    {
        string key = title + "\n" + artist + "\n" + sources;
        if (key == _trackKey) return;

        _trackKey = key;
        _found = [];
        _stretched = None;
        _stretchedFor = 0;
        _reworked = Reworked.IsMatch(title);
        Cancel();
        if (title.Length == 0) return;
        if (_cache.TryGetValue(key, out var cached))
        {
            _found = cached;
            Changed?.Invoke();
            return;
        }
        IsPending = true;
        _request = new CancellationTokenSource();
        _ = LoadAsync(title, artist, sources, _request);
    }

    public void Cancel()
    {
        _request?.Cancel();
        _request = null;
        IsPending = false;
    }

    public Line[] LinesFor(TimeSpan duration)
    {
        double seconds = duration.TotalSeconds;
        if (seconds < MinTimeline) return None;

        Line[] best = None;
        double bestGap = DurationTolerance;
        foreach (Candidate[] source in _found)
        {
            foreach (Candidate candidate in source)
            {
                if (candidate.End > seconds + EndSlack) continue;
                double gap = Math.Abs(candidate.Duration - seconds);
                if (gap > bestGap || (gap == bestGap && best.Length > 0)) continue;
                best = candidate.Lines;
                bestGap = gap;
            }
            if (best.Length > 0) break;
        }
        if (best.Length > 0 || !_reworked) return best;

        if (Math.Abs(seconds - _stretchedFor) > RestretchAfter)
        {
            _stretched = Stretch(seconds);
            _stretchedFor = seconds;
        }
        return _stretched;
    }

    public TimeSpan UsualLength => _reworked ? TimeSpan.Zero : TimeSpan.FromSeconds(UsualCandidate()?.Duration ?? 0);

    Candidate? UsualCandidate() => _found.SelectMany(source => source).Where(c => c.Duration >= MinUsualDuration && c.End <= c.Duration + EndSlack)
        .GroupBy(c => Math.Round(c.Duration)).OrderByDescending(g => g.Count()).FirstOrDefault()?.First();

    Line[] Stretch(double seconds)
    {
        Candidate? usual = UsualCandidate();
        if (usual == null) return None;

        double ratio = seconds / usual.Duration;
        if (ratio is < MinStretch or > MaxStretch) return None;
        return Array.ConvertAll(usual.Lines, line => new Line(line.Time * ratio, line.Text));
    }

    async Task LoadAsync(string title, string artist, LyricSource sources, CancellationTokenSource request)
    {
        using var lifetime = request;
        var found = new Candidate[_sources.Length][];
        Array.Fill(found, []);
        await Task.WhenAll(_sources.Select((source, rank) =>
            sources.HasFlag((LyricSource)(1 << rank)) ? LoadFromAsync(source, rank, title, artist, request.Token, found) : Task.CompletedTask));
        if (request.IsCancellationRequested) return;
        _request = null;
        int lines = found.Sum(set => set.Sum(candidate => candidate.Lines.Length));
        if (lines is > 0 and <= MaxCachedLines)
        {
            while (_order.Count >= CacheSize || _cachedLines + lines > MaxCachedLines)
            {
                var oldest = _order.Dequeue();
                _cache.Remove(oldest.Key);
                _cachedLines -= oldest.Lines;
            }
            _cache[_trackKey] = found;
            _order.Enqueue((_trackKey, lines));
            _cachedLines += lines;
        }
        IsPending = false;
        Changed?.Invoke();
    }

    async Task LoadFromAsync(Source source, int rank, string title, string artist, CancellationToken token, Candidate[][] found)
    {
        try { found[rank] = await Task.Run(() => source(title, artist, token), token); }
        catch { }
        if (token.IsCancellationRequested || found[rank].Length == 0) return;

        _found = found;
        _stretchedFor = 0;
        Changed?.Invoke();
    }

    async Task<Candidate[]> FromLrclib(string title, string artist, CancellationToken token)
    {
        foreach (string query in Queries(title, artist))
        {
            using JsonDocument? json = await AskAsync(token, SearchUrl + query);
            if (json == null || json.RootElement.ValueKind != JsonValueKind.Array) continue;

            Candidate[] found = json.RootElement.EnumerateArray().Select(ToCandidate).OfType<Candidate>().ToArray();
            if (found.Length > 0) return found;
        }
        return [];
    }

    static Candidate? ToCandidate(JsonElement item)
    {
        if (!item.TryGetProperty("syncedLyrics", out JsonElement synced) || synced.ValueKind != JsonValueKind.String) return null;
        if (!item.TryGetProperty("duration", out JsonElement duration) || duration.ValueKind != JsonValueKind.Number) return null;
        return Timed(synced.GetString()!, duration.GetDouble());
    }

    static Candidate? Timed(string lrc, double duration)
    {
        Line[] lines = Parse(lrc);
        if (lines.Length == 0) return null;
        double end = lines.LastOrDefault(line => line.Text.Length > 0).Time.TotalSeconds;
        return new Candidate(duration, end, lines);
    }

    async Task<JsonDocument?> AskAsync(CancellationToken token, string url, string? site = null, string? pass = null, string? body = null)
    {
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            try
            {
                token.ThrowIfCancellationRequested();
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, url);
                if (body != null) request.Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
                if (pass != null) request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", pass);
                if (site != null)
                {
                    request.Headers.Referrer = new Uri(site);
                    request.Headers.UserAgent.ParseAdd(Browser);
                }
                else
                {
                    request.Headers.UserAgent.ParseAdd(OwnAgent);
                }
                using HttpResponseMessage response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                response.EnsureSuccessStatusCode();
                using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
                return await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token);
            }
            catch (HttpRequestException)
            {
                if (attempt + 1 < Attempts) await Task.Delay(RetryDelayMs, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception ex) when (ex is OperationCanceledException or JsonException)
            {
                return null;
            }
        }
        return null;
    }

    static IEnumerable<string> Queries(string title, string artist)
    {
        (string song, string by) = Cleaned(title, artist);

        if (by.Length > 0) yield return $"track_name={Uri.EscapeDataString(song)}&artist_name={Uri.EscapeDataString(by)}";

        int dash = song.IndexOf(TitleSeparator, StringComparison.Ordinal);
        if (dash > 0)
        {
            yield return $"track_name={Uri.EscapeDataString(song[(dash + TitleSeparator.Length)..])}&artist_name={Uri.EscapeDataString(song[..dash])}";
            yield return "q=" + Uri.EscapeDataString(song.Replace(TitleSeparator, " "));
        }
        else
        {
            yield return "q=" + Uri.EscapeDataString(by.Length > 0 ? by + " " + song : song);
        }
    }

    static (string Song, string By) Cleaned(string title, string artist)
    {
        string song = ReworkTail.Replace(Pipes.Replace(Noise.Replace(title, ""), " "), "").Replace('—', '-').Replace('–', '-').Trim();
        return (song.Length == 0 ? title : song, Channel.Replace(artist, "").Trim());
    }

    static Line[] Parse(string lrc)
    {
        var lines = new List<Line>();
        foreach (string raw in lrc.Split('\n'))
        {
            Match stamped = Stamped.Match(raw.Trim());
            if (!stamped.Success) continue;

            string text = stamped.Groups[2].Value.Trim();
            foreach (Match stamp in Stamp.Matches(stamped.Groups[1].Value))
            {
                if (!int.TryParse(stamp.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int minutes)
                    || !double.TryParse(stamp.Groups[2].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double rest)
                    || rest >= 60 || minutes > MaxMinutes) continue;
                lines.Add(new Line(TimeSpan.FromSeconds(minutes * 60 + rest), text));
            }
        }
        return lines.OrderBy(line => line.Time).ToArray();
    }

    static HttpClient CreateClient()
    {
        return new HttpClient(new HttpClientHandler { AutomaticDecompression = System.Net.DecompressionMethods.All }) { Timeout = TimeSpan.FromSeconds(15) };
    }
}
