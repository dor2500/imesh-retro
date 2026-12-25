using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IMesh;

public record Album(string Id, string Title, string Artist, string Year, long Downloads) { public string Pic { get; init; } public long DeezerId => Id.StartsWith("dz:") && long.TryParse(Id[3..], out var n) ? n : 0; public string Cover => Pic ?? "https://archive.org/services/img/" + Uri.EscapeDataString(Id); }

/// <summary>Freely licensed music and films from the Internet Archive. It publishes SHA-1 for every file, so its copies and the peers' copies of a file merge.</summary>
public sealed class Archive
{
    readonly Settings set; HttpClient web; string proxyKey;
    public Archive(Settings s) => set = s;
    public HttpClient Web
    {
        get
        {
            var key = set.Proxy ? set.ProxyHost + ":" + set.ProxyPort : ""; if (web != null && key == proxyKey) return web;
            var h = new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(12), MaxConnectionsPerServer = 12, AutomaticDecompression = DecompressionMethods.All };
            if (set.Proxy && set.ProxyHost.Length > 0) { h.UseProxy = true; h.Proxy = new WebProxy($"socks5://{set.ProxyHost}:{set.ProxyPort}"); }
            proxyKey = key; web = new HttpClient(h) { Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = 32 << 20 }; web.DefaultRequestHeaders.UserAgent.ParseAdd("iMesh-Retro/4.5"); return web;
        }
    }
    const string Free = "(licenseurl:*creativecommons* OR licenseurl:*publicdomain*) AND NOT access-restricted-item:true";
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, List<Hit>> items = new();
    async Task<JsonDocument> Json(string url, CancellationToken ct)
    {
        using var t = CancellationTokenSource.CreateLinkedTokenSource(ct); t.CancelAfter(25000); return JsonDocument.Parse(await Web.GetByteArrayAsync(url, t.Token));
    }
    static string S(JsonElement e, string k) => !e.TryGetProperty(k, out var v) ? "" : v.ValueKind == JsonValueKind.Array ? v.GetArrayLength() > 0 ? v[0].ToString() : "" : v.ToString();

    static string Words(string text) => string.Join(" AND ", new string(text.Select(c => char.IsLetterOrDigit(c) || c == '\'' ? c : ' ').ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(8).Select(w => $"(title:({w}) OR creator:({w}) OR subject:({w}))"));
    async Task<List<Album>> Query(string q, string sort, int rows, CancellationToken ct)
    {
        using var d = await Json("https://archive.org/advancedsearch.php?q=" + Uri.EscapeDataString(q) + "&fl[]=identifier&fl[]=title&fl[]=creator&fl[]=year&fl[]=downloads&sort[]=" + Uri.EscapeDataString(sort) + "&rows=" + rows + "&output=json", ct);
        return d.RootElement.GetProperty("response").GetProperty("docs").EnumerateArray().Select(e => new Album(S(e, "identifier"), Wire.Cut(S(e, "title")), Wire.Cut(S(e, "creator")), S(e, "year"), long.TryParse(S(e, "downloads"), out var n) ? n : 0)).Where(a => a.Id.Length > 0).ToList();
    }
    /// <summary>Albums of the net labels, by genre: what the Discover tab shows.</summary>
    public Task<List<Album>> Albums(string genre, string sort, int rows, CancellationToken ct) => Query($"collection:netlabels AND mediatype:audio AND {(genre.Length > 0 ? $"subject:(\"{genre}\") AND " : "")}{Free}", sort, rows, ct);
    public Task<List<Album>> Find(string text, int rows, CancellationToken ct) => Words(text) is { Length: > 0 } w ? Query($"{w} AND mediatype:audio AND {Free}", "downloads desc", rows, ct) : Task.FromResult(new List<Album>());
    public async Task<List<Hit>> Tracks(string id, string type, CancellationToken ct)
    {
        if (!items.TryGetValue(id, out var l)) { using var d = await Json("https://archive.org/metadata/" + Uri.EscapeDataString(id), ct); l = Files(id, d.RootElement).ToList(); if (items.Count > 400) items.Clear(); items[id] = l; }
        return l.Where(h => type == "All" || Kind.Of(h.Name) == type).ToList();
    }

    public async Task Search(string text, string type, Action<Hit> found, CancellationToken ct)
    {
        var words = Words(text); if (words.Length == 0) return;
        var kinds = type == "Music" ? "audio" : type == "Video" ? "movies" : "audio OR movies";
        var ids = (await Query($"{words} AND mediatype:({kinds}) AND {Free}", "downloads desc", 30, ct)).Select(a => a.Id).ToList();
        await Parallel.ForEachAsync(ids, new ParallelOptions { MaxDegreeOfParallelism = 6, CancellationToken = ct }, async (id, t) =>
        {
            try { foreach (var h in (await Tracks(id, type, t)).Take(60)) found(h); }
            catch (Exception e) when (!ct.IsCancellationRequested && e is HttpRequestException or JsonException or OperationCanceledException or KeyNotFoundException or InvalidOperationException) { }
        });
    }
    static IEnumerable<Hit> Files(string id, JsonElement r)
    {
        if (!r.TryGetProperty("files", out var fs) || !r.TryGetProperty("metadata", out var md)) yield break; if (S(md, "access-restricted-item") == "true") yield break;
        string artist = S(md, "creator"), item = S(md, "title"); int.TryParse(S(md, "date").Split('-')[0], out int year);
        var best = new Dictionary<string, (int rank, JsonElement f)>();
        foreach (var f in fs.EnumerateArray())
        {
            var n = S(f, "name"); var ext = Path.GetExtension(n).ToLowerInvariant(); if (n.Length == 0 || S(f, "private") == "true") continue;
            int rank = ext switch { ".mp3" => 5, ".flac" => 3, ".ogg" => 2, ".wav" => 1, ".mp4" => 5, ".mpeg" or ".mpg" or ".avi" or ".webm" => 2, _ => 0 };
            if (rank == 0 || n.StartsWith("__ia") || n.Contains("_thumb") || n.Contains(".thumbs/") || n.StartsWith("_")) continue;
            var k = Kind.Of(n);
            if (S(f, "format").StartsWith("64Kbps") || n.Contains("_64kb")) rank = 1; else if (S(f, "source") == "original") rank++;
            var key = k + "|" + System.Text.RegularExpressions.Regex.Replace(Path.ChangeExtension(n, null), @"(_vbr|_64kb|_512kb|\.ia|_text)$", ""); if (!best.TryGetValue(key, out var b) || rank > b.rank) best[key] = (rank, f);
        }
        foreach (var (_, f) in best.Values)
        {
            var n = S(f, "name"); long.TryParse(S(f, "size"), out long size); var len = S(f, "length"); double sec = 0;
            if (len.Contains(':')) foreach (var p in len.Split(':')) sec = sec * 60 + (double.TryParse(p, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0); else double.TryParse(len, System.Globalization.CultureInfo.InvariantCulture, out sec);
            string title = S(f, "title"), who = S(f, "artist"); if (who.Length == 0) who = S(f, "creator");
            var h = new Hit { Name = n, Size = size, Sha1 = S(f, "sha1"), Title = title.Length > 0 ? title : item, Author = who.Length > 0 ? who : artist, Album = S(f, "album") is { Length: > 0 } al ? al : item, Category = S(f, "genre"), Year = year, Length = sec, Bitrate = sec > 1 && Kind.Of(n) == "Music" ? (int)(size * 8 / sec / 1000) : 0, Desc = "archive.org/details/" + id, Item = id, Track = int.TryParse(S(f, "track").Split('/')[0], out int tn) ? tn : 0 };
            if (!h.Valid()) continue; h.Clean();
            h.Sources.Add(new Source { Url = "https://archive.org/download/" + Uri.EscapeDataString(id) + "/" + string.Join('/', n.Split('/').Select(Uri.EscapeDataString)), Nick = "archive.org" }); yield return h;
        }
    }
}

public class Download
{
    public string Key { get; set; } = Guid.NewGuid().ToString("N"); public Hit Info { get; set; } public List<Source> Sources { get; set; } = new(); public string Status { get; set; } = "Pending";
    public string Done { get; set; } = ""; public int Chunk { get; set; } public string Final { get; set; } = ""; public string Error { get; set; } = ""; public int Retries { get; set; }
    [JsonIgnore] public bool[] Have; [JsonIgnore] public HashSet<int> Busy = new(); [JsonIgnore] public long Got; [JsonIgnore] public double Speed; [JsonIgnore] public long Mark; [JsonIgnore] public CancellationTokenSource Cts; [JsonIgnore] public int Boost = 4;
    [JsonIgnore] public int Chunks => (int)((Info.Size + Chunk - 1) / Chunk); [JsonIgnore] public bool Active => Cts != null;
    [JsonIgnore] public double Progress => Status == "Completed" ? 1 : Math.Min(1, Got / (double)Info.Size);
    public string Part(string dir) => Path.Combine(dir, Key + ".part");
    public void Init() { Have = new bool[Chunks]; if (Done.Length > 0) try { var b = Convert.FromBase64String(Done); for (int i = 0; i < Have.Length && i / 8 < b.Length; i++) Have[i] = (b[i / 8] >> (i % 8) & 1) != 0; } catch (FormatException) { } Count(); }
    public void Count() { long g = 0; for (int i = 0; i < Have.Length; i++) if (Have[i]) g += Len(i); Got = g; }
    public int Len(int i) => (int)Math.Min(Chunk, Info.Size - (long)i * Chunk);
    public void Pack() { var b = new byte[(Have.Length + 7) / 8]; for (int i = 0; i < Have.Length; i++) if (Have[i]) b[i / 8] |= (byte)(1 << (i % 8)); Done = Convert.ToBase64String(b); }
}

/// <summary>Swarming downloader: every file is cut into chunks that are fetched from several sources at once and checked against its SHA-1.</summary>
public sealed class Transfers
{
    readonly Settings set; readonly Library lib; readonly Mesh mesh; readonly Archive arc; public readonly List<Download> Items = new(); readonly string dir = Path.Combine(Settings.Dir, "incomplete");
    public event Action<Download> Finished; readonly System.Threading.Timer timer; bool saving; public double Rate; long total, lastTick = Environment.TickCount64; long lastLocate;
    public Transfers(Settings s, Library l, Mesh m, Archive a)
    {
        set = s; lib = l; mesh = m; arc = a; Directory.CreateDirectory(dir);
        try { var f = Path.Combine(Settings.Dir, "downloads.json"); if (File.Exists(f)) foreach (var d in JsonSerializer.Deserialize<List<Download>>(File.ReadAllText(f))) if (d.Info != null && d.Info.Valid() && d.Chunk >= 65536) { d.Init(); if (!File.Exists(d.Part(dir))) { d.Have = new bool[d.Chunks]; d.Got = 0; } if (d.Status is "Running" or "Connecting" or "Verifying") d.Status = "Pending"; Items.Add(d); } }
        catch (Exception e) when (e is JsonException or IOException) { }
        timer = new(_ => Tick(), null, 500, 500);
    }
    public List<Download> All { get { lock (Items) return Items.ToList(); } }
    public Download Add(Hit h)
    {
        lock (Items)
        {
            var d = Items.FirstOrDefault(x => x.Info.Sha1 == h.Sha1 && x.Info.Size == h.Size);
            if (d != null) { Merge(d, h.Sources); if (d.Status is "Failed" or "Paused" or "Queued") { d.Status = "Pending"; d.Retries = 0; } return d; }
            d = new Download { Info = h, Sources = h.Sources.ToList(), Chunk = h.Size > 256L << 20 ? 4 << 20 : h.Size > 32L << 20 ? 1 << 20 : 256 << 10 }; d.Init(); Items.Add(d); return d;
        }
    }
    static void Merge(Download d, IEnumerable<Source> l) { lock (d.Sources) foreach (var s in l) { var o = d.Sources.FirstOrDefault(x => x.PeerId == s.PeerId && (x.PeerId.Length > 0 || x.Url == s.Url)); if (o == null) d.Sources.Add(s); else { o.Url = s.Url; o.Fails = 0; } } }
    public void Pause(Download d) { if (d.Status is "Completed" or "Verifying" or "Failed") return; d.Status = "Paused"; d.Cts?.Cancel(); }
    public void Resume(Download d) { if (d.Status is not ("Paused" or "Failed" or "Queued")) return; foreach (var s in d.Sources) s.Fails = 0; d.Retries = 0; d.Error = ""; d.Status = "Pending"; }
    public void Accelerate(Download d) { d.Boost = 10; Task.Run(async () => Merge(d, await mesh.Locate(d.Info.Sha1, default))); }
    public void Cancel(Download d) { lock (Items) Items.Remove(d); bool fin = d.Status == "Completed"; d.Status = "Cancelled"; d.Cts?.Cancel(); if (!fin) Task.Run(async () => { for (int i = 0; i < 20; i++) { try { File.Delete(d.Part(dir)); return; } catch (IOException) { await Task.Delay(300); } } }); Save(); }
    public void Clean() { lock (Items) Items.RemoveAll(d => d.Status == "Completed"); Save(); }
    public string PartPath(Download d) => d.Status == "Completed" ? d.Final : d.Part(dir);
    /// <summary>Number of bytes available without a hole from the start, for previewing.</summary>
    public static long Lead(Download d) { long n = 0; for (int i = 0; i < d.Have.Length && d.Have[i]; i++) n += d.Len(i); return n; }

    void Tick()
    {
        if (saving) return; saving = true;
        try
        {
            long now = Environment.TickCount64; double dt = Math.Max(0.1, (now - lastTick) / 1000.0); lastTick = now; long t = Interlocked.Exchange(ref total, 0); Rate = Rate * 0.6 + t / dt * 0.4; if (Rate < 50) Rate = 0;
            var l = All; int run = l.Count(d => d.Active);
            foreach (var d in l) { long g = Interlocked.Exchange(ref d.Mark, 0); d.Speed = d.Active ? d.Speed * 0.6 + g / dt * 0.4 : 0; }
            if (now - lastLocate > 20000) { lastLocate = now; foreach (var d in l.Where(d => d.Status == "Queued" && d.Sources.Any(s => s.Web))) { foreach (var s in d.Sources) s.Fails = 0; d.Status = "Pending"; }
                foreach (var d in l.Where(d => d.Status is "Queued" or "Running").Take(30)) Task.Run(async () => { var s = await mesh.Locate(d.Info.Sha1, default); if (s.Count > 0) { Merge(d, s); if (d.Status == "Queued") { d.Retries = 0; d.Status = "Pending"; } } }); }
            foreach (var d in l) if (run < set.MaxDown && d.Status == "Pending" && !d.Active) { run++; d.Cts = new(); d.Status = "Connecting"; Task.Run(() => Run(d)); }
            if (now / 5000 != (now - 500) / 5000) Save();
        }
        finally { saving = false; }
    }
    public void Save() { lock (Items) { foreach (var d in Items) d.Pack(); try { Settings.WriteSafe(Path.Combine(Settings.Dir, "downloads.json"), JsonSerializer.Serialize(Items)); } catch (IOException) { } } }

    async Task Run(Download d)
    {
        var ct = d.Cts.Token;
        try
        {
            Directory.CreateDirectory(set.Downloads); var root = Path.GetPathRoot(Path.GetFullPath(dir)); if (new DriveInfo(root).AvailableFreeSpace < d.Info.Size - d.Got + (50 << 20)) throw new IOException("Not enough disk space");
            using (var fs = new FileStream(d.Part(dir), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.Asynchronous))
            {
                if (fs.Length != d.Info.Size) { fs.SetLength(d.Info.Size); d.Have = new bool[d.Chunks]; d.Got = 0; }
                var workers = new List<Task>(); if (d.Sources.Count == 0) Merge(d, await mesh.Locate(d.Info.Sha1, ct));
                while (d.Have.Contains(false))
                {
                    ct.ThrowIfCancellationRequested(); workers.RemoveAll(w => w.IsCompleted); bool work, src;
                    lock (d.Busy) work = Enumerable.Range(0, d.Have.Length).Any(i => !d.Have[i] && !d.Busy.Contains(i));
                    src = PickSource(d, false) != null; if (!src && workers.Count == 0) { if (d.Sources.Any(s => s.Fails < 6)) { await Task.Delay(500, ct); continue; } break; }
                    if (work && src && workers.Count < d.Boost) { workers.Add(Task.Run(() => Worker(d, fs, ct))); await Task.Delay(40, ct); } else await Task.WhenAny(workers.Append(Task.Delay(400, ct)));
                }
                await Task.WhenAll(workers);
            }
            if (d.Have.Contains(false)) { d.Status = "Queued"; return; }
            d.Status = "Verifying"; string sum; using (var r = File.OpenRead(d.Part(dir))) sum = Convert.ToHexString(await SHA1.HashDataAsync(r, ct)).ToLowerInvariant();
            if (sum != d.Info.Sha1)
            {   // someone sent bad data: start over, the second time from one source only
                d.Have = new bool[d.Chunks]; d.Got = 0; if (++d.Retries > 2) { d.Status = "Failed"; d.Error = "Checksum mismatch"; return; }
                lock (d.Sources) if (d.Sources.Count > 1) { var keep = d.Sources.FirstOrDefault(s => s.Web) ?? d.Sources[d.Retries % d.Sources.Count]; d.Sources.RemoveAll(s => s != keep); }
                d.Status = "Pending"; return;
            }
            var name = Fmt.SafeName(d.Info.Name); var to = Path.Combine(set.Downloads, name); for (int n = 1; File.Exists(to); n++) to = Path.Combine(set.Downloads, $"{Path.GetFileNameWithoutExtension(name)} ({n}){Path.GetExtension(name)}");
            File.Move(d.Part(dir), to); d.Final = to;
            try { File.WriteAllText(to + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n"); } catch (Exception e) when (e is IOException or NotSupportedException or UnauthorizedAccessException) { }
            if (set.Scan && !await Scan(to)) { d.Status = "Failed"; d.Error = "Blocked by the virus scan"; return; }
            d.Status = "Completed"; d.Got = d.Info.Size; Save(); _ = lib.Refresh(); Finished?.Invoke(d);
        }
        catch (OperationCanceledException) { if (d.Status is "Running" or "Connecting" or "Verifying") d.Status = "Paused"; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { d.Status = "Failed"; d.Error = e.Message; }
        finally { lock (d.Busy) d.Busy.Clear(); d.Cts = null; }
    }
    static Source PickSource(Download d, bool take)
    {
        long now = Environment.TickCount64;
        lock (d.Sources) { var s = d.Sources.Where(s => s.Fails < 6 && s.RetryAt <= now && s.Active < (s.Web ? 4 : 3) + (d.Boost > 4 ? 3 : 0)).OrderBy(s => s.Active + s.Fails * 2 + (s.Web ? 1 : 0)).FirstOrDefault(); if (take && s != null) s.Active++; return s; }
    }
    async Task Worker(Download d, FileStream fs, CancellationToken ct)
    {
        var s = PickSource(d, true); if (s == null) return; int c = -1;
        try
        {
            while (true)
            {
                c = -1; lock (d.Busy) { for (int i = 0; i < d.Have.Length; i++) if (!d.Have[i] && d.Busy.Add(i)) { c = i; break; } } if (c < 0) return;
                long from = (long)c * d.Chunk; int len = d.Len(c), got = 0;
                try
                {
                    using var t = CancellationTokenSource.CreateLinkedTokenSource(ct); t.CancelAfter(30000);
                    using var r = await (s.Web ? Web(s, from, from + len - 1, t.Token) : mesh.Open(s, from, from + len - 1, t.Token));
                    if (r.StatusCode != HttpStatusCode.PartialContent || r.Content.Headers.ContentRange?.From != from || r.Content.Headers.ContentRange?.Length is { } total && total != d.Info.Size) throw new HttpRequestException("range " + (int)r.StatusCode, null, r.StatusCode);
                    using var st = await r.Content.ReadAsStreamAsync(t.Token); var buf = new byte[65536];
                    while (got < len)
                    {
                        t.CancelAfter(30000); int n = await st.ReadAsync(buf.AsMemory(0, Math.Min(buf.Length, len - got)), t.Token); if (n == 0) throw new IOException("short");
                        await RandomAccess.WriteAsync(fs.SafeFileHandle, buf.AsMemory(0, n), from + got, ct); got += n; Interlocked.Add(ref d.Got, n); Interlocked.Add(ref d.Mark, n); Interlocked.Add(ref total2, n); Interlocked.Add(ref this.total, n);
                    }
                    d.Have[c] = true; s.Fails = 0; if (d.Status == "Connecting") d.Status = "Running";
                }
                catch (Exception e) when (e is HttpRequestException or IOException or OperationCanceledException)
                {
                    Interlocked.Add(ref d.Got, -got); ct.ThrowIfCancellationRequested(); bool busy = (e as HttpRequestException)?.StatusCode is HttpStatusCode.ServiceUnavailable or HttpStatusCode.TooManyRequests;
                    s.RetryAt = Environment.TickCount64 + (busy ? 3000 : 1000L << Math.Min(4, s.Fails)); if (!busy) s.Fails++; return;
                }
                finally { lock (d.Busy) d.Busy.Remove(c); }
            }
        }
        catch (OperationCanceledException) { }
        finally { lock (d.Sources) s.Active--; }
    }
    long total2; public long TotalDown => total2;
    async Task<HttpResponseMessage> Web(Source s, long a, long b, CancellationToken ct) { using var q = new HttpRequestMessage(HttpMethod.Get, s.Url); q.Headers.Range = new(a, b); return await arc.Web.SendAsync(q, HttpCompletionOption.ResponseHeadersRead, ct); }

    /// <summary>Lets Microsoft Defender look at the file; true when it is clean or no scanner is available.</summary>
    static async Task<bool> Scan(string path)
    {
        var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender", "MpCmdRun.exe"); if (!File.Exists(exe)) return true;
        try
        {
            var i = new ProcessStartInfo(exe) { CreateNoWindow = true, UseShellExecute = false }; foreach (var a in new[] { "-Scan", "-ScanType", "3", "-File", path, "-DisableRemediation" }) i.ArgumentList.Add(a);
            using var p = Process.Start(i); using var t = new CancellationTokenSource(60000); try { await p.WaitForExitAsync(t.Token); } catch (OperationCanceledException) { p.Kill(); return true; }
            if (p.ExitCode != 2) return true; // 2 = threat found, but also "could not scan": trust it only when the file was really refused
            try { using var f = File.OpenRead(path); } catch (IOException) { return false; } return !File.Exists(path) ? false : !await Threat(exe, path);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { return true; }
    }
    static async Task<bool> Threat(string exe, string path)
    {
        var i = new ProcessStartInfo(exe) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true }; foreach (var a in new[] { "-Scan", "-ScanType", "3", "-File", path, "-DisableRemediation" }) i.ArgumentList.Add(a);
        using var p = Process.Start(i); var o = await p.StandardOutput.ReadToEndAsync(); await p.WaitForExitAsync(); return o.Contains("Threat ", StringComparison.OrdinalIgnoreCase) && !o.Contains("found no threats", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>One search: asks every peer and the archive at once and merges equal files into a single row.</summary>
public sealed class SearchJob
{
    public readonly Dictionary<string, Hit> Hits = new(); public CancellationTokenSource Cts = new(); public bool Running = true; public int Version, Hidden; public string ArchiveError; readonly Settings set; public string Text, Type;
    public SearchJob(Settings s, Mesh mesh, Archive arc, string text, string type)
    {
        set = s; Text = text; Type = type; var ct = Cts.Token; var jobs = new List<Task>();
        if (s.Peers && mesh.Online) foreach (var p in mesh.Peers.Values) jobs.Add(Task.Run(async () => { foreach (var h in await mesh.Ask(p, $"search?q={Uri.EscapeDataString(text)}&type={type}", ct)) Add(h); }));
        if (s.Archive) jobs.Add(Task.Run(async () => { try { await arc.Search(text, type, Add, ct); } catch (OperationCanceledException) { if (!ct.IsCancellationRequested) ArchiveError = "timeout"; } catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException) { ArchiveError = e.Message; } }));
        Task.WhenAll(jobs).ContinueWith(_ => { Running = false; Version++; });
    }
    /// <summary>All files of one user, shown in the search window as iMesh did.</summary>
    public SearchJob(Settings s, Mesh mesh, Peer p) { set = s; Text = p.Nick; Type = "All"; Task.Run(async () => { foreach (var h in await mesh.Ask(p, "files", Cts.Token)) Add(h); Running = false; Version++; }); }
    void Add(Hit h)
    {
        if (Cts.IsCancellationRequested) return;
        if (!Allowed(set, h.Name + " " + h.Title, h.Name)) { Interlocked.Increment(ref Hidden); return; }
        lock (Hits)
        {
            if (Hits.TryGetValue(h.Sha1, out var o)) { if (o.Size == h.Size) foreach (var s in h.Sources) if (!o.Sources.Any(x => x.Url == s.Url)) o.Sources.Add(s); }
            else if (Hits.Count < set.MaxResults) Hits[h.Sha1] = h; Version++;
        }
    }
    public static bool Allowed(Settings s, string text, string name)
    {
        if (!s.Restrict) return true; return !(s.BlockVideo && Kind.Of(name) == "Video" || s.BlockWords && s.Words.Any(w => w.Length > 0 && text.Contains(w, StringComparison.OrdinalIgnoreCase)));
    }
    public void Stop() { Cts.Cancel(); Running = false; Version++; }
    public List<Hit> List { get { lock (Hits) return Hits.Values.ToList(); } }
}
