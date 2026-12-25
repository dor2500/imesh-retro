using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace IMesh;

/// <summary>A commercial song kept in the library as a stream, the way iMesh 12 listed them with the little screen icon.</summary>
public class SavedTrack { public long Id { get; set; } public string Title { get; set; } = ""; public string Artist { get; set; } = ""; public long ArtistId { get; set; } public string Album { get; set; } = ""; public long AlbumId { get; set; } public string Cover { get; set; } = ""; public double Length { get; set; } public DateTime Added { get; set; } = DateTime.UtcNow; }
public record ArtistCard(long Id, string Name, string Picture);
public record Mix(long Id, string Title, string Cover);
public record Chart(List<Track> Tracks, List<Album> Albums, List<ArtistCard> Artists, List<Mix> Mixes);

/// <summary>Artists, albums, charts and radios come from the public Deezer API; songs play in the official YouTube player.</summary>
public sealed class Catalog
{
    readonly Archive net; readonly System.Collections.Concurrent.ConcurrentDictionary<string, (long at, JsonDocument d)> cache = new(); readonly System.Collections.Concurrent.ConcurrentDictionary<string, List<string>> videos = new(); public Catalog(Archive a) => net = a;
    async Task<JsonElement> Get(string path, CancellationToken ct = default)
    {
        if (cache.TryGetValue(path, out var c) && Environment.TickCount64 - c.at < 600000) return c.d.RootElement; using var t = CancellationTokenSource.CreateLinkedTokenSource(ct); t.CancelAfter(15000);
        for (int i = 0; ; i++)
        {
            var d = JsonDocument.Parse(await net.Web.GetByteArrayAsync("https://api.deezer.com/" + path, t.Token)); if (d.RootElement.TryGetProperty("error", out var e)) { bool busy = e.TryGetProperty("code", out var k) && k.ValueKind == JsonValueKind.Number && k.GetInt32() == 4; if (busy && i < 3) { await Task.Delay(1200, t.Token); continue; } throw new HttpRequestException(S(e, "message")); }
            if (cache.Count > 300) cache.Clear(); cache[path] = (Environment.TickCount64, d); return d.RootElement;
        }
    }
    static string S(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? v.ToString() : ""; static long N(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0; static JsonElement O(JsonElement e, string k) => e.TryGetProperty(k, out var v) ? v : default;
    static IEnumerable<JsonElement> L(JsonElement e) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty("data", out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray() : Enumerable.Empty<JsonElement>();
    static Track T(JsonElement e, Album al = null) { var a = O(e, "artist"); var b = O(e, "album"); return new() { StreamId = N(e, "id"), Sha1 = "dz:" + N(e, "id"), Title = Wire.Cut(S(e, "title")), Artist = Wire.Cut(S(a, "name")), ArtistId = N(a, "id"), Album = Wire.Cut(al?.Title ?? S(b, "title")), AlbumId = al != null ? al.DeezerId : N(b, "id"), Cover = al?.Pic ?? S(b, "cover_medium"), Length = N(e, "duration"), Preview = S(e, "preview"), Rank = N(e, "rank"), No = (int)N(e, "track_position") }; }
    static Album A(JsonElement e, string artist = null) => new("dz:" + N(e, "id"), Wire.Cut(S(e, "title")), artist ?? Wire.Cut(S(O(e, "artist"), "name")), S(e, "release_date").Split('-')[0], 0) { Pic = S(e, "cover_big") };
    static ArtistCard C(JsonElement e) => new(N(e, "id"), Wire.Cut(S(e, "name")), S(e, "picture_big"));
    static string Q(string s) => Uri.EscapeDataString(s);

    public async Task<List<Track>> Search(string q, int n, CancellationToken ct = default) => L(await Get($"search?q={Q(q)}&limit={n}", ct)).Select(e => T(e)).Where(t => t.StreamId > 0).ToList();
    public async Task<ArtistCard> Artist(string q, CancellationToken ct = default) { var l = L(await Get($"search/artist?q={Q(q)}&limit=5", ct)).Select(C).ToList(); return l.FirstOrDefault(a => a.Name.Equals(q, StringComparison.OrdinalIgnoreCase)) ?? l.FirstOrDefault(); }
    public async Task<List<ArtistCard>> Related(long id, CancellationToken ct = default) => L(await Get($"artist/{id}/related?limit=12", ct)).Select(C).ToList();
    public async Task<List<Track>> Radio(long artist, CancellationToken ct = default) { cache.TryRemove($"artist/{artist}/radio?limit=25", out _); return L(await Get($"artist/{artist}/radio?limit=25", ct)).Select(e => T(e)).ToList(); }
    public async Task<List<Track>> Top(long artist, CancellationToken ct = default) => L(await Get($"artist/{artist}/top?limit=25", ct)).Select(e => T(e)).ToList();
    public async Task<List<Album>> ArtistAlbums(ArtistCard a, CancellationToken ct = default) => L(await Get($"artist/{a.Id}/albums?limit=60", ct)).OrderBy(e => S(e, "record_type") == "album" ? 0 : 1).ThenByDescending(e => N(e, "fans")).Select(e => A(e, a.Name)).ToList();
    public async Task<Chart> Charts(long genre, CancellationToken ct = default) { var d = await Get($"chart/{genre}?limit=30", ct); return new(L(O(d, "tracks")).Select(e => T(e)).ToList(), L(O(d, "albums")).Select(e => A(e)).ToList(), L(O(d, "artists")).Select(C).ToList(), L(O(d, "playlists")).Select(e => new Mix(N(e, "id"), Wire.Cut(S(e, "title")), S(e, "picture_big"))).ToList()); }
    public async Task<(List<Track> tracks, string genre, string label, string date)> AlbumTracks(Album a, CancellationToken ct = default)
    {
        var d = await Get("album/" + a.DeezerId, ct); if (a.Pic is null or "") a = a with { Pic = S(d, "cover_big") }; int n = 1; var l = L(O(d, "tracks")).Select(e => T(e, a)).ToList(); foreach (var t in l) { if (t.No == 0) t.No = n; n++; int.TryParse(S(d, "release_date").Split('-')[0], out int y); t.Year = y; }
        var g = L(O(d, "genres")).Select(e => S(e, "name")).FirstOrDefault() ?? ""; foreach (var t in l) t.Genre = g; return (l, g, S(d, "label"), S(d, "release_date"));
    }
    public async Task<List<Track>> MixTracks(long id, CancellationToken ct = default) => L(await Get($"playlist/{id}/tracks?limit=100", ct)).Select(e => T(e)).Where(t => t.StreamId > 0).ToList();
    /// <summary>The newest albums of the artists who lead the chart.</summary>
    public async Task<List<Album>> Fresh(long genre, CancellationToken ct = default)
    {
        var l = new List<(string date, Album a)>(); var c = await Charts(genre, ct); await Parallel.ForEachAsync(c.Artists.Take(18), new ParallelOptions { MaxDegreeOfParallelism = 5, CancellationToken = ct }, async (a, t) => { try { var d = await Get($"artist/{a.Id}/albums?limit=60", t); var e = L(d).OrderByDescending(x => S(x, "release_date"), StringComparer.Ordinal).Take(2).Select(x => (S(x, "release_date"), A(x, a.Name))).ToList(); lock (l) l.AddRange(e); } catch (Exception x) when (x is HttpRequestException or JsonException) { } });
        return l.OrderByDescending(x => x.date, StringComparer.Ordinal).Select(x => x.a).DistinctBy(a => a.Id).ToList();
    }
    /// <summary>Preview links expire after a few minutes, so a fresh one is fetched when it is needed.</summary>
    public async Task<string> FreshPreview(long id) { try { cache.TryRemove("track/" + id, out _); return S(await Get("track/" + id), "preview"); } catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException) { return ""; } }

    /// <summary>Finds the song on YouTube. Candidates are ordered so that official uploads of about the right length come first.</summary>
    public async Task<List<string>> Videos(Track t, CancellationToken ct = default)
    {
        var key = t.Artist + " " + t.Title; if (videos.TryGetValue(key, out var known)) return known; using var c = CancellationTokenSource.CreateLinkedTokenSource(ct); c.CancelAfter(15000); using var q = new HttpRequestMessage(HttpMethod.Get, "https://www.youtube.com/results?hl=en&search_query=" + Q(key)); q.Headers.UserAgent.Clear(); q.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Safari/537.36");
        using var r = await net.Web.SendAsync(q, c.Token); r.EnsureSuccessStatusCode(); var h = await r.Content.ReadAsStringAsync(c.Token); var l = new List<(int rank, string id)>(); int pos = 0;
        foreach (Match m in Regex.Matches(h, "\"videoRenderer\":\\{\"videoId\":\"([\\w-]{11})\"")) { int end = Math.Min(h.Length, m.Index + 6000); var part = h[m.Index..end]; var len = Regex.Match(part, "\"lengthText\":.{0,160}?\"simpleText\":\"([\\d:]+)\""); double sec = 0; if (len.Success) foreach (var x in len.Groups[1].Value.Split(':')) sec = sec * 60 + int.Parse(x); int rank = pos++; if (t.Length > 0 && sec > 0) { double off = Math.Abs(sec - t.Length); rank += off > 90 ? 8 : off > 25 ? 2 : 0; } if (!len.Success) rank += 20; l.Add((rank, m.Groups[1].Value)); if (pos >= 12) break; }
        var res = l.OrderBy(x => x.rank).Select(x => x.id).Distinct().Take(5).ToList(); if (res.Count > 0) { if (videos.Count > 500) videos.Clear(); videos[key] = res; } return res;
    }
}

/// <summary>What the player needs from the embedded YouTube view.</summary>
public interface ITube { Task<bool> Load(string id); void Cmd(string js); void Close(); event Action<string, double, double> State; }
