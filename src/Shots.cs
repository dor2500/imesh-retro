using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace IMesh;

/// <summary>--shots --out DIR: the pictures of the README, taken from the real window with freely licensed music only. Always silent.</summary>
static class Shots
{
    static string dir;
    static void Pump(Func<bool> until, double seconds) { var t = Environment.TickCount64; while (!until() && Environment.TickCount64 - t < seconds * 1000) { var f = new DispatcherFrame(); var d = new DispatcherTimer(TimeSpan.FromMilliseconds(30), DispatcherPriority.Background, (_, _) => f.Continue = false, Dispatcher.CurrentDispatcher); Dispatcher.PushFrame(f); d.Stop(); } }
    static void Snap(Window w, string name)
    {
        Pump(() => false, .6); var h = new WindowInteropHelper(w).Handle; GetClientRect(h, out var r); using var b = new System.Drawing.Bitmap(r.R, r.B); using (var g = System.Drawing.Graphics.FromImage(b)) { var dc = g.GetHdc(); PrintWindow(h, dc, 3); g.ReleaseHdc(dc); }
        if (w.FlowDirection == FlowDirection.RightToLeft) b.RotateFlip(System.Drawing.RotateFlipType.RotateNoneFlipX); // the device context of a right-to-left window is mirrored
        b.Save(Path.Combine(dir, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
    }
    public static int Run(string o)
    {
        dir = Path.GetFullPath(o ?? "docs/screenshots"); Directory.CreateDirectory(dir); Settings.Dir = Path.Combine(Path.GetTempPath(), "imesh-shots"); if (Directory.Exists(Settings.Dir)) Directory.Delete(Settings.Dir, true); var s = Settings.Load(); s.Nick = "Noa"; s.Downloads = Path.Combine(Settings.Dir, "iMesh"); s.Port = 42893; s.Scan = false; s.AlertSound = s.AlertTray = false; Directory.CreateDirectory(s.Downloads); E.Start(s); E.Play.Muted = true; E.Mesh.Connect();
        MainWindow Open() { var w = new MainWindow { ShowInTaskbar = false, ShowActivated = false, Width = 1024, Height = 670 }; w.Show(); return w; } var w = Open(); w.ProbeSearch("Kevin MacLeod"); Pump(() => !w.ProbeTab.Finding && w.ProbeTab.Count > 20, 40); Pump(() => false, 4);
        var rows = w.ProbeTab.Rows.Where(t => t.Stream && t.Artist == "Kevin MacLeod").Take(30).ToList(); foreach (var t in rows.Take(9)) t.Keep(); if (rows.Count > 2) { rows[1].Fav = rows[4].Fav = true; E.Play.Play(rows, rows[0]); Pump(() => E.Play.Pos > 12, 60); w.ProbeBeat(); } Snap(w, "search");
        w.AddToPlaylist("Road trip", rows.Take(4).ToList()); w.AddToPlaylist("Study", rows.Skip(4).Take(4).ToList()); w.Notice(""); E.Play.Clear(false);
        var free = E.Arc.Albums("jazz", "downloads desc", 3, default); Pump(() => free.IsCompleted, 40); if (free.IsCompletedSuccessfully && free.Result.Count > 0) { w.ProbeAlbum(free.Result[0]); Pump(() => false, 6); Snap(w, "album"); var tr = E.Arc.Tracks(free.Result[0].Id, "Music", default); Pump(() => tr.IsCompleted, 40); foreach (var h in tr.Result.Take(4)) E.Tr.Add(h); w.Downloads(); var d = Application.Current.Windows.OfType<DownloadsWindow>().First(); Pump(() => E.Tr.All.Any(x => x.Progress > .3), 60); d.Tick(); Snap(d, "downloads"); Pump(() => E.Tr.All.All(x => x.Status is "Completed" or "Failed"), 240); d.Close(); }
        var scan = Task.Run(() => E.Lib.Refresh()); Pump(() => scan.IsCompleted, 30); w.ProbeLib("tracks"); var own = E.Lib.All.Select(Track.Of).ToList(); if (own.Count > 0) { E.Play.Play(own, own[0]); Pump(() => E.Play.Pos > 20, 40); } w.Notice("Discover charts, albums and new artists"); w.ProbeLib("tracks"); w.ProbeBeat(); Snap(w, "library"); E.Play.Clear();
        w.ProbeFree(); Pump(() => false, 12); Snap(w, "discover"); w.OpenTab("dj"); Snap(w, "dj"); var p = new PrefsWindow("General") { ShowActivated = false }; p.Show(); Snap(p, "preferences"); p.Close(); Skin.Apply("Green"); w.OpenTab("home"); Pump(() => false, 1); Snap(w, "green"); Skin.Apply("Blue"); w.Exit();
        Lang.Set("he"); s.Language = "he"; w = Open(); w.ProbeLib("tracks"); Pump(() => false, 1); w.ProbeBeat(); Snap(w, "hebrew"); w.ProbeSearch("Kevin MacLeod"); Pump(() => !w.ProbeTab.Finding && w.ProbeTab.Count > 20, 40); Pump(() => false, 3); var he = w.ProbeTab.Rows.Where(t => t.Stream && t.Artist == "Kevin MacLeod").Take(20).ToList(); if (he.Count > 0) { E.Play.Play(he, he[0]); Pump(() => E.Play.Pos > 8, 60); w.ProbeBeat(); } Snap(w, "hebrew_search"); w.Exit(); E.Mesh.Disconnect(); return 0;
    }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [DllImport("user32")] static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
}
