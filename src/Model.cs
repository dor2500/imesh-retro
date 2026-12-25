using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IMesh;

public class Playlist { public string Name { get; set; } public List<string> Files { get; set; } = new(); }

public class Settings
{
    public string Id { get; set; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
    public string Nick { get; set; } = ""; public string Language { get; set; } = "en";
    public string Downloads { get; set; } = ""; public List<string> Shared { get; set; } = new();
    public int Port { get; set; } = 41863; public int MaxDown { get; set; } = 3; public int MaxUp { get; set; } = 20; public int UpKB { get; set; }
    public bool AlertMessage { get; set; } = true; public bool AlertTray { get; set; } = true; public bool AlertSound { get; set; } = true;
    public bool Startup { get; set; } public bool Splash { get; set; } = true; public bool DesktopIcon { get; set; } public bool NoStatus { get; set; }
    public bool Scan { get; set; } = true;
    public bool Archive { get; set; } = true; public bool Catalog { get; set; } = true; public bool Peers { get; set; } = true; public int MaxResults { get; set; } = 300;
    public bool Upnp { get; set; } public List<string> Friends { get; set; } = new();
    public bool Proxy { get; set; } public string ProxyHost { get; set; } = ""; public int ProxyPort { get; set; } = 1080;
    public string Skin { get; set; } = "Blue"; public string Side { get; set; } = "playing"; public bool PlayWhenDone { get; set; } public bool FriendsOnly { get; set; } public bool KeepHistory { get; set; } = true; public List<string> Blocked { get; set; } = new();
    public bool Restrict { get; set; } public bool BlockVideo { get; set; } public bool BlockImage { get; set; } public bool BlockWords { get; set; } = true;
    public List<string> Words { get; set; } = new() { "pornography", "sex", "xxx", "porn" }; public string PassHash { get; set; } = "";
    public List<string> Favs { get; set; } = new(); public List<SavedTrack> Saved { get; set; } = new(); public List<Playlist> Playlists { get; set; } = new(); public List<string> History { get; set; } = new();
    public double Volume { get; set; } = 0.8; public bool Shuffle { get; set; } public bool Repeat { get; set; }
    public double[] Window { get; set; } public bool TrayTold { get; set; }

    [JsonIgnore] public static string Dir;
    static string FileName => Path.Combine(Dir, "settings.json");
    public static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public static Settings Load()
    {
        Directory.CreateDirectory(Dir); Settings s = null;
        try { if (File.Exists(FileName)) s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FileName)); }
        catch { try { File.Copy(FileName, FileName + ".bad", true); } catch { } }
        s ??= new Settings();
        if (s.Downloads.Length == 0) s.Downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "iMesh");
        return s;
    }
    public void Save() { try { WriteSafe(FileName, JsonSerializer.Serialize(this, Json)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    public static void WriteSafe(string path, string text) { lock (Json) { var t = path + ".tmp"; File.WriteAllText(t, text); File.Move(t, path, true); } }

    public static string Hash(string pw) { var salt = RandomNumberGenerator.GetBytes(16); return Convert.ToHexString(salt) + ":" + Convert.ToHexString(Rfc2898DeriveBytes.Pbkdf2(pw, salt, 200000, HashAlgorithmName.SHA256, 32)); }
    public bool CheckPass(string pw)
    {
        var p = PassHash.Split(':'); if (p.Length != 2) return true;
        return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(p[1]), Rfc2898DeriveBytes.Pbkdf2(pw, Convert.FromHexString(p[0]), 200000, HashAlgorithmName.SHA256, 32));
    }
}

/// <summary>iMesh 12 dealt in music and videos only; nothing else is ever listed, shared or downloaded.</summary>
public static class Kind
{
    static readonly HashSet<string> music = new(StringComparer.OrdinalIgnoreCase) { ".mp3", ".wma", ".wav", ".ogg", ".flac", ".m4a", ".aac", ".opus", ".aif", ".aiff" };
    static readonly HashSet<string> video = new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".avi", ".mkv", ".mpg", ".mpeg", ".wmv", ".mov", ".webm", ".m4v", ".ogv", ".flv", ".3gp" };
    public static string Of(string name) { var e = Path.GetExtension(name) ?? ""; return music.Contains(e) ? "Music" : video.Contains(e) ? "Video" : ""; }
    public static bool Media(string name) => Of(name).Length > 0;
}

public static class Fmt
{
    public static string Size(long b) => b < 1048576 ? $"{Math.Max(b > 0 ? 1 : 0, b / 1024)} KB" : b < 1073741824 ? $"{b / 1048576.0:0.00} MB" : $"{b / 1073741824.0:0.00} GB";
    public static string Time(double s) => $"{(int)s / 3600:00}:{(int)s / 60 % 60:00}:{(int)s % 60:00}";
    public static string Len(double s) => s <= 0 ? "" : s >= 3600 ? $"{(int)s / 3600}:{(int)s / 60 % 60:00}:{(int)s % 60:00}" : $"{(int)s / 60}:{(int)s % 60:00}";
    /// <summary>A name from the network may never escape the download folder.</summary>
    public static string SafeName(string n)
    {
        n = Path.GetFileName((n ?? "").Replace('\\', '/').Split('/')[^1]); var bad = Path.GetInvalidFileNameChars();
        n = new string(n.Where(c => !bad.Contains(c) && !char.IsControl(c) && c is not ('‮' or '‭' or '⁦' or '⁧' or '⁨' or '‪' or '‫')).ToArray()).Trim(' ', '.');
        if (n.Length > 150) { var e = Path.GetExtension(n); if (e.Length > 12) e = ""; n = n[..(150 - e.Length)].TrimEnd(' ', '.') + e; }
        var stem = n.Split('.')[0].TrimEnd().ToUpperInvariant();
        if (stem is "CON" or "PRN" or "AUX" or "NUL" || stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT"))) n = "_" + n;
        return n.Length == 0 ? "file" : n;
    }
}

/// <summary>What travels over the wire for one shared file.</summary>
public class Wire
{
    [JsonPropertyName("n")] public string Name { get; set; } = ""; [JsonPropertyName("s")] public long Size { get; set; } [JsonPropertyName("h")] public string Sha1 { get; set; } = "";
    [JsonPropertyName("t")] public string Title { get; set; } = ""; [JsonPropertyName("a")] public string Author { get; set; } = ""; [JsonPropertyName("b")] public string Album { get; set; } = "";
    [JsonPropertyName("g")] public string Category { get; set; } = ""; [JsonPropertyName("d")] public string Desc { get; set; } = "";
    [JsonPropertyName("l")] public double Length { get; set; } [JsonPropertyName("r")] public int Bitrate { get; set; } [JsonPropertyName("y")] public int Year { get; set; }
    public static string Cut(string s, int n = 200) { s = new string((s ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim(); return s.Length > n ? s[..n] : s; }
    public bool Valid() => Size > 0 && Size < 1L << 42 && Sha1 is { Length: 40 } && Sha1.All(char.IsAsciiHexDigit) && Kind.Media(Name);
    public void Clean() { Sha1 = (Sha1 ?? "").ToLowerInvariant(); Name = Fmt.SafeName(Name); Title = Cut(Title); Author = Cut(Author); Album = Cut(Album); Category = Cut(Category, 60); Desc = Cut(Desc, 400); if (!double.IsFinite(Length) || Length < 0 || Length > 1e7) Length = 0; }
}

public class Source
{
    public string Url { get; set; } public string PeerId { get; set; } = ""; public string Nick { get; set; } = "";
    [JsonIgnore] public int Active, Fails; [JsonIgnore] public long RetryAt;
    [JsonIgnore] public bool Web => PeerId.Length == 0;
}
public class Hit : Wire
{
    [JsonIgnore] public List<Source> Sources = new();
    [JsonIgnore] public string Item = ""; [JsonIgnore] public int Track; [JsonIgnore] public int Stars => Math.Min(5, Sources.Any(s => s.Web) ? 4 + (Sources.Count > 1 ? 1 : 0) : 2 + Sources.Count);
}

public class LibFile
{
    public string Path { get; set; } public long Size { get; set; } public long Mtime { get; set; } public string Sha1 { get; set; } = "";
    public string Title { get; set; } = ""; public string Author { get; set; } = ""; public string Album { get; set; } = ""; public string Category { get; set; } = "";
    public string Desc { get; set; } = ""; public string Keywords { get; set; } = ""; public string Language { get; set; } = ""; public int Rating { get; set; } public DateTime Added { get; set; } = DateTime.UtcNow;
    public double Length { get; set; } public int Bitrate { get; set; } public int Year { get; set; }
    [JsonIgnore] public string Name => System.IO.Path.GetFileName(Path); [JsonIgnore] public string Type => Kind.Of(Path);
    public Wire ToWire() => new() { Name = Name, Size = Size, Sha1 = Sha1, Title = Title, Author = Author, Album = Album, Category = Category, Desc = Desc, Length = Length, Bitrate = Bitrate, Year = Year };
    public bool Match(string[] words) { var t = $"{Name} {Title} {Author} {Album} {Category} {Keywords}"; return words.All(w => t.Contains(w, StringComparison.OrdinalIgnoreCase)); }
}

/// <summary>Scans the shared folders, reads tags and hashes files in the background.</summary>
public class Library
{
    readonly Settings set; readonly Dictionary<string, LibFile> files = new(StringComparer.OrdinalIgnoreCase); readonly SemaphoreSlim gate = new(1, 1);
    public event Action Changed; public bool Busy { get; private set; }
    string Cache => Path.Combine(Settings.Dir, "library.json");
    public Library(Settings s)
    {
        set = s;
        try { if (File.Exists(Cache)) foreach (var f in JsonSerializer.Deserialize<List<LibFile>>(File.ReadAllText(Cache))) files[f.Path] = f; } catch { }
    }
    public List<LibFile> All { get { lock (files) return files.Values.ToList(); } }
    public LibFile ByHash(string h) { lock (files) return files.Values.FirstOrDefault(f => f.Sha1.Length > 0 && f.Sha1.Equals(h, StringComparison.OrdinalIgnoreCase)); }
    public LibFile ByPath(string p) { lock (files) return files.GetValueOrDefault(p); }
    void Save() { List<LibFile> l; lock (files) l = files.Values.ToList(); try { Settings.WriteSafe(Cache, JsonSerializer.Serialize(l)); } catch (IOException) { } }

    public async Task Refresh(CancellationToken ct = default)
    {
        await gate.WaitAsync(ct);
        try
        {
            Busy = true;
            await Task.Run(() =>
            {
                var opt = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint | FileAttributes.Offline };
                var seen = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
                foreach (var d in set.Shared.Append(set.Downloads).ToList()) try { if (Directory.Exists(d)) foreach (var f in new DirectoryInfo(d).EnumerateFiles("*", opt)) if (Kind.Media(f.Name) && f.Length > 0 && seen.Count < 100000) seen[f.FullName] = f; } catch (IOException) { }
                var fresh = new List<LibFile>(); bool dirty = false;
                lock (files)
                {
                    foreach (var k in files.Keys.Where(k => !seen.ContainsKey(k)).ToList()) { files.Remove(k); dirty = true; }
                    foreach (var (p, i) in seen)
                    {
                        long m = i.LastWriteTimeUtc.Ticks; files.TryGetValue(p, out var f);
                        if (f != null && f.Size == i.Length && f.Mtime == m) { if (f.Sha1.Length == 0) fresh.Add(f); continue; }
                        f ??= new LibFile { Path = p }; f.Size = i.Length; f.Mtime = m; f.Sha1 = ""; files[p] = f; fresh.Add(f); dirty = true;
                    }
                }
                foreach (var f in fresh) ReadTags(f);
                if (dirty) Changed?.Invoke();
                long last = Environment.TickCount64;
                foreach (var f in fresh)
                {
                    ct.ThrowIfCancellationRequested();
                    try { using var s = new FileStream(f.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20, FileOptions.SequentialScan); f.Sha1 = Convert.ToHexString(SHA1.HashData(s)).ToLowerInvariant(); }
                    catch (IOException) { } catch (UnauthorizedAccessException) { }
                    if (Environment.TickCount64 - last > 3000) { last = Environment.TickCount64; Changed?.Invoke(); }
                }
                if (dirty || fresh.Count > 0) { Save(); Changed?.Invoke(); }
            }, ct);
        }
        finally { Busy = false; gate.Release(); }
    }
    static void ReadTags(LibFile f)
    {
        try
        {
            using var t = TagLib.File.Create(f.Path);
            f.Title = Wire.Cut(t.Tag.Title); f.Author = Wire.Cut(t.Tag.FirstPerformer ?? t.Tag.FirstAlbumArtist); f.Album = Wire.Cut(t.Tag.Album); f.Category = Wire.Cut(t.Tag.FirstGenre, 60); f.Desc = Wire.Cut(t.Tag.Comment, 400);
            f.Year = (int)t.Tag.Year; f.Length = t.Properties?.Duration.TotalSeconds ?? 0; f.Bitrate = t.Properties?.AudioBitrate ?? 0;
        }
        catch { /* a broken tag must not keep the file out of the library */ }
    }
    /// <summary>Writes the edited details into the file itself when the format allows it. Returns an error text or null.</summary>
    public string Write(LibFile f)
    {
        string err = null, old = f.Sha1;
        try
        {
                using (var t = TagLib.File.Create(f.Path))
                {
                    t.Tag.Title = f.Title; t.Tag.Performers = f.Author.Length > 0 ? new[] { f.Author } : Array.Empty<string>(); t.Tag.Album = f.Album; t.Tag.Genres = f.Category.Length > 0 ? new[] { f.Category } : Array.Empty<string>();
                    t.Tag.Comment = f.Desc; t.Tag.Year = (uint)Math.Clamp(f.Year, 0, 9999); t.Save();
                }
                var i = new FileInfo(f.Path); f.Size = i.Length; f.Mtime = i.LastWriteTimeUtc.Ticks;
                using var s = File.OpenRead(f.Path); f.Sha1 = Convert.ToHexString(SHA1.HashData(s)).ToLowerInvariant();
        }
        catch (Exception e) { err = e.Message; }
        if (old.Length > 0 && f.Sha1 != old && set.Favs.Remove(old)) { set.Favs.Add(f.Sha1); set.Save(); }
        Save(); Changed?.Invoke(); return err;
    }
    public void Forget(string path) { lock (files) files.Remove(path); Save(); Changed?.Invoke(); }
}
