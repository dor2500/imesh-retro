using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;

namespace IMesh;

public class Peer
{
    public string Id, Nick; public IPEndPoint At; public int Files; public long Seen; public bool Friend;
    public string Base => $"http://{At}/";
}
public class Upload { public string File, User, Key; public long Sent, Size, Last; public string Status = "Running"; public CancellationTokenSource Cts = new(); public int Live; }
public record ChatLine(string Nick, string Channel, string Text);

/// <summary>Serverless mesh: finds other copies on the LAN by multicast, friends by address, and serves shared files to them.</summary>
public sealed class Mesh
{
    readonly Settings set; readonly Library lib; readonly HttpClient http;
    public readonly ConcurrentDictionary<string, Peer> Peers = new(); public readonly List<Upload> Uploads = new();
    public event Action<ChatLine> Chat; public bool Online { get; private set; } public int Port { get; private set; } public string Error;
    CancellationTokenSource cts; TcpListener tcp; UdpClient udp; int live, conns; readonly ConcurrentDictionary<string, long> tried = new();
    static readonly IPAddress Group = IPAddress.Parse("239.255.77.77"); const int DiscoveryPort = 41864;
    long upTokens, lastFill; readonly object upLock = new(); public long TotalUp;

    public Mesh(Settings s, Library l)
    {
        set = s; lib = l;
        http = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(4), PooledConnectionIdleTimeout = TimeSpan.FromSeconds(20) }) { Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = 8 << 20 };
    }

    string Me => set.Nick.Length > 0 ? set.Nick : "Guest";
    public void Connect()
    {
        if (Online) return; cts = new(); Error = null;
        for (int p = set.Port; ; p++)
            try { tcp = new TcpListener(IPAddress.Any, p); tcp.Server.ExclusiveAddressUse = true; tcp.Start(); Port = p; break; }
            catch (SocketException e) { if (p >= set.Port + 10) { Error = e.Message; return; } }
        Online = true; var ct = cts.Token;
        Task.Run(() => Accept(ct)); Task.Run(() => Discover(ct)); Task.Run(() => Beat(ct));
        if (set.Upnp) Task.Run(() => Upnp.Map(Port));
    }
    public void Disconnect()
    {
        if (!Online) return; Online = false; Announce(true); cts.Cancel(); tcp.Stop(); udp?.Dispose(); udp = null; Peers.Clear(); tried.Clear();
        if (set.Upnp) Task.Run(() => Upnp.Unmap(Port));
    }

    // ---- discovery ----
    static IEnumerable<IPAddress> Local() => NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up)
        .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(a => a.Address).Where(a => a.AddressFamily == AddressFamily.InterNetwork);
    public static string LocalIp()
    {
        try { using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0); s.Connect("192.0.2.1", 9); return ((IPEndPoint)s.LocalEndPoint).Address.ToString(); } catch (SocketException) { return "127.0.0.1"; }
    }
    void Announce(bool bye = false)
    {
        var u = udp; if (u == null) return;
        var b = JsonSerializer.SerializeToUtf8Bytes(new { m = "imesh-retro", id = set.Id, port = Port, bye });
        foreach (var a in Local()) try { u.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, BitConverter.ToInt32(a.GetAddressBytes())); u.Send(b, b.Length, new IPEndPoint(Group, DiscoveryPort)); } catch (SocketException) { } catch (ObjectDisposedException) { return; }
    }
    async Task Discover(CancellationToken ct)
    {
        try
        {
            udp = new UdpClient(); udp.ExclusiveAddressUse = false; udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true); udp.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
            udp.MulticastLoopback = true; udp.Ttl = 1; Join(); Announce();
            while (!ct.IsCancellationRequested)
            {
                UdpReceiveResult r; try { r = await udp.ReceiveAsync(ct); } catch (SocketException) { continue; }
                if (r.Buffer.Length > 1024) continue;
                try
                {
                    using var d = JsonDocument.Parse(r.Buffer); var j = d.RootElement; if (j.GetProperty("m").GetString() != "imesh-retro") continue;
                    var id = j.GetProperty("id").GetString(); int port = j.GetProperty("port").GetInt32(); if (id == set.Id || port is < 1 or > 65535) continue;
                    if (j.TryGetProperty("bye", out var y) && y.GetBoolean()) { if (Peers.TryGetValue(id, out var gone) && gone.At.Address.Equals(r.RemoteEndPoint.Address)) Peers.TryRemove(id, out _); continue; }
                    if (Peers.TryGetValue(id, out var p) && p.At.Port == port) { p.Seen = Environment.TickCount64; continue; }
                    _ = Hello(new IPEndPoint(r.RemoteEndPoint.Address, port), false);
                }
                catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { }
            }
        }
        catch (OperationCanceledException) { } catch (ObjectDisposedException) { } catch (SocketException e) { Error = e.Message; }
    }
    void Join() { foreach (var a in Local()) try { udp?.JoinMulticastGroup(Group, a); } catch (SocketException) { } catch (ObjectDisposedException) { } }
    async Task Beat(CancellationToken ct)
    {
        for (int n = 0; !ct.IsCancellationRequested; n++)
        {
            if (n % 12 == 11) Join(); Announce();
            if (n % 4 == 0) foreach (var f in set.Friends.ToList()) if (Parse(f) is { } ep && !Peers.Values.Any(p => p.Friend && p.At.Equals(ep) && Environment.TickCount64 - p.Seen < 30000)) _ = Hello(ep, true);
            foreach (var p in Peers.Values) if (Environment.TickCount64 - p.Seen > 25000 && !await Hello(p.At, p.Friend)) if (Environment.TickCount64 - p.Seen > 45000) Peers.TryRemove(p.Id, out _);
            try { await Task.Delay(5000, ct); } catch (OperationCanceledException) { return; }
        }
    }
    /// <summary>Accepts "1.2.3.4", "1.2.3.4:41863" or an "imesh:..." invitation.</summary>
    public static IPEndPoint Parse(string s)
    {
        s = (s ?? "").Trim(); if (s.StartsWith("imesh:", StringComparison.OrdinalIgnoreCase)) s = s[6..].Trim('/'); if (s.Length == 0) return null;
        int c = s.LastIndexOf(':'), port = 41863; if (c > 0 && !int.TryParse(s[(c + 1)..], out port)) return null; var h = c > 0 ? s[..c] : s; if (port is < 1 or > 65535) return null;
        if (IPAddress.TryParse(h, out var ip)) return new(ip, port);
        try { ip = Dns.GetHostAddresses(h, AddressFamily.InterNetwork).FirstOrDefault(); return ip == null ? null : new(ip, port); } catch (Exception e) when (e is SocketException or ArgumentException) { return null; }
    }
    HttpRequestMessage Req(HttpMethod m, string url)
    {
        var r = new HttpRequestMessage(m, url); r.Headers.Add("X-iMesh", "1"); r.Headers.Add("X-Id", set.Id); r.Headers.Add("X-Port", Port.ToString()); r.Headers.Add("X-Nick", Convert.ToBase64String(Encoding.UTF8.GetBytes(Me))); return r;
    }
    async Task<string> Get(string url, int seconds, CancellationToken ct = default)
    {
        using var t = CancellationTokenSource.CreateLinkedTokenSource(ct); t.CancelAfter(seconds * 1000); using var q = Req(HttpMethod.Get, url);
        using var r = await http.SendAsync(q, HttpCompletionOption.ResponseContentRead, t.Token); r.EnsureSuccessStatusCode(); return await r.Content.ReadAsStringAsync(t.Token);
    }
    public async Task<bool> Hello(IPEndPoint ep, bool friend)
    {
        try
        {
            using var d = JsonDocument.Parse(await Get($"http://{ep}/hello", 6)); var j = d.RootElement; var id = j.GetProperty("id").GetString();
            if (string.IsNullOrEmpty(id) || id.Length > 40 || id == set.Id || !Online || Peers.Count >= 500 && !Peers.ContainsKey(id)) return false;
            Peers.AddOrUpdate(id, _ => new Peer { Id = id, Nick = Wire.Cut(j.GetProperty("nick").GetString(), 30), Files = j.GetProperty("files").GetInt32(), At = ep, Friend = friend, Seen = Environment.TickCount64 },
                (_, p) => { p.Nick = Wire.Cut(j.GetProperty("nick").GetString(), 30); p.Files = j.GetProperty("files").GetInt32(); p.At = ep; p.Friend |= friend; p.Seen = Environment.TickCount64; return p; });
            return true;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException or IOException) { return false; }
    }

    // ---- asking others ----
    public async Task<List<Hit>> Ask(Peer p, string path, CancellationToken ct)
    {
        var res = new List<Hit>();
        try
        {
            var l = JsonSerializer.Deserialize<List<Hit>>(await Get(p.Base + path, 10, ct));
            foreach (var h in l.Take(5000)) if (h != null && h.Valid()) { h.Clean(); h.Sources.Add(SourceOf(p, h.Sha1)); res.Add(h); }
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or IOException or InvalidOperationException) { }
        return res;
    }
    static Source SourceOf(Peer p, string sha) => new() { Url = p.Base + "file/" + sha, PeerId = p.Id, Nick = p.Nick };
    public async Task<List<Source>> Locate(string sha, CancellationToken ct)
    {
        var bag = new ConcurrentBag<Source>();
        await Task.WhenAll(Peers.Values.Select(async p => { try { if (await Get(p.Base + "has/" + sha, 5, ct) == "1") bag.Add(SourceOf(p, sha)); } catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException) { } }));
        return bag.ToList();
    }
    public async Task<HttpResponseMessage> Open(Source s, long from, long to, CancellationToken ct)
    {
        using var q = Req(HttpMethod.Get, s.Url); q.Headers.Range = new(from, to); return await http.SendAsync(q, HttpCompletionOption.ResponseHeadersRead, ct);
    }
    public void Say(string channel, string text)
    {
        var body = JsonSerializer.Serialize(new { ch = channel, text = Wire.Cut(text, 500) });
        foreach (var p in Peers.Values) Task.Run(async () => { try { using var t = new CancellationTokenSource(5000); using var q = Req(HttpMethod.Post, p.Base + "chat"); q.Content = new StringContent(body); (await http.SendAsync(q, t.Token)).Dispose(); } catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException) { } });
    }

    // ---- serving ----
    async Task Accept(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient c; try { c = await tcp.AcceptTcpClientAsync(ct); } catch (SocketException) { if (ct.IsCancellationRequested) return; continue; } catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException or InvalidOperationException) { return; }
            if (Volatile.Read(ref conns) >= 128) { c.Dispose(); continue; }
            Interlocked.Increment(ref conns);
            _ = Task.Run(async () => { try { using (c) await Serve(c, ct); } catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or ObjectDisposedException) { } finally { Interlocked.Decrement(ref conns); } });
        }
    }
    async Task Serve(TcpClient c, CancellationToken ct)
    {
        c.NoDelay = true; var s = c.GetStream(); var buf = new byte[8192]; int have = 0; var remote = (IPEndPoint)c.Client.RemoteEndPoint;
        while (true)
        {
            int end;
            using (var idle = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                idle.CancelAfter(20000);
                while ((end = buf.AsSpan(0, have).IndexOf("\r\n\r\n"u8)) < 0) { if (have == buf.Length) return; int n = await s.ReadAsync(buf.AsMemory(have), idle.Token); if (n == 0) return; have += n; }
            }
            var lines = Encoding.ASCII.GetString(buf, 0, end).Split("\r\n"); var hd = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var l in lines.Skip(1)) { int k = l.IndexOf(':'); if (k > 0) hd[l[..k]] = l[(k + 1)..].Trim(); }
            have -= end + 4; Buffer.BlockCopy(buf, end + 4, buf, 0, have);
            var rq = lines[0].Split(' '); if (rq.Length != 3) return;
            // the custom header keeps ordinary web pages from talking to us through the browser
            if (!hd.ContainsKey("X-iMesh")) { await Reply(s, 403, "no", ct); return; }
            var id = hd.GetValueOrDefault("X-Id", ""); string nick; try { nick = Wire.Cut(Encoding.UTF8.GetString(Convert.FromBase64String(hd.GetValueOrDefault("X-Nick", ""))), 30); } catch (FormatException) { nick = "?"; }
            if (id.Length is > 0 and <= 40 && id != set.Id && !Peers.ContainsKey(id) && int.TryParse(hd.GetValueOrDefault("X-Port"), out int pp) && pp is > 0 and < 65536)
            {
                var ep = new IPEndPoint(remote.Address, pp); long now = Environment.TickCount64; if (tried.Count > 2000) tried.Clear();
                if (!tried.TryGetValue(ep.ToString(), out var t) || now - t > 20000) { tried[ep.ToString()] = now; _ = Hello(ep, false); }
            }
            var u = rq[1]; int qm = u.IndexOf('?'); var path = qm < 0 ? u : u[..qm]; var q = qm < 0 ? "" : u[(qm + 1)..];
            string Q(string k) { foreach (var kv in q.Split('&')) if (kv.StartsWith(k + "=")) return Uri.UnescapeDataString(kv[(k.Length + 1)..].Replace('+', ' ')); return ""; }
            if (rq[0] == "POST" && path == "/chat")
            {
                if (!int.TryParse(hd.GetValueOrDefault("Content-Length"), out int len) || len is < 0 or > 4096) return;
                using var tm = CancellationTokenSource.CreateLinkedTokenSource(ct); tm.CancelAfter(5000);
                while (have < len) { int n = await s.ReadAsync(buf.AsMemory(have), tm.Token); if (n == 0) return; have += n; }
                try { using var d = JsonDocument.Parse(buf.AsMemory(0, len)); if (!set.Blocked.Contains(nick) && (!set.FriendsOnly || Peers.TryGetValue(id, out var fp) && fp.Friend)) Chat?.Invoke(new(nick, Wire.Cut(d.RootElement.GetProperty("ch").GetString(), 30), Wire.Cut(d.RootElement.GetProperty("text").GetString(), 500))); } catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { }
                have -= len; Buffer.BlockCopy(buf, len, buf, 0, have); await Reply(s, 200, "ok", ct); continue;
            }
            if (rq[0] != "GET") return;
            if (path == "/hello") await Reply(s, 200, JsonSerializer.Serialize(new { id = set.Id, nick = Me, files = lib.All.Count }), ct);
            else if (path == "/search")
            {
                var words = Q("q").Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(10).ToArray(); var type = Q("type");
                var l = words.Length == 0 ? new() : lib.All.Where(f => f.Sha1.Length > 0 && (type is "" or "All" || f.Type == type) && f.Match(words)).Take(300).Select(f => f.ToWire()).ToList();
                await Reply(s, 200, JsonSerializer.Serialize(l), ct);
            }
            else if (path == "/files") await Reply(s, 200, JsonSerializer.Serialize(lib.All.Where(f => f.Sha1.Length > 0).Take(5000).Select(f => f.ToWire())), ct);
            else if (path.StartsWith("/has/")) await Reply(s, 200, lib.ByHash(path[5..]) != null ? "1" : "0", ct);
            else if (path.StartsWith("/file/")) { if (!await Send(s, path[6..], hd.GetValueOrDefault("Range"), id, nick, ct)) return; }
            else await Reply(s, 404, "", ct);
        }
    }
    static readonly Dictionary<int, string> phrases = new() { [200] = "OK", [206] = "Partial Content", [403] = "Forbidden", [404] = "Not Found", [416] = "Range Not Satisfiable", [503] = "Busy" };
    static async Task Reply(NetworkStream s, int code, string body, CancellationToken ct)
    {
        var b = Encoding.UTF8.GetBytes(body); await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {code} {phrases[code]}\r\nContent-Length: {b.Length}\r\nContent-Type: application/json; charset=utf-8\r\n\r\n"), ct); await s.WriteAsync(b, ct);
    }
    async Task<bool> Send(NetworkStream s, string sha, string range, string id, string nick, CancellationToken ct)
    {
        var f = lib.ByHash(sha); if (f == null) { await Reply(s, 404, "", ct); return true; }
        if (Interlocked.Increment(ref live) > set.MaxUp) { Interlocked.Decrement(ref live); await Reply(s, 503, "", ct); return true; }
        Upload up;
        lock (Uploads)
        {
            var key = id + sha; up = Uploads.FirstOrDefault(x => x.Key == key);
            if (up == null) { if (Uploads.Count > 500) Uploads.RemoveAll(x => x.Live == 0); Uploads.Add(up = new Upload { Key = key, File = f.Name, User = nick, Size = f.Size }); }
            else if (up.Status == "Completed") { up.Status = "Running"; up.Sent = 0; }
            up.Live++;
        }
        try
        {
            if (up.Cts.IsCancellationRequested) { await Reply(s, 403, "", ct); return true; }
            FileStream fs; try { fs = new FileStream(f.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.Asynchronous); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await Reply(s, 404, "", ct); return true; }
            using (fs)
            {
                long size = fs.Length, a = 0, b = size - 1; bool part = false;
                if (size != f.Size) { await Reply(s, 404, "", ct); return true; }
                if (range != null && range.StartsWith("bytes=")) { var r = range[6..].Split('-'); if (r.Length == 2 && long.TryParse(r[0], out a)) { if (long.TryParse(r[1], out var e)) b = Math.Min(e, b); part = true; } if (a < 0 || a > b) { await Reply(s, 416, "", ct); return true; } }
                await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {(part ? "206 Partial Content" : "200 OK")}\r\nContent-Length: {b - a + 1}\r\nContent-Type: application/octet-stream\r\n{(part ? $"Content-Range: bytes {a}-{b}/{size}\r\n" : "")}\r\n"), ct);
                fs.Position = a; long left = b - a + 1; var buf = new byte[65536]; using var both = CancellationTokenSource.CreateLinkedTokenSource(ct, up.Cts.Token);
                while (left > 0)
                {
                    int n = await fs.ReadAsync(buf.AsMemory(0, (int)Math.Min(buf.Length, left)), both.Token); if (n == 0) return false;
                    await Throttle(n, both.Token);
                    using (var stall = CancellationTokenSource.CreateLinkedTokenSource(both.Token)) { stall.CancelAfter(60000); await s.WriteAsync(buf.AsMemory(0, n), stall.Token); }
                    left -= n; Interlocked.Add(ref up.Sent, n); Interlocked.Add(ref TotalUp, n); up.Last = Environment.TickCount64;
                }
            }
            return true;
        }
        finally { Interlocked.Decrement(ref live); lock (Uploads) { up.Live--; up.Last = Environment.TickCount64; if (up.Cts.IsCancellationRequested) up.Status = "Cancelled"; else if (up.Sent >= up.Size) up.Status = "Completed"; } }
    }
    async Task Throttle(int n, CancellationToken ct)
    {
        while (set.UpKB > 0)
        {
            lock (upLock)
            {
                long now = Environment.TickCount64, cap = Math.Max(65536, set.UpKB * 1024L / 4); upTokens = Math.Min(cap, upTokens + (now - lastFill) * set.UpKB * 1024 / 1000); lastFill = now;
                if (upTokens >= n) { upTokens -= n; return; }
            }
            await Task.Delay(30, ct);
        }
    }
}

/// <summary>Opens the listening port on the home router, only when the user asked for Internet friends.</summary>
public static class Upnp
{
    static string control, service; public static string External, Error;
    static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(6), MaxResponseContentBufferSize = 1 << 20 };
    static async Task<bool> Find()
    {
        if (control != null) return true;
        using var u = new UdpClient(new IPEndPoint(IPAddress.Parse(Mesh.LocalIp()), 0));
        foreach (var st in new[] { "urn:schemas-upnp-org:service:WANIPConnection:1", "urn:schemas-upnp-org:service:WANPPPConnection:1", "urn:schemas-upnp-org:device:InternetGatewayDevice:1" })
        { var q = Encoding.ASCII.GetBytes($"M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: {st}\r\n\r\n"); await u.SendAsync(q, q.Length, new(IPAddress.Parse("239.255.255.250"), 1900)); }
        using var t = new CancellationTokenSource(4000);
        try
        {
            while (true)
            {
                var r = await u.ReceiveAsync(t.Token); var loc = Encoding.ASCII.GetString(r.Buffer).Split('\n').FirstOrDefault(l => l.StartsWith("location:", StringComparison.OrdinalIgnoreCase))?[9..].Trim();
                // the description must live on the device that answered
                if (loc == null || !Uri.TryCreate(loc, UriKind.Absolute, out var uri) || uri.Host != r.RemoteEndPoint.Address.ToString()) continue;
                try
                {
                    var x = System.Xml.Linq.XDocument.Parse(await web.GetStringAsync(uri));
                    foreach (var s in x.Descendants().Where(e => e.Name.LocalName == "service"))
                    {
                        var type = s.Elements().FirstOrDefault(e => e.Name.LocalName == "serviceType")?.Value ?? ""; if (!type.Contains("WANIPConnection") && !type.Contains("WANPPPConnection")) continue;
                        var c = new Uri(uri, s.Elements().First(e => e.Name.LocalName == "controlURL").Value); if (c.Host != uri.Host) continue; control = c.ToString(); service = type; return true;
                    }
                }
                catch (Exception e) when (e is HttpRequestException or System.Xml.XmlException or OperationCanceledException or UriFormatException) { }
            }
        }
        catch (OperationCanceledException) { return false; }
    }
    static async Task<string> Call(string action, string args)
    {
        using var m = new HttpRequestMessage(HttpMethod.Post, control) { Content = new StringContent($"<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body><u:{action} xmlns:u=\"{service}\">{args}</u:{action}></s:Body></s:Envelope>", Encoding.UTF8, "text/xml") };
        m.Headers.TryAddWithoutValidation("SOAPAction", $"\"{service}#{action}\""); using var r = await web.SendAsync(m); r.EnsureSuccessStatusCode(); return await r.Content.ReadAsStringAsync();
    }
    public static async Task<string> ExternalIp()
    {
        try { if (!await Find()) return null; var x = System.Xml.Linq.XDocument.Parse(await Call("GetExternalIPAddress", "")); return External = x.Descendants().First(e => e.Name.LocalName == "NewExternalIPAddress").Value; }
        catch (Exception e) { Error = e.Message; return null; }
    }
    public static async Task<bool> Map(int port)
    {
        try
        {
            if (await ExternalIp() == null) { Error ??= "No UPnP router found"; return false; }
            await Call("AddPortMapping", $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{port}</NewExternalPort><NewProtocol>TCP</NewProtocol><NewInternalPort>{port}</NewInternalPort><NewInternalClient>{Mesh.LocalIp()}</NewInternalClient><NewEnabled>1</NewEnabled><NewPortMappingDescription>iMesh</NewPortMappingDescription><NewLeaseDuration>0</NewLeaseDuration>");
            Error = null; return true;
        }
        catch (Exception e) { Error = e.Message; return false; }
    }
    public static async Task Unmap(int port) { try { if (await Find()) await Call("DeletePortMapping", $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{port}</NewExternalPort><NewProtocol>TCP</NewProtocol>"); } catch (Exception e) { Error = e.Message; } }
}
