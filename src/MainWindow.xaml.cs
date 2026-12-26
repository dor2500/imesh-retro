using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace IMesh;

public partial class MainWindow : Window
{
    readonly DispatcherTimer tick = new() { Interval = TimeSpan.FromMilliseconds(500) }; readonly System.Windows.Forms.NotifyIcon tray; bool exiting, mini; double fullHeight, fullWidth; int beat, promo; string note; long noteUntil; Window full; public bool Rebuild; DownloadsWindow downWin; readonly List<ChatWindow> chats = new();
    static readonly string[] Promos = { "Tell your friends about iMesh: more users, more music!", "Share your music folder in Preferences, Library & Downloads", "Meet everyone who is online in the People tab", "Discover charts, albums and new artists" };

    public MainWindow()
    {
        FlowDirection = Lang.Flow; InitializeComponent(); WordMark.Data = Geometry.Parse(Logo.Word); var s = E.Set;
        if (s.Window is { Length: 4 } w && w[0] > SystemParameters.VirtualScreenLeft - 200 && w[0] < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 100 && w[1] >= SystemParameters.VirtualScreenTop - 10 && w[1] < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 80) { WindowStartupLocation = WindowStartupLocation.Manual; Left = w[0]; Top = w[1]; Width = Math.Max(760, w[2]); Height = Math.Max(400, w[3]); }
        BuildTabs(); BuildSide(); Seek.Dropped += E.Play.Seek; Vol.Value = E.Play.Volume; Vol.Changed += v => { E.Play.Volume = v; E.Play.Muted = false; Sync(); }; Vol.Dropped += _ => s.Save();
        E.Play.Changed += Sync; E.Play.Failed += PlayFailed; E.Play.Drained += DjMore; E.Lib.Changed += LibChanged; E.Tr.Finished += Finished; E.Mesh.Chat += GotChat;
        tray = new System.Windows.Forms.NotifyIcon { Text = "iMesh Retro" }; using (var st = Application.GetResourceStream(new Uri("pack://application:,,,/assets/app.ico")).Stream) tray.Icon = new System.Drawing.Icon(st, System.Windows.Forms.SystemInformation.SmallIconSize);
        tray.MouseUp += (_, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Right) TrayMenu(); else if (e.Button == System.Windows.Forms.MouseButtons.Left) Restore(); };
        tick.Tick += (_, _) => Beat(); tick.Start(); PreviewKeyDown += Keys; Promo.Text = Lang.T(Promos[0]); StateChanged += (_, _) => { Root.Margin = WindowState == WindowState.Maximized ? new(SystemParameters.WindowResizeBorderThickness.Left + 3) : new(0); }; Drop += Dropped; AllowDrop = true; OpenTab("home"); E.Play.Tube = Tube; Tube.FullScreen += on => { tubeFull = on; TubePlace(); }; Sync(); Beat();
    }
    bool tubeBig, tubeFull; WindowState beforeFull;
    void TubeSize(object s, RoutedEventArgs e) { tubeBig = !tubeBig; TubePlace(); }
    void TubePlace()
    {
        bool on = E.Play.OnTube; TubePane.Visibility = on ? Visibility.Visible : Visibility.Collapsed; TubeSizeText.Text = Lang.T(tubeBig ? "Small video" : "Large video"); bool wide = on && (tubeBig || tubeFull); TubePane.HorizontalAlignment = wide ? HorizontalAlignment.Stretch : HorizontalAlignment.Right; TubePane.VerticalAlignment = wide ? VerticalAlignment.Stretch : VerticalAlignment.Bottom; TubePane.Width = wide ? double.NaN : 213; TubePane.Height = wide ? double.NaN : 222; Grid.SetColumnSpan(TubePane, tubeBig && !tubeFull ? 1 : 2);
        if (SidePane.Child is FrameworkElement p) p.Margin = new(0, 0, 0, on && !wide ? 222 : 0); if (tubeFull && WindowState != WindowState.Maximized) { beforeFull = WindowState; WindowState = WindowState.Maximized; } else if (!tubeFull && beforeFull != WindowState && on && WindowState == WindowState.Maximized && fullByUs) WindowState = beforeFull; fullByUs = tubeFull; foreach (int i in new[] { 0, 1, 3, 4 }) if (!mini) Root.RowDefinitions[i].Height = tubeFull ? new(0) : new(i == 0 ? 81 : i == 1 ? 33 : i == 3 ? 35 : 4);
    }
    bool fullByUs;
    protected override void OnSourceInitialized(EventArgs e) { base.OnSourceInitialized(e); int one = 1; DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref one, 4); }
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
    public void ShowTray() => tray.Visible = true;
    void Ui(Action a) { if (!Dispatcher.HasShutdownStarted) Dispatcher.BeginInvoke(a); }

    // ---- tabs ----
    class Tab { public string Id; public Grid View; public TabShape Shape; public UIElement Page; public SearchTab Search; }
    readonly List<Tab> tabs = new(); Tab cur; readonly Dictionary<string, UIElement> pages = new();
    void BuildTabs()
    {
        foreach (var (id, icon, text, w) in new[] { ("home", "tabhome", (string)null, 41), ("library", "tablib", "Library", 90), ("dj", "tabdj", "DJ", 90), ("people", "tabpeople", "People", 87), ("discover", "tabdiscover", "Discover", 95) }) AddTab(id, icon, text == null ? null : Lang.T(text), w, null);
        var g = new Grid { Width = 28, Height = 19, Margin = new(4, 0, 0, 4), Cursor = Cursors.Hand, ToolTip = Lang.T("New search"), VerticalAlignment = VerticalAlignment.Bottom }; var sh = new TabShape { Small = true }; g.Children.Add(sh); g.Children.Add(new Ico { Kind = "glass", Fill = Skin.B(0x333333), Width = 10, Height = 10 }); g.MouseEnter += (_, _) => sh.Hot = true; g.MouseLeave += (_, _) => sh.Hot = false; g.Click(() => NewSearch("", "All", false)); Tabs.Children.Add(g);
    }
    Tab AddTab(string id, string icon, string text, double w, SearchTab st)
    {
        var t = new Tab { Id = id, Search = st, Shape = new TabShape { First = id == "home" } }; t.View = new Grid { Height = 27, MinWidth = w, Margin = new(id == "home" ? 0 : -3, 0, 0, 0), Cursor = Cursors.Hand, Background = Brushes.Transparent }; t.View.Children.Add(t.Shape);
        var row = U.Row(new Ico { Kind = icon, Fill = Skin.B(0x888888), Width = icon == "glass" ? 11 : 15, Height = icon == "glass" ? 11 : 15 }); row.HorizontalAlignment = text == null ? HorizontalAlignment.Center : HorizontalAlignment.Left; if (text != null) { row.Margin = new(11, 0, 14, 0); row.Children.Add(U.Text(text, 13.6, 0x4a4a4a).M(5, 0, 0, 1)); ((TextBlock)row.Children[1]).MaxWidth = 110; }
        if (st != null) { var x = new Ico { Kind = "close", Fill = Skin.B(0xb0b0b0), Width = 8, Height = 8, Margin = new(9, 1, 0, 0), Cursor = Cursors.Hand }; x.Click(() => CloseTab(t)); row.Children.Add(x); t.View.MouseDown += (_, e) => { if (e.ChangedButton == MouseButton.Middle) CloseTab(t); }; }
        t.View.Children.Add(row); t.View.MouseEnter += (_, _) => t.Shape.Hot = true; t.View.MouseLeave += (_, _) => t.Shape.Hot = false; t.View.MouseLeftButtonDown += (_, _) => Select(t); tabs.Add(t); if (st != null) Tabs.Children.Insert(Tabs.Children.Count - 1, t.View); else Tabs.Children.Add(t.View); return t;
    }
    void CloseTab(Tab t) { t.Search.Job?.Stop(); int i = tabs.IndexOf(t); tabs.Remove(t); Tabs.Children.Remove(t.View); if (cur == t) Select(tabs[Math.Min(i, tabs.Count - 1)]); }
    public void OpenTab(string id) => Select(tabs.First(t => t.Id == id));
    void Select(Tab t)
    {
        cur = t; foreach (var x in tabs) { x.Shape.On = x == t; Panel.SetZIndex(x.View, x == t ? 9 : 0); } t.Page ??= t.Search?.Root ?? t.Id switch { "home" => HomePage(), "library" => LibraryPage(), "dj" => DjPage(), "people" => PeoplePage(), _ => DiscoverPage() };
        Stage.Children.Clear(); Stage.Children.Add(t.Page); HideVideo(); Refresh();
    }
    void NewSearch(string text, string type, bool go = true) { if (go && E.Set.KeepHistory) { var h = E.Set.History; h.RemoveAll(x => x.Equals(text, StringComparison.OrdinalIgnoreCase)); h.Insert(0, text); if (h.Count > 20) h.RemoveAt(20); E.Set.Save(); } var st = new SearchTab(this); var t = AddTab("search", "glass", text.Length > 0 ? text : Lang.T("Search"), 120, st); st.Title = s => ((TextBlock)((StackPanel)t.View.Children[1]).Children[1]).Text = s; Select(t); if (go) st.Go(text, type); else st.FocusBox(); if (tabs.Count(x => x.Search != null) > 6) CloseTab(tabs.First(x => x.Search != null)); }
    public void SearchFor(string text, string type = "All") { if (!string.IsNullOrWhiteSpace(text)) NewSearch(text.Trim(), type); }
    public void Browse(Peer p) { var st = new SearchTab(this); var t = AddTab("search", "tabpeople", p.Nick, 120, st); Select(t); st.Browse(p); }
    void QueryKey(object s, KeyEventArgs e) { if (e.Key == Key.Enter && Query.Text.Trim().Length > 0) SearchFor(Query.Text); }
    void QueryHistory(object s, RoutedEventArgs e) => U.Menu(SearchBox, E.Set.History.Count == 0 ? new object[] { U.Mi(Lang.T("No recent searches"), null, false) } : E.Set.History.Take(15).Select(h => (object)U.Mi(h.Replace("_", "__"), () => { Query.Text = h; SearchFor(h); })).Append(new Separator()).Append(U.Mi(Lang.T("Clear history"), () => { E.Set.History.Clear(); E.Set.Save(); })));

    // ---- right pane ----
    string side; readonly Dictionary<string, (Grid view, TabShape shape, Ico ico)> sideBtn = new(); ListBox queueBox; TextBlock queueSum; StackPanel nowInfo, sideList; Image sideCover; Track recFor;
    void BuildSide()
    {
        foreach (var (id, icon, tip) in new[] { ("recs", "star", "Recommendations"), ("friends", "people", "Friends"), ("playing", "list", "Now Playing") }) { var g = new Grid { Width = 32, Height = 30, Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = Lang.T(tip), Margin = new(2, 0, 2, 0) }; var sh = new SideShape(); var ic = new Ico { Kind = icon, Fill = Skin.B(0x666666), Width = 16, Height = 16 }; g.Children.Add(sh); g.Children.Add(ic); g.Click(() => ShowSide(side == id ? "" : id)); SideTabs.Children.Add(g); sideBtn[id] = (g, null, ic); g.Tag = sh; }
        ShowSide(E.Set.Side);
    }
    class SideShape : FrameworkElement { public bool On; protected override void OnRender(DrawingContext c) { if (!On) return; double w = ActualWidth, h = ActualHeight; c.DrawGeometry(Skin.B(0xf9f9f9), new Pen(Skin.B(0x7a7a7a), 1), Geometry.Parse(FormattableString.Invariant($"M.5,{h} V3 Q.5,.5 3,.5 H{w - 3} Q{w - .5},.5 {w - .5},3 V{h}"))); c.DrawRectangle(Skin.B(0xf9f9f9), null, new(1, h - 1.5, w - 2, 1.5)); } }
    void ShowSide(string id)
    {
        side = E.Set.Side = id; foreach (var (k, v) in sideBtn) { var sh = (SideShape)v.view.Tag; sh.On = k == id; sh.InvalidateVisual(); v.ico.Fill = Skin.B(k == id ? 0x444444u : 0x666666u); } SideCol.Width = new(id.Length > 0 ? 214 : 0); queueBox = null; sideList = null; recFor = null; if (id.Length == 0) { SidePane.Child = null; return; }
        var g = new Grid(); foreach (var h in new[] { new GridLength(32), new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.RowDefinitions.Add(new() { Height = h });
        g.Children.Add(U.Text(Lang.T(id == "playing" ? "Now Playing" : id == "friends" ? "Friends" : "Recommendations"), 12.8, 0x444444, false, U.Verdana).M(11, 0, 24)); var x = new Ico { Kind = "close", Fill = Skin.B(0xb8b8b8), Width = 8, Height = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 0, 8, 0) }; x.Click(() => ShowSide("")); g.Children.Add(x);
        if (id == "playing")
        {
            var m = new Grid(); m.RowDefinitions.Add(new() { Height = GridLength.Auto }); m.RowDefinitions.Add(new()); var top = new Border { BorderBrush = Skin.B(0xbdbdbd), BorderThickness = new(0, 0, 0, 1), Padding = new(12, 2, 4, 9) }; sideCover = new Image { Stretch = Stretch.UniformToFill }; nowInfo = new StackPanel { Margin = new(6, 0, 0, 0) };
            var tg = new Grid(); tg.ColumnDefinitions.Add(new() { Width = new(60) }); tg.ColumnDefinitions.Add(new()); var cb = new Border { Width = 60, Height = 60, BorderBrush = Skin.B(0xb5b5b5), BorderThickness = new(1), Background = Brushes.White, Child = new Grid { Children = { new Ico { Kind = "note", Fill = Skin.B(0xd9d9d9), Width = 20, Height = 20 }, sideCover } } }; tg.Children.Add(cb); tg.Children.Add(nowInfo.At(0, 1)); top.Child = tg; m.Children.Add(top);
            queueBox = new ListBox { ItemsSource = E.Play.Queue, ItemTemplate = (DataTemplate)FindResource("QueueRow"), ItemContainerStyle = (Style)FindResource("PlainItem"), Background = Brushes.Transparent, BorderThickness = new(0), Margin = new(2, 6, 0, 0), HorizontalContentAlignment = HorizontalAlignment.Stretch, SelectionMode = SelectionMode.Extended, Padding = new(0) }; ScrollViewer.SetHorizontalScrollBarVisibility(queueBox, ScrollBarVisibility.Disabled); queueBox.MouseDoubleClick += (_, _) => { if (queueBox.SelectedItem is Track t) E.Play.Start(t); }; queueBox.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, new RoutedEventHandler((_, e) => RowButton(e, null)));
            queueBox.KeyDown += (_, e) => { if (e.Key == Key.Delete) foreach (var t in queueBox.SelectedItems.OfType<Track>().ToList()) E.Play.Queue.Remove(t); }; queueBox.MouseRightButtonUp += (_, _) => { if (queueBox.SelectedItem is Track t) U.Menu(queueBox, TrackMenu(new() { t }, null).Append(new Separator()).Append(U.Mi(Lang.T("Remove from list"), () => { foreach (var q in queueBox.SelectedItems.OfType<Track>().ToList()) E.Play.Queue.Remove(q); })), false); }; m.Children.Add(queueBox.At(1)); g.Children.Add(m.At(1));
            queueSum = U.Text("", 11, 0x555555); queueSum.Margin = new(8, 0, 4, 0); g.Children.Add(U.Row(U.Link(Lang.T("Save"), SaveQueue, 11), U.Text("  |  ", 11, 0x88aacc), U.Link(Lang.T("Clear"), () => E.Play.Clear(), 11), queueSum).M(15, 8, 0, 9).At(2)); ShowNow();
        }
        else { sideList = new StackPanel { Margin = new(10, 4, 6, 6) }; g.Children.Add(new ScrollViewer { Content = sideList, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }.At(1)); if (id == "friends") g.Children.Add(U.Link("+ " + Lang.T("Add a Friend"), () => new FriendWindow { Owner = this }.ShowDialog(), 12).M(12, 8, 0, 9).At(2)); FillSide(); }
        SidePane.Child = g; TubePlace();
    }
    void ShowNow()
    {
        if (nowInfo == null || side != "playing") return; nowInfo.Children.Clear(); sideCover.Source = null; var t = E.Play.Current; if (t == null) { nowInfo.Children.Add(U.Text(Lang.T("Nothing is playing"), 12, 0x999999).M(2, 20)); return; }
        nowInfo.Children.Add(U.Text(t.Title, 11.4, 0x222222, false, U.Verdana)); nowInfo.Children.Add(U.Text(t.Artist, 10.6, 0x777777, false, U.Verdana).M(0, 4, 0, 7)); var r = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var (k, a, tip) in new (string, RoutedEventHandler, string)[] { ("sqdj", ShareDj, "Start DJ from this song"), ("sqvideo", ShareVideo, "Find videos"), ("sqfb", ShareFacebook, "Share on Facebook"), ("sqtw", ShareTwitter, "Post on Twitter") }) r.Children.Add(new Ico { Kind = k, Width = 24, Height = 24, Margin = new(0, 0, 3, 0), ToolTip = Lang.T(tip) }.Click(() => a(null, null))); nowInfo.Children.Add(r); LoadCover(t, sideCover);
    }
    public static async void LoadCover(Track t, Image into) { into.Tag = t; if (t.Path != null) { var i = await Task.Run(() => U.TagCover(t.Path)); if (into.Tag == t && i != null) { into.Source = i; return; } } if (t.Cover != null && into.Tag == t) into.Source = U.Cover(t.Cover, 160).Source; }
    async void FillSide()
    {
        if (sideList == null) return;
        if (side == "friends")
        {
            sideList.Children.Clear(); var ps = E.Mesh.Peers.Values.OrderBy(p => p.Nick).ToList(); if (ps.Count == 0) sideList.Children.Add(new TextBlock { Text = Lang.T("Nobody else is online yet. Run iMesh on another computer on this network and it will appear here by itself."), TextWrapping = TextWrapping.Wrap, Foreground = Skin.B(0x777777), Margin = new(2, 8, 4, 0) });
            foreach (var p in ps) { var r = U.Row(new Ico { Kind = "person", Fill = Skin.B(0x6fae5f), Width = 13, Height = 13 }, U.Text(p.Nick, 12.3, 0x333333).M(7), U.Text($"({p.Files})", 11, 0x999999).M(5)); r.Background = Brushes.Transparent; r.Height = 22; r.Click(() => U.Menu(r, new object[] { U.Mi(Lang.T("Browse library"), () => Browse(p)), U.Mi(Lang.T("Send a message"), () => OpenChat()) })); sideList.Children.Add(r); }
        }
        else if (E.Play.Current is not { } t) { sideList.Children.Clear(); sideList.Children.Add(new TextBlock { Text = Lang.T("When playing a song, recommendations will appear here."), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new(10, 200, 10, 0) }); recFor = null; }
        else if (recFor != t)
        {
            recFor = t; sideList.Children.Clear(); sideList.Children.Add(U.Text(Lang.T("Searching..."), 12, 0x999999)); List<Track> l = new(); try { long id = t.ArtistId; if (id == 0 && t.Artist.Length > 0) id = (await E.Cat.Artist(t.Artist))?.Id ?? 0; if (id > 0) l = await E.Cat.Radio(id); } catch (Exception e) when (e is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException) { }
            if (recFor != t || sideList == null || side != "recs") return; sideList.Children.Clear(); l = l.Where(x => x.StreamId != t.StreamId && SearchJob.Allowed(E.Set, x.Title + x.Artist, "a.mp3")).Take(14).ToList(); if (l.Count == 0) sideList.Children.Add(U.Text(Lang.T("Nothing similar was found."), 12, 0x777777));
            foreach (var x in l) { var r = U.Row(U.Cover(x.Cover, 38), U.Col(U.Text(x.Title, 12, 0x222222), U.Text(x.Artist, 11, 0x888888)).M(7)); ((StackPanel)r.Children[1]).Width = 135; r.Background = Brushes.Transparent; r.Margin = new(0, 0, 0, 8); r.MouseRightButtonUp += (_, _) => U.Menu(r, TrackMenu(new() { x }, l), false); r.Click(() => { E.Play.Queue.Insert(Math.Min(E.Play.Queue.Count, E.Play.Queue.IndexOf(E.Play.Current) + 1), x); E.Play.Start(x); }); sideList.Children.Add(r); }
        }
    }
    void SaveQueue() { if (E.Play.Queue.Count == 0) return; var n = AskWindow.Ask(this, "Save playlist", "Playlist name:", ""); if (n == null) return; AddToPlaylist(n, E.Play.Queue.ToList()); }

    // ---- shared track actions ----
    public void PlayTracks(IEnumerable<Track> all, Track start) { dj = null; var l = all.Where(t => t.Path != null || t.Url != null || t.Stream).ToList(); if (start is { Path: null, Url: null, Stream: false }) { Get(new() { start }); Notice(Lang.T("This track is on another user's computer. It will be downloaded first.")); return; } E.Play.Play(l, start); }
    public void Get(List<Track> l) { int n = 0, k = l.Count(t => t.Keep()); if (k > 0) { libDirty = true; foreach (var t in l) t.Up(); Notice(Lang.F(k == 1 ? "\"{1}\" was added to your library" : "{0} tracks were added to your library", k, l[0].Title)); if (l.All(t => t.Stream)) { Refresh(); return; } } foreach (var t in l) if (t.Hit != null && t.File == null) { E.Tr.Add(t.Hit); n++; } if (n > 0) Notice(Lang.F(n == 1 ? "Downloading \"{1}\"" : "Downloading {0} tracks", n, l[0].Title)); else if (l.Count > 0) Notice(Lang.T("Already in your library")); Refresh(); }
    public void RowButton(RoutedEventArgs e, IEnumerable<Track> all)
    {
        if (e.OriginalSource is not Button { DataContext: Track t } b) return; e.Handled = true; switch (b.Tag as string) { case "fav": if (t.Sha1.Length == 0) return; t.Fav = !t.Fav; libDirty = true; Sync(); break; case "play": PlayTracks(all, t); break; case "get": Get(new() { t }); break; case "send": U.Menu(b, SendMenu(new() { t })); break; }
    }
    IEnumerable<object> SendMenu(List<Track> l)
    {
        yield return U.Mi(Lang.T("Add to Now Playing"), () => { foreach (var t in l) if (t.Path != null || t.Url != null || t.Stream) E.Play.Queue.Add(Clone(t)); }); yield return new Separator(); foreach (var p in E.Set.Playlists) yield return U.Mi(p.Name.Replace("_", "__"), () => AddToPlaylist(p.Name, l), l.Any(t => t.Key != null)); yield return U.Mi(Lang.T("New playlist..."), () => { var n = AskWindow.Ask(this, "New playlist", "Playlist name:", ""); if (n != null) AddToPlaylist(n, l); }, l.Any(t => t.Key != null));
        var dr = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Removable && d.IsReady).ToList(); if (dr.Count > 0) { yield return new Separator(); foreach (var d in dr) yield return U.Mi(Lang.F("Copy to device {0}", d.Name), () => CopyToDevice(d.Name, l), l.Any(t => t.Path != null)); }
    }
    static Track Clone(Track t) => t.File != null ? Track.Of(t.File) : t.Stream ? (Track)t.Copy() : t.Hit != null ? Track.Of(t.Hit) : t;
    public void AddToPlaylist(string name, List<Track> l) { var p = E.Set.Playlists.FirstOrDefault(x => x.Name == name); if (p == null) E.Set.Playlists.Add(p = new() { Name = name }); foreach (var t in l) { if (t.Stream) t.Keep(); if (t.Key != null && !p.Files.Contains(t.Key)) p.Files.Add(t.Key); } E.Set.Save(); FillPlaylists(); libDirty = true; Notice(Lang.F("Saved in \"{0}\"", name)); }
    async void CopyToDevice(string root, List<Track> l)
    {
        int n = 0; try { var dir = Path.Combine(root, "Music"); Directory.CreateDirectory(dir); foreach (var t in l.Where(t => t.Path != null && File.Exists(t.Path))) { var to = Path.Combine(dir, Path.GetFileName(t.Path)); Notice(Lang.F("Copying {0}...", t.Title)); if (!File.Exists(to)) await Task.Run(() => File.Copy(t.Path, to)); n++; } Notice(Lang.F("{0} tracks are on the device", n)); libDirty = true; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Notice(e.Message); }
    }
    public IEnumerable<object> TrackMenu(List<Track> l, IEnumerable<Track> all)
    {
        if (l.Count == 0) yield break; var t = l[0]; bool own = t.File != null, st = t.Stream; yield return U.Mi(Lang.T("Play"), () => PlayTracks(all == null || l.Count > 1 ? l : all, t)); yield return U.Mi(Lang.T("Start DJ"), () => StartDj(t.Artist.Length > 0 ? t.Artist : t.Title, t)); yield return U.Mi(Lang.T("Share"), null, true, false, U.Mi(Lang.T("Share on Facebook"), () => Share(t, true)), U.Mi(Lang.T("Post on Twitter"), () => Share(t, false)));
        yield return U.Mi(Lang.T("Add to playlist"), null, own || st, false, E.Set.Playlists.Select(p => U.Mi(p.Name.Replace("_", "__"), () => AddToPlaylist(p.Name, l))).Append(U.Mi(Lang.T("New playlist..."), () => { var n = AskWindow.Ask(this, "New playlist", "Playlist name:", ""); if (n != null) AddToPlaylist(n, l); })).ToArray()); yield return st ? U.Mi(Lang.T("Add to library"), () => Get(l), l.Any(x => !x.InLibrary)) : U.Mi(Lang.T("Download to library"), () => Get(l), l.Any(x => x.Hit != null && x.File == null)); if (st) yield return U.Mi(Lang.T("Buy MP3"), () => Shell("https://www.amazon.com/s?i=digital-music&k=" + Uri.EscapeDataString(t.Artist + " " + t.Title)));
        yield return U.Mi(Lang.T("Browse"), null, true, false, U.Mi(Lang.T("More by this artist"), () => SearchFor(t.Artist), t.Artist.Length > 0), U.Mi(Lang.T("More from this album"), () => { if (t.AlbumId > 0) OpenAlbum(new Album("dz:" + t.AlbumId, t.Album, t.Artist, "", 0) { Pic = t.Cover }); else SearchFor(t.Album); }, t.Album.Length > 0)); yield return new Separator(); yield return U.Mi(Lang.T("Delete"), () => Delete(l), own || st && t.InLibrary); yield return U.Mi(Lang.T("Track information..."), () => { E.Play.Release(t.Path); new InfoWindow(t.File) { Owner = this }.ShowDialog(); libDirty = true; Refresh(); }, own); yield return U.Mi(Lang.T("Show in folder"), () => Reveal(t.Path), own);
    }
    public void Delete(List<Track> l)
    {
        l = l.Where(t => t.InLibrary || libPlaylist != null).ToList(); if (l.Count == 0) return; if (libPlaylist != null) { foreach (var t in l) libPlaylist.Files.Remove(t.Key); E.Set.Save(); libDirty = true; Refresh(); return; }
        var gone = l.Where(t => t.Stream).Select(t => t.StreamId).ToHashSet(); if (gone.Count > 0) { E.Set.Saved.RemoveAll(x => gone.Contains(x.Id)); E.Set.Favs.RemoveAll(f => gone.Any(g => f == "dz:" + g)); E.Set.Save(); libDirty = true; l = l.Where(t => !t.Stream).ToList(); Refresh(); if (l.Count == 0) return; }
        if (!AskWindow.Confirm(this, Lang.F(l.Count == 1 ? "Move \"{1}\" to the Recycle Bin?" : "Move {0} tracks to the Recycle Bin?", l.Count, l[0].Title))) return;
        foreach (var t in l) { E.Play.Release(t.Path); try { Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(t.Path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); E.Lib.Forget(t.Path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or OperationCanceledException) { Notice(e.Message); } }
    }
    public static void Reveal(string f) => Process.Start("explorer.exe", $"/select,\"{f}\"")?.Dispose();
    public static void Shell(string t) { try { Process.Start(new ProcessStartInfo(t) { UseShellExecute = true })?.Dispose(); } catch (System.ComponentModel.Win32Exception) { } }
    void Share(Track t, bool fb)
    {
        if (t == null) return; var item = t.Hit?.Desc ?? t.File?.Desc ?? ""; var url = t.Stream ? "https://www.deezer.com/track/" + t.StreamId : item.StartsWith("archive.org/details/") ? "https://" + item : ""; var text = Lang.F("Listening to {0} on iMesh", t.ToString());
        if (fb) { if (url.Length == 0) { Notice(Lang.T("Only tracks that have a public page can be shared on Facebook.")); return; } Shell("https://www.facebook.com/sharer/sharer.php?u=" + Uri.EscapeDataString(url)); } else Shell("https://twitter.com/intent/tweet?text=" + Uri.EscapeDataString(text) + (url.Length > 0 ? "&url=" + Uri.EscapeDataString(url) : ""));
    }
    void ShareDj(object s, RoutedEventArgs e) { if (E.Play.Current is { } t) StartDj(t.Artist.Length > 0 ? t.Artist : t.Title, t); } void ShareVideo(object s, RoutedEventArgs e) { if (E.Play.Current is { } t) SearchFor(t.Artist.Length > 0 ? t.Artist : t.Title, "Video"); } void ShareFacebook(object s, RoutedEventArgs e) => Share(E.Play.Current, true); void ShareTwitter(object s, RoutedEventArgs e) => Share(E.Play.Current, false);

    // ---- header ----
    void PlayClick(object s, RoutedEventArgs e) { if (E.Play.Current == null && E.Play.Queue.Count == 0) { var l = E.Lib.All.Where(f => f.Type == "Music").Select(Track.Of).ToList(); if (l.Count > 0) PlayTracks(l, l[0]); else if (E.Set.Saved.Count > 0) { l = E.Set.Saved.Select(Track.Of).ToList(); PlayTracks(l, l[0]); } else OpenTab("discover"); } else E.Play.Toggle(); }
    void PrevClick(object s, RoutedEventArgs e) => E.Play.Prev(); void NextClick(object s, RoutedEventArgs e) => E.Play.Next(); void StopClick(object s, RoutedEventArgs e) => E.Play.Stop();
    void ShuffleClick(object s, RoutedEventArgs e) { E.Set.Shuffle = !E.Set.Shuffle; E.Set.Save(); Sync(); } void RepeatClick(object s, RoutedEventArgs e) { E.Set.Repeat = !E.Set.Repeat; E.Set.Save(); Sync(); } void MuteClick(object s, RoutedEventArgs e) { E.Play.Muted = !E.Play.Muted; Sync(); }
    void HeartClick(object s, RoutedEventArgs e) { if (E.Play.Current is { Sha1.Length: > 0 } t) { t.Fav = !t.Fav; libDirty = true; Sync(); Refresh(); } }
    void SkinMenu(object s, RoutedEventArgs e) => U.Menu((FrameworkElement)s, Skin.All.Select(k => { var m = U.Mi(Lang.T(k.name), () => { E.Set.Skin = k.name; E.Set.Save(); Skin.Apply(k.name); }, true, false); m.Icon = new System.Windows.Shapes.Rectangle { Width = 14, Height = 14, Fill = Skin.B(k.color), Stroke = Brushes.Gray, StrokeThickness = E.Set.Skin == k.name ? 2 : 0 }; return (object)m; }));
    void Sync()
    {
        var p = E.Play; var t = p.Current; SongTitle.Text = t == null ? "" : Lang.Bidi(t.Title) + (t.Stream && t.Artist.Length > 0 ? " - " + t.Artist : "") + (p.IsPreview ? " (" + Lang.T("30 second sample") + ")" : ""); WordMark.Visibility = t == null ? Visibility.Visible : Visibility.Collapsed; Social.Visibility = Heart.Visibility = t == null ? Visibility.Collapsed : Visibility.Visible; Seek.Handle = t != null; PlayIco.Kind = p.Playing ? "pause" : "play"; Seek.InvalidateVisual();
        HeartIco.Hollow = t?.Fav != true; if (t?.Fav == true) HeartIco.Fill = Skin.B(0xff7fa8); else HeartIco.SetResourceReference(Ico.FillProperty, "InkDim"); ShufIco.Opacity = E.Set.Shuffle ? 1 : .5; RepIco.Opacity = E.Set.Repeat ? 1 : .5; VolIco.Kind = p.Muted || p.Volume == 0 ? "mute" : "volume"; if (!Vol.Dragging) Vol.Value = p.Volume; ShowNow(); if (side == "recs") FillSide(); PaintCover(); TubePlace(); if (p.Picture != null && lastPicture != p.Picture && t is { Video: true }) ShowVideo(); if (p.Picture == null) HideVideo(); lastPicture = p.Picture;
    }
    DrawingBrush lastPicture; void ShowVideo() { if (E.Play.Picture == null) return; VideoArea.Background = E.Play.Picture; VideoName.Text = E.Play.Current?.ToString(); VideoPane.Visibility = Visibility.Visible; } void HideVideo() => VideoPane.Visibility = Visibility.Collapsed; void VideoClose(object s, RoutedEventArgs e) => HideVideo();
    void VideoFull(object s, RoutedEventArgs e)
    {
        if (full != null || E.Play.Picture == null) return; full = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, WindowState = WindowState.Maximized, Topmost = true, Background = Brushes.Black, Cursor = Cursors.None, Owner = this, ShowInTaskbar = false, Content = new Border { Background = E.Play.Picture } }; full.KeyDown += (_, k) => { if (k.Key is Key.Escape or Key.F11) full.Close(); else if (k.Key == Key.Space) E.Play.Toggle(); }; full.MouseDoubleClick += (_, _) => full.Close(); full.Closed += (_, _) => full = null; full.Show();
    }
    void PlayFailed(Track t, string why) => Notice(Lang.F("Cannot play \"{0}\"", t.Title));

    // ---- menus, windows ----
    void UserMenu(object s, RoutedEventArgs e) => U.Menu(UserBtn, new object[] { U.Mi(Lang.T("Online"), E.Mesh.Connect, true, E.Mesh.Online), U.Mi(Lang.T("Offline"), E.Mesh.Disconnect, true, !E.Mesh.Online), new Separator(), U.Mi(Lang.T("Change user name..."), () => Register(null, null)) });
    void Register(object s, RoutedEventArgs e) { new RegisterWindow { Owner = this }.ShowDialog(); Beat(); }
    void MainMenu(object s, RoutedEventArgs e) => U.Menu(MenuBtn, new object[]
    {
        U.Mi(Lang.T("File"), null, true, false, U.Mi(Lang.T("Add music folder..."), AddFolder), U.Mi(Lang.T("New playlist..."), NewPlaylist), U.Mi(Lang.T("Export playlist..."), ExportPlaylist, libPlaylist != null), U.Mi(Lang.T("Rescan library"), () => _ = E.Lib.Refresh())), U.Mi(Lang.T("View"), null, true, false, U.Mi(Lang.T("Home"), () => OpenTab("home")), U.Mi(Lang.T("Library"), () => OpenTab("library")), U.Mi(Lang.T("DJ"), () => OpenTab("dj")), U.Mi(Lang.T("People"), () => OpenTab("people")), U.Mi(Lang.T("Discover"), () => OpenTab("discover")), U.Mi(Lang.T("Downloads"), Downloads), U.Mi(Lang.T("Mini mode"), Mini)),
        U.Mi(Lang.T("Playback"), null, true, false, U.Mi(Lang.T("Play / Pause"), () => PlayClick(null, null)), U.Mi(Lang.T("Next"), () => E.Play.Next()), U.Mi(Lang.T("Previous"), E.Play.Prev), U.Mi(Lang.T("Stop"), E.Play.Stop), U.Mi(Lang.T("Shuffle"), () => ShuffleClick(null, null), true, E.Set.Shuffle), U.Mi(Lang.T("Repeat"), () => RepeatClick(null, null), true, E.Set.Repeat)),
        U.Mi(Lang.T("Community"), null, true, false, U.Mi(Lang.T("Chat"), () => OpenChat()), U.Mi(Lang.T("Add a Friend"), () => new FriendWindow { Owner = this }.ShowDialog())), U.Mi(Lang.T("Language"), null, true, false, U.Mi("English", () => Speak("en"), true, !Lang.Hebrew), U.Mi("עברית", () => Speak("he"), true, Lang.Hebrew)), U.Mi(Lang.T("Preferences..."), () => Preferences()), new Separator(), U.Mi(Lang.T("About iMesh"), () => Preferences("About")), U.Mi(Lang.T("Exit"), Exit),
    });
    void Speak(string l) { if (E.Set.Language == l) return; E.Set.Language = l; E.Set.Save(); Lang.Set(l); Rebuild = true; Dispatcher.BeginInvoke(Exit); }
    public void Preferences(string page = "General") { var before = E.Set.Language; new PrefsWindow(page) { Owner = this }.ShowDialog(); Skin.Apply(E.Set.Skin); var l = E.Set.Language; _ = E.Lib.Refresh(); if (l != before) { E.Set.Language = before; Speak(l); } }
    void TrayMenu() { Activate(); var c = new ContextMenu { FlowDirection = Lang.Flow, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint }; foreach (var i in new object[] { U.Mi(Lang.T("Open iMesh"), Restore), new Separator(), U.Mi(Lang.T("Play / Pause"), () => PlayClick(null, null)), U.Mi(Lang.T("Next"), () => E.Play.Next()), new Separator(), U.Mi(Lang.T("Exit"), Exit) }) c.Items.Add(i); c.IsOpen = true; if (PresentationSource.FromVisual(c) is HwndSource h) SetForegroundWindow(h.Handle); }
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
    void DownloadsClick(object s, RoutedEventArgs e) => Downloads(); public void Downloads() { if (downWin == null) { downWin = new(this); if (IsVisible) downWin.Owner = this; downWin.Closed += (_, _) => downWin = null; downWin.Show(); } downWin.Activate(); }
    public ChatWindow OpenChat() { var c = chats.FirstOrDefault(); if (c == null) { c = new ChatWindow(); if (IsVisible) c.Owner = this; chats.Add(c); c.Closed += (_, _) => chats.Remove(c); c.Show(); } c.Activate(); return c; }
    void GotChat(ChatLine m) => Ui(() => { bool isNew = chats.Count == 0; OpenChat().Line(m); if (!IsVisible && E.Set.AlertTray) tray.ShowBalloonTip(4000, "iMesh - " + m.Nick, m.Text, System.Windows.Forms.ToolTipIcon.Info); });
    void Finished(Download d) => Ui(() =>
    {
        var text = Lang.F("Download complete: {0}", d.Info.Title.Length > 0 ? d.Info.Title : d.Info.Name); if (E.Set.AlertMessage) Notice(text); if (E.Set.AlertSound) System.Media.SystemSounds.Asterisk.Play(); if (E.Set.AlertTray && !IsActive && tray.Visible) tray.ShowBalloonTip(4000, "iMesh", text, System.Windows.Forms.ToolTipIcon.Info);
        if (E.Set.PlayWhenDone && Kind.Of(d.Final) == "Music") { var t = new Track { Path = d.Final, Sha1 = d.Info.Sha1, Title = d.Info.Title, Artist = d.Info.Author, Album = d.Info.Album, Length = d.Info.Length }; if (E.Play.Playing) E.Play.Queue.Add(t); else E.Play.Start(t); }
    });
    void AddFolder() { var d = new Microsoft.Win32.OpenFolderDialog(); if (d.ShowDialog(this) == true) ShareFolder(this, d.FolderName); }
    /// <summary>Adds a folder to the library after making clear that a library is a shared one.</summary>
    public static bool ShareFolder(Window o, string p)
    {
        p = Path.GetFullPath(p).TrimEnd('\\'); if (!Guard.MayShare(p)) { AskWindow.Tell(o, Lang.T("This folder holds private or system files and cannot be shared.")); return false; } if (E.Set.Shared.Contains(p, StringComparer.OrdinalIgnoreCase)) return false;
        if (!AskWindow.Confirm(o, Lang.F("Add \"{0}\" to your library?\nThe music and videos in it will also be visible to everyone who is connected to you.", p))) return false; E.Set.Shared.Add(p); E.Set.Save(); _ = E.Lib.Refresh(); return true;
    }
    void Dropped(object s, DragEventArgs e) { if (e.Data.GetData(DataFormats.FileDrop) is not string[] f) return; var l = f.Where(x => File.Exists(x) && Kind.Media(x)).Select(x => E.Lib.ByPath(x) is { } lf ? Track.Of(lf) : new Track { Path = x, Title = Path.GetFileNameWithoutExtension(x) }).ToList(); if (l.Count > 0) PlayTracks(l, l[0]); foreach (var d in f.Where(Directory.Exists)) Dispatcher.BeginInvoke(() => ShareFolder(this, d)); }

    // ---- window ----
    void MinClick(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized; void MaxClick(object s, RoutedEventArgs e) { if (mini) Mini(); WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; } void CloseClick(object s, RoutedEventArgs e) => Close(); void MiniClick(object s, RoutedEventArgs e) => Mini();
    void Mini()
    {
        if (!mini) { if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal; fullHeight = Height; fullWidth = Width; mini = true; Topmost = true; Height = 85; Width = 760; } else { mini = false; Topmost = false; Width = fullWidth; Height = fullHeight; }
        TubePlace(); foreach (int i in new[] { 1, 2, 3 }) Root.RowDefinitions[i].Height = mini ? new(0) : i == 1 ? new(33) : i == 2 ? new(1, GridUnitType.Star) : new(35);
    }
    void Keys(object s, KeyEventArgs e)
    {
        bool text = Keyboard.FocusedElement is TextBox or PasswordBox; bool ctl = (Keyboard.Modifiers & ModifierKeys.Control) != 0; if (e.Key == Key.Space && !text) E.Play.Toggle(); else if (e.Key == Key.F && ctl || e.Key == Key.F3) { Query.Focus(); Query.SelectAll(); } else if (e.Key == Key.J && ctl) Downloads(); else if (e.Key == Key.M && ctl) Mini(); else if (e.Key == Key.W && ctl && cur.Search != null) CloseTab(cur); else if (ctl && e.Key >= Key.D1 && e.Key <= Key.D5) Select(tabs[e.Key - Key.D1]); else if (e.Key == Key.F1) Preferences("About"); else if (e.Key == Key.Escape && VideoPane.Visibility == Visibility.Visible) HideVideo(); else return; e.Handled = true;
    }
    public void Notice(string t) { note = t; noteUntil = Environment.TickCount64 + 6000; Promo.Text = t; Promo.TextDecorations = null; }
    void PromoClick(object s, MouseButtonEventArgs e) { switch (promo % 4) { case 0: new FriendWindow { Owner = this }.ShowDialog(); break; case 1: Preferences("Library & Downloads"); break; case 2: OpenTab("people"); break; default: OpenTab("discover"); break; } }
    void Beat()
    {
        if (++beat % 120 == 0) _ = E.Lib.Refresh(); var p = E.Play; if (!Seek.Dragging) Seek.Value = p.Length > 0 ? Math.Clamp(p.Pos / p.Length, 0, 1) : 0; TimeNow.Text = p.Current == null ? "" : p.Pos < 1 ? "0:00" : Fmt.Len(p.Pos); TimeAll.Text = p.Current == null ? "" : Fmt.Len(p.Length);
        UserName.Text = E.Set.Nick.Length > 0 ? E.Set.Nick + (E.Mesh.Online ? "" : $" ({Lang.T("Offline")})") : Lang.T("Guest"); RegBtn.Visibility = E.Set.Nick.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Led.Background = Skin.B(E.Mesh.Online ? 0x8cf26au : 0xb0b0b0u);
        if (note != null && Environment.TickCount64 > noteUntil) { note = null; beat = beat / 24 * 24; } if (note == null && beat % 24 == 0) { promo++; Promo.Text = Lang.T(Promos[promo % 4]); Promo.TextDecorations = TextDecorations.Underline; }
        int run = E.Tr.All.Count(d => d.Status is "Running" or "Connecting" or "Verifying" or "Pending"); DownText.Text = Lang.T("Downloads") + (run > 0 ? $" ({run})" : ""); if (queueSum != null && side == "playing") { double sec = p.Queue.Sum(t => t.Length); queueSum.Text = $"{(sec >= 3600 ? Lang.F("{0}hrs {1}min", (int)sec / 3600, (int)sec / 60 % 60) : Lang.F("{0}min {1}sec", (int)sec / 60, (int)sec % 60))} ({Lang.F("{0} items", p.Queue.Count)})"; }
        if (beat % 6 == 0 && side == "friends") FillSide(); if (IsVisible && WindowState != WindowState.Minimized) Refresh();
    }
    void Refresh() { if (cur == null) return; cur.Search?.Update(); if (cur.Id == "library" && libDirty) FillLibrary(); if (cur.Id == "people" && beat % 4 == 0) FillPeople(); if (cur.Id == "home") FillHome(); }
    void LibChanged() => Ui(() => { libDirty = true; });
    public void Restore() { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }
    public void Exit() { exiting = true; Close(); }
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e); if (!exiting && tray.Visible) { e.Cancel = true; Hide(); if (!E.Set.TrayTold) { E.Set.TrayTold = true; E.Set.Save(); tray.ShowBalloonTip(4000, "iMesh", Lang.T("iMesh keeps running here. Right-click to exit."), System.Windows.Forms.ToolTipIcon.Info); } return; }
        if (mini) Mini(); if (WindowState == WindowState.Normal && !double.IsNaN(Left) && !double.IsNaN(Top)) E.Set.Window = new[] { Left, Top, Width, Height }; E.Set.Save(); tick.Stop(); E.Play.Tube = null; Tube.Kill(); E.Play.Changed -= Sync; E.Play.Failed -= PlayFailed; E.Play.Drained -= DjMore; E.Lib.Changed -= LibChanged; E.Tr.Finished -= Finished; E.Mesh.Chat -= GotChat; tray.Visible = false; tray.Dispose(); downWin?.Close(); foreach (var c in chats.ToList()) c.Close();
    }
}

public static class Guard
{
    /// <summary>Whole drives, Windows, programs and the bare user profile are never shareable: that is how private files leaked in the P2P days.</summary>
    public static bool MayShare(string p)
    {
        p = Path.GetFullPath(p).TrimEnd('\\'); if (p.Length <= 3) return false; string G(Environment.SpecialFolder f) => Environment.GetFolderPath(f); bool In(string a, string b) => b.Length > 0 && (a + "\\").StartsWith(b.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        foreach (var f in new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData }) if (In(p, G(f)) || In(G(f), p)) return false; return !In(G(Environment.SpecialFolder.UserProfile), p);
    }
}
