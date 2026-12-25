using System.Collections.ObjectModel;
using System.Windows.Media;

namespace IMesh;

/// <summary>Plays library files and free downloads itself, and hands catalog songs to the YouTube view. The queue is the "Now Playing" list.</summary>
public sealed class Player
{
    readonly MediaPlayer mp = new() { ScrubbingEnabled = true }; readonly Settings set; readonly Random rnd = new(); int misses, turn; bool opened; ITube tube; bool onTube; double volume; bool muted; double tubePos, tubeLen; List<string> ids = new(); int idAt;
    public readonly ObservableCollection<Track> Queue = new(); public Track Current { get; private set; } public bool Playing { get; private set; } public DrawingBrush Picture { get; private set; } public bool OnTube => onTube; public bool IsPreview { get; private set; }
    public event Action Changed; public event Action<Track, string> Failed; public event Action Drained;
    public Player(Settings s)
    {
        set = s; volume = s.Volume; mp.Volume = volume;
        mp.MediaOpened += (_, _) =>
        {
            opened = true; misses = 0; if (mp.HasVideo) { double w = Math.Max(1, mp.NaturalVideoWidth), h = Math.Max(1, mp.NaturalVideoHeight); Picture = new DrawingBrush(new VideoDrawing { Player = mp, Rect = new(0, 0, w, h) }) { Stretch = Stretch.Uniform }; }
            if (Current is { Length: <= 0 } && Length > 0) { Current.Length = Length; Current.Up(); } Changed?.Invoke();
        };
        mp.MediaEnded += (_, _) => { if (!onTube) Next(true); }; mp.MediaFailed += (_, e) => { if (!onTube) Fail(e.ErrorException?.Message ?? ""); };
    }
    /// <summary>The window lends its YouTube view; null when the window goes away.</summary>
    public ITube Tube { get => tube; set { if (tube != null) tube.State -= TubeState; if (value == null && onTube) Clear(false); tube = value; if (tube != null) tube.State += TubeState; } }
    void TubeState(string s, double pos, double len)
    {
        if (!onTube) return; if (len > 0) tubeLen = len; if (s is "time" or "playing" or "paused") tubePos = pos;
        switch (s)
        {
            case "playing": misses = 0; opened = true; if (!Playing) { Playing = true; } Changed?.Invoke(); break; case "paused": if (Playing) { Playing = false; Changed?.Invoke(); } break;
            case "ended": Next(true); break; case "error": idAt++; TryTube(turn); break;
        }
    }
    void Fail(string why) { var t = Current; opened = false; Playing = false; if (t != null) { t.Broken = true; Failed?.Invoke(t, why); } if (++misses < Math.Min(8, Queue.Count)) Next(true); else Changed?.Invoke(); }
    public double Pos => onTube ? tubePos : opened ? mp.Position.TotalSeconds : 0; public double Length => onTube && tubeLen > 0 ? tubeLen : opened && !onTube && mp.NaturalDuration.HasTimeSpan ? mp.NaturalDuration.TimeSpan.TotalSeconds : Current?.Length ?? 0;
    /// <summary>Kept here and not read back from MediaPlayer, which jumps to 50% whenever a file is closed.</summary>
    public double Volume { get => volume; set { volume = Math.Clamp(value, 0, 1); set.Volume = volume; Loud(); } } public bool Muted { get => muted; set { muted = value; Loud(); } }
    void Loud() { mp.Volume = volume; mp.IsMuted = muted; if (onTube) tube?.Cmd($"vol({(int)(volume * 100)},{(muted ? 1 : 0)})"); }
    public void Play(IEnumerable<Track> list, Track start) { var l = list.ToList(); Queue.Clear(); foreach (var t in l) Queue.Add(t); misses = 0; Start(start ?? l.FirstOrDefault()); }
    public void Start(Track t)
    {
        if (t == null) return; int my = ++turn; if (Current != null) Current.Playing = false; mp.Close(); if (onTube) tube?.Close(); onTube = opened = IsPreview = false; tubePos = tubeLen = 0; Picture = null; Current = t; if (!Queue.Contains(t)) Queue.Add(t); t.Playing = true; t.Broken = false;
        if (t.Path == null && t.Sha1.Length > 0 && t.StreamId == 0) t.Path = E.Lib.ByHash(t.Sha1)?.Path; if (t.Path != null && File.Exists(t.Path)) { Open(new Uri(t.Path)); return; } if (t.Url != null) { Open(new Uri(t.Url)); return; } if (t.StreamId > 0) { StartStream(t, my); return; } Fail(t.Path ?? "");
    }
    void Open(Uri u) { mp.Open(u); Loud(); mp.Play(); Playing = true; Changed?.Invoke(); }
    async void StartStream(Track t, int my)
    {
        onTube = Playing = true; Changed?.Invoke(); ids = new(); idAt = 0; if (tube != null) try { ids = await E.Cat.Videos(t); } catch (Exception e) when (e is HttpRequestException or OperationCanceledException or InvalidOperationException) { } if (my == turn) TryTube(my);
    }
    async void TryTube(int my)
    {
        while (my == turn && tube != null && idAt < ids.Count) { if (await tube.Load(ids[idAt])) { if (my == turn) { Loud(); } return; } idAt++; } if (my != turn) return;
        // no playable video: fall back to the 30-second sample of the catalog
        onTube = false; tube?.Close(); var t = Current; var p = t == null ? "" : await E.Cat.FreshPreview(t.StreamId); if (my != turn) return; if (p.Length > 0 && Uri.TryCreate(p, UriKind.Absolute, out var u)) { IsPreview = true; Open(u); } else Fail("");
    }
    public void Toggle()
    {
        if (Current == null) { misses = 0; Start(Queue.FirstOrDefault()); return; } if (onTube) { tube?.Cmd(Playing ? "pause()" : "play()"); Playing = !Playing; Changed?.Invoke(); return; }
        if (Playing) mp.Pause(); else { if (!opened && Current.Broken) { misses = 0; Start(Current); return; } mp.Play(); } Playing = !Playing; Changed?.Invoke();
    }
    public void Stop() { if (onTube) { tube?.Cmd("halt()"); tubePos = 0; } else mp.Stop(); Playing = false; Changed?.Invoke(); }
    /// <summary>Lets go of the file so that it can be edited or deleted.</summary>
    public void Release(string path) { if (Current?.Path == path && path != null) Clear(false); }
    public void Clear(bool queue = true) { turn++; mp.Close(); if (onTube) tube?.Close(); onTube = opened = Playing = IsPreview = false; Picture = null; if (Current != null) Current.Playing = false; Current = null; if (queue) Queue.Clear(); Changed?.Invoke(); }
    public void Next(bool auto = false)
    {
        if (Queue.Count == 0) return; int i = Queue.IndexOf(Current); if (auto && set.Repeat && Queue.Count == 1) { if (Current?.Broken == true) return; Start(Current); return; }
        if (set.Shuffle && Queue.Count > 1) { int n; do n = rnd.Next(Queue.Count); while (n == i); i = n; } else if (i + 1 < Queue.Count) i++; else if (set.Repeat || !auto) i = 0; else { Stop(); Drained?.Invoke(); return; }
        if (i >= Queue.Count - 2) Drained?.Invoke(); Start(Queue[i]);
    }
    public void Prev() { if (Queue.Count == 0) return; if (Pos > 4) { Seek(0); return; } int i = Queue.IndexOf(Current); Start(Queue[(Math.Max(0, i) - 1 + Queue.Count) % Queue.Count]); }
    public void Seek(double f) { if (Length <= 0) return; if (onTube) { tubePos = f * Length; tube?.Cmd(FormattableString.Invariant($"seek({tubePos:0.0})")); } else if (opened) mp.Position = TimeSpan.FromSeconds(f * Length); }
}
