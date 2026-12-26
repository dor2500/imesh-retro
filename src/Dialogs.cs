using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace IMesh;

/// <summary>Dialog frame of iMesh 12: coloured caption with diagonal sheen, white body, thin coloured edge.</summary>
public class Dlg : Window
{
    protected readonly ContentControl Body = new() { Focusable = false };
    public Dlg(string title, double w, double h)
    {
        Title = title; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; UseLayoutRounding = true; FontFamily = U.Tahoma; FontSize = 12; FlowDirection = Lang.Flow; WindowStartupLocation = WindowStartupLocation.CenterOwner; Width = w; if (h > 0) Height = h; else SizeToContent = SizeToContent.Height; Background = Brushes.White;
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 30, GlassFrameThickness = new(0, 0, 0, 1), ResizeBorderThickness = new(0), CornerRadius = new(0) });
        var g = new Grid(); g.RowDefinitions.Add(new() { Height = new(31) }); g.RowDefinitions.Add(new() { Height = h > 0 ? new(1, GridUnitType.Star) : GridLength.Auto }); g.RowDefinitions.Add(new() { Height = new(4) }); var head = new Border(); head.SetResourceReference(Border.BackgroundProperty, "Head"); var sheen = new Canvas { ClipToBounds = true }; for (int i = 0; i < 5; i++) sheen.Children.Add(new System.Windows.Shapes.Polygon { Points = new() { new(180 + i * 62, 31), new(212 + i * 62, 0), new(240 + i * 62, 0), new(208 + i * 62, 31) }, Fill = Brushes.White, Opacity = .05 }); head.Child = new Grid { Children = { sheen, U.Text(title, 12.6, 0xffffff, true).M(10, 0, 40) } };
        var x = new Button { Style = (Style)Application.Current.FindResource("Flat"), Width = 28, HorizontalAlignment = HorizontalAlignment.Right, Content = new Ico { Kind = "close", Fill = Brushes.White, Width = 9, Height = 9 } }; x.Click += (_, _) => Close(); g.Children.Add(head); g.Children.Add(x); g.Children.Add(Body.At(1)); var foot = new Border(); foot.SetResourceReference(Border.BackgroundProperty, "Head"); g.Children.Add(foot.At(2)); var edge = new Border { BorderThickness = new(1, 0, 1, 0), Child = g }; edge.SetResourceReference(Border.BorderBrushProperty, "HeadLine"); Content = edge; PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
    }
    protected override void OnSourceInitialized(EventArgs e) { base.OnSourceInitialized(e); int one = 1; DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref one, 4); if (Owner == null) { WindowStartupLocation = WindowStartupLocation.CenterScreen; } }
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
    /// <summary>ShowDialog that also works before the main window exists.</summary>
    protected void Ok() { try { DialogResult = true; } catch (InvalidOperationException) { Close(); } }
    protected static TextBlock Wrap(string t, uint c = 0x333333) => new() { Text = t, TextWrapping = TextWrapping.Wrap, Foreground = Skin.B(c), LineHeight = 17 };
    protected static StackPanel Buttons(params Button[] b) { var r = U.Row(b); foreach (var x in b.Skip(1)) x.Margin = new(6, 0, 0, 0); foreach (var x in b) x.MinWidth = 80; r.HorizontalAlignment = HorizontalAlignment.Right; return r; }
}

public sealed class AskWindow : Dlg
{
    TextBox t; AskWindow(string title, string text, double w) : base(title, w, 0) { }
    static bool? Run(Window o, string title, string text, string value, bool ask, out string res)
    {
        var d = new AskWindow(title, text, 400) { Owner = o is { IsVisible: true } ? o : null }; var ok = U.Btn(Lang.T(value == null && ask ? "Yes" : "OK"), d.Ok); ok.IsDefault = true; var p = new StackPanel { Margin = new(18, 16, 18, 14) }; p.Children.Add(Wrap(text)); if (value != null) { d.t = new TextBox { Text = value, Margin = new(0, 8, 0, 0), MaxLength = 80 }; p.Children.Add(d.t); d.Loaded += (_, _) => { d.t.Focus(); d.t.SelectAll(); }; } p.Children.Add((ask ? Buttons(ok, U.Btn(Lang.T(value == null ? "No" : "Cancel"), d.Close)) : Buttons(ok)).M(0, 18)); d.Body.Content = p; var r = d.ShowDialog(); res = d.t?.Text.Trim(); return r;
    }
    public static bool Confirm(Window o, string text) => Run(o, "iMesh", text, null, true, out _) == true; public static void Tell(Window o, string text) => Run(o, "iMesh", text, null, false, out _);
    public static string Ask(Window o, string title, string label, string value) => Run(o, Lang.T(title), Lang.T(label), value, true, out var r) == true && r.Length > 0 ? Wire.Cut(r, 80) : null;
}

public sealed class RegisterWindow : Dlg
{
    public RegisterWindow() : base(Lang.T("Register new user"), 420, 0)
    {
        var name = new TextBox { Text = E.Set.Nick, MaxLength = 24, Width = 220 }; var err = U.Text("", 12, 0xc03020); var go = U.Btn(Lang.T("Register"), () => { var n = Wire.Cut(name.Text, 24); if (n.Length < 2) { err.Text = Lang.T("Please choose a name of at least two letters."); return; } E.Set.Nick = n; E.Set.Save(); Ok(); }); go.IsDefault = true;
        Body.Content = U.Col(U.Row(new Bug { Width = 46, Height = 46 }, U.Text(Lang.T("Choose your iMesh name"), 15, 0x333333, false, U.Verdana).M(12)), Wrap(Lang.T("This is the name other users see. There is no server any more, so no password or e-mail is needed.")).M(0, 12), U.Row(U.Text(Lang.T("User name:"), 12), name.M(10)).M(0, 14), err.M(0, 6), Buttons(go, U.Btn(Lang.T("Cancel"), Close)).M(0, 10)).M(20, 16, 20, 14); Loaded += (_, _) => { name.Focus(); name.SelectAll(); };
    }
}

public sealed class FriendWindow : Dlg
{
    public FriendWindow() : base(Lang.T("Add a Friend"), 470, 0)
    {
        var mine = new TextBox { IsReadOnly = true, Text = $"imesh:{Mesh.LocalIp()}:{E.Mesh.Port}", Width = 300, FlowDirection = FlowDirection.LeftToRight }; var state = U.Text("", 12, 0x2c7a2c); var note = Wrap(Lang.T(E.Set.Upnp ? "Checking your Internet address..." : "This address works inside your network or VPN. For friends over the Internet turn on UPnP in Preferences, Connections."), 0x888888); var addr = new TextBox { Width = 300, Tag = "192.168.1.20:41863", FlowDirection = FlowDirection.LeftToRight }; var list = new StackPanel();
        void Fill() { list.Children.Clear(); foreach (var f in E.Set.Friends.ToList()) { var p = E.Mesh.Peers.Values.FirstOrDefault(x => x.At.ToString() == f); list.Children.Add(U.Row(new Ico { Kind = "person", Fill = Skin.B(p != null ? 0x6fae5fu : 0xbbbbbbu) }, U.Text(p != null ? $"{p.Nick}  ({f})" : f, 12).M(8, 0, 12), U.Link(Lang.T("Remove"), () => { E.Set.Friends.Remove(f); E.Set.Save(); Fill(); })).M(0, 4)); } }
        async void Add() { var t = addr.Text.Trim(); if (t.Length == 0) return; state.Text = Lang.T("Connecting..."); var ep = await Task.Run(() => Mesh.Parse(t)); if (ep == null) { state.Text = Lang.T("That is not a valid address."); return; } var k = ep.ToString(); if (!E.Set.Friends.Contains(k)) { E.Set.Friends.Add(k); E.Set.Save(); } bool ok = await E.Mesh.Hello(ep, true); state.Text = Lang.T(ok ? "Connected!" : "Saved. No answer yet; iMesh will keep trying."); addr.Text = ""; Fill(); }
        addr.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Add(); } }; var add = U.Btn(Lang.T("Add"), Add, 80).M(8);
        Body.Content = U.Col(U.Text(Lang.T("Your address"), 13, 0x444444, true), Wrap(Lang.T("People on this network find each other by themselves. Anyone else needs your address:")).M(0, 5, 0, 7), U.Row(mine, U.Btn(Lang.T("Copy"), () => { try { Clipboard.SetText(mine.Text); state.Text = Lang.T("Copied."); } catch (COMException) { } }, 80).M(8)), note.M(0, 6), U.Text(Lang.T("Friend's address"), 13, 0x444444, true).M(0, 18, 0, 6), U.Row(addr, add), state.M(0, 6), list, Buttons(U.Btn(Lang.T("Close"), Close)).M(0, 12)).M(20, 16, 20, 14); Fill(); Loaded += (_, _) => addr.Focus();
        if (E.Set.Upnp) Task.Run(async () => { var ip = await Upnp.ExternalIp(); Dispatcher.BeginInvoke(() => { if (ip != null) { mine.Text = $"imesh:{ip}:{E.Mesh.Port}"; note.Text = Lang.T("This is your Internet address, opened through UPnP."); } else note.Text = Lang.T("The router did not answer: ") + Upnp.Error; }); });
    }
}

public sealed class InfoWindow : Dlg
{
    public InfoWindow(LibFile f) : base(Lang.T("Track information"), 470, 0)
    {
        var g = new Grid { Margin = new(20, 16, 20, 14) }; g.ColumnDefinitions.Add(new() { Width = new(96) }); g.ColumnDefinitions.Add(new()); var box = new List<TextBox>(); int r = 0; void Row(string l, FrameworkElement e) { g.RowDefinitions.Add(new() { Height = GridLength.Auto }); g.Children.Add(U.Text(Lang.T(l), 12, 0x555555).At(r)); e.Margin = new(0, 0, 0, 8); g.Children.Add(e.At(r++, 1)); }
        foreach (var (l, v) in new[] { ("Title:", f.Title), ("Artist:", f.Author), ("Album:", f.Album), ("Genre:", f.Category), ("Year:", f.Year > 0 ? f.Year.ToString() : ""), ("Comment:", f.Desc) }) { var t = new TextBox { Text = v }; box.Add(t); Row(l, t); } Row("File:", new TextBox { Text = f.Path, IsReadOnly = true, Background = Skin.B(0xf4f4f4), FlowDirection = FlowDirection.LeftToRight }); Row("Details:", U.Text($"{Fmt.Size(f.Size)}   {Fmt.Len(f.Length)}   {(f.Bitrate > 0 ? f.Bitrate + " kbps" : "")}", 12)); var err = Wrap("", 0xc03020); Row("", err);
        var ok = U.Btn(Lang.T("OK"), () => { f.Title = box[0].Text.Trim(); f.Author = box[1].Text.Trim(); f.Album = box[2].Text.Trim(); f.Category = box[3].Text.Trim(); int.TryParse(box[4].Text, out int y); f.Year = Math.Clamp(y, 0, 9999); f.Desc = box[5].Text.Trim(); var e = E.Lib.Write(f); if (e != null) { err.Text = Lang.T("The details could not be written into the file:") + " " + e; return; } Ok(); }); ok.IsDefault = true; Row("", Buttons(ok, U.Btn(Lang.T("Cancel"), Close))); Body.Content = g;
    }
}

public class DownRow : System.ComponentModel.INotifyPropertyChanged
{
    public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged; public Download D; public Upload Up; string last; public bool Broken => D?.Status == "Failed" || Up?.Status == "Cancelled"; public string Icon => D != null && Kind.Of(D.Info.Name) == "Video" ? "monitor" : "note";
    public string Title => D != null ? (D.Info.Author.Length > 0 ? D.Info.Author + " - " : "") + (D.Info.Title.Length > 0 ? D.Info.Title : D.Info.Name) : Up.File; public string User => Up?.User; public double Done => D != null ? D.Progress : Up.Size > 0 ? Math.Min(1, Up.Sent / (double)Up.Size) : 0; public string Size => Fmt.Size(D?.Info.Size ?? Up.Size);
    public string Status => D != null ? Lang.T(D.Status) + (D.Error.Length > 0 && D.Status == "Failed" ? ": " + Lang.T(D.Error) : "") : Lang.T(Up.Status == "Running" && Up.Live == 0 && Environment.TickCount64 - Up.Last > 8000 ? "Waiting" : Up.Status); public string Speed => D is { Speed: > 50 } ? $"{D.Speed / 1024:0} KB/s" : ""; public string Left => D is { Status: "Running", Speed: > 200 } ? Fmt.Len(Math.Max(1, (D.Info.Size - D.Got) / D.Speed)) : ""; public string Sources => D == null ? "" : string.Join(", ", D.Sources.Select(s => s.Nick).Distinct());
    public void Tick() { var k = $"{Done:0.000}{Status}{Speed}{Sources}"; if (k == last) return; last = k; PropertyChanged?.Invoke(this, new("")); }
}

public sealed class DownloadsWindow : Dlg
{
    readonly ListView downs, ups; readonly ObservableCollection<DownRow> dr = new(), ur = new(); readonly System.Windows.Threading.DispatcherTimer t = new() { Interval = TimeSpan.FromMilliseconds(500) }; readonly Button pause, resume, cancel, fast, clear; readonly TextBlock sum; bool showUps; readonly MainWindow main;
    public DownloadsWindow(MainWindow m) : base(Lang.T("Downloads"), 760, 420)
    {
        main = m; var g = new Grid(); g.RowDefinitions.Add(new() { Height = new(40) }); g.RowDefinitions.Add(new()); g.RowDefinitions.Add(new() { Height = new(42) });
        ListView L(ObservableCollection<DownRow> src, params (string, double, string, string)[] cols) { var v = new ListView { Style = (Style)FindResource("ListStyle"), ItemsSource = src }; var gv = new GridView { ColumnHeaderContainerStyle = (Style)FindResource("ColHead") }; foreach (var (h, w, p, tpl) in cols) { var c = new GridViewColumn { Header = h == null ? null : Lang.T(h), Width = w }; if (tpl != null) c.CellTemplate = (DataTemplate)FindResource(tpl); else { var f = new FrameworkElementFactory(typeof(TextBlock)); f.SetBinding(TextBlock.TextProperty, new Binding(p) { Converter = new BidiConverter() }); f.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis); f.SetValue(MarginProperty, new Thickness(2, 0, 0, 0)); c.CellTemplate = new DataTemplate { VisualTree = f }; } gv.Columns.Add(c); } v.View = gv; return v; }
        downs = L(dr, (null, 24, null, "CIcon"), ("Track Title", 222, "Title", null), ("Progress", 110, null, "CProgress"), ("Size", 70, "Size", null), ("Status", 100, "Status", null), ("Speed", 72, "Speed", null), ("Time Left", 72, "Left", null), ("Source", 80, "Sources", null)); ups = L(ur, (null, 24, null, "CIcon"), ("Track Title", 330, "Title", null), ("User", 140, "User", null), ("Progress", 110, null, "CProgress"), ("Size", 70, "Size", null), ("Status", 78, "Status", null)); ups.Visibility = Visibility.Collapsed;
        pause = U.Btn(Lang.T("Pause"), () => Each(E.Tr.Pause)); resume = U.Btn(Lang.T("Resume"), () => Each(E.Tr.Resume)); cancel = U.Btn(Lang.T("Cancel"), Cancel); fast = U.Btn(Lang.T("Accelerate"), () => Each(E.Tr.Accelerate)); clear = U.Btn(Lang.T("Clear finished"), () => { if (showUps) lock (E.Mesh.Uploads) E.Mesh.Uploads.RemoveAll(u => u.Live == 0); else E.Tr.Clean(); Tick(); });
        var a = new RadioButton { Style = (Style)FindResource("Tog"), Content = Lang.T("Downloads"), Width = 104, Height = 24, IsChecked = true, GroupName = "du" }; var b = new RadioButton { Style = (Style)FindResource("Tog"), Content = Lang.T("Uploads"), Width = 104, Height = 24, GroupName = "du" }; a.Checked += (_, _) => Show(false); b.Checked += (_, _) => Show(true); var bar = U.Row(pause, resume.M(5), cancel.M(5), fast.M(5), clear.M(5)); bar.HorizontalAlignment = HorizontalAlignment.Right; bar.Margin = new(0, 0, 10, 0); g.Children.Add(U.Row(a, b).M(10)); g.Children.Add(bar);
        var hold = new Border { BorderBrush = Skin.B(0xc9c9c9), BorderThickness = new(0, 1, 0, 1), Child = new Grid { Children = { downs, ups } } }; g.Children.Add(hold.At(1)); sum = U.Text("", 12, 0x666666); g.Children.Add(sum.M(12).At(2)); g.Children.Add(Buttons(U.Btn(Lang.T("Open folder"), () => { Directory.CreateDirectory(E.Set.Downloads); MainWindow.Shell(E.Set.Downloads); }), U.Btn(Lang.T("Close"), Close)).M(0, 0, 10).At(2)); Body.Content = g;
        downs.MouseDoubleClick += (_, _) => Play(); downs.SelectionChanged += (_, _) => Tick(); ups.SelectionChanged += (_, _) => Tick(); downs.KeyDown += (_, e) => { if (e.Key == Key.Delete) Cancel(); }; downs.MouseRightButtonUp += (_, _) => { if (Sel.Count > 0) U.Menu(downs, new object[] { U.Mi(Lang.T("Play"), Play, Sel[0].Status == "Completed"), new Separator(), U.Mi(Lang.T("Pause"), () => Each(E.Tr.Pause)), U.Mi(Lang.T("Resume"), () => Each(E.Tr.Resume)), U.Mi(Lang.T("Cancel"), Cancel), U.Mi(Lang.T("Accelerate"), () => Each(E.Tr.Accelerate)), new Separator(), U.Mi(Lang.T("Show in folder"), () => MainWindow.Reveal(Sel[0].Final), Sel[0].Status == "Completed") }, false); };
        t.Tick += (_, _) => Tick(); t.Start(); Closed += (_, _) => t.Stop(); Tick();
    }
    void Show(bool u) { showUps = u; downs.Visibility = u ? Visibility.Collapsed : Visibility.Visible; ups.Visibility = u ? Visibility.Visible : Visibility.Collapsed; Tick(); }
    List<Download> Sel => downs.SelectedItems.OfType<DownRow>().Select(r => r.D).ToList(); void Each(Action<Download> a) { foreach (var d in Sel) a(d); Tick(); }
    void Cancel() { if (showUps) { foreach (var r in ups.SelectedItems.OfType<DownRow>()) { r.Up.Cts.Cancel(); r.Up.Status = "Cancelled"; } Tick(); return; } var l = Sel; if (l.Any(d => d.Status != "Completed") && !AskWindow.Confirm(this, Lang.F("Cancel {0} downloads?", l.Count))) return; Each(E.Tr.Cancel); }
    void Play() { if (Sel.FirstOrDefault() is { Status: "Completed" } d) { var t = E.Lib.ByPath(d.Final) is { } f ? Track.Of(f) : new Track { Path = d.Final, Title = d.Info.Title, Artist = d.Info.Author, Sha1 = d.Info.Sha1, Length = d.Info.Length }; main.PlayTracks(new[] { t }, t); } }
    public void Tick()
    {
        void Fit<T>(ObservableCollection<DownRow> o, List<T> l, Func<DownRow, T> of, Func<T, DownRow> make) where T : class { for (int i = o.Count - 1; i >= 0; i--) if (!l.Contains(of(o[i]))) o.RemoveAt(i); foreach (var x in l) if (!o.Any(r => of(r) == x)) o.Add(make(x)); foreach (var r in o) r.Tick(); } Fit(dr, E.Tr.All, r => r.D, x => new DownRow { D = x }); List<Upload> u; lock (E.Mesh.Uploads) u = E.Mesh.Uploads.ToList(); Fit(ur, u, r => r.Up, x => new DownRow { Up = x });
        var s = Sel; pause.IsEnabled = !showUps && s.Any(d => d.Status is "Running" or "Connecting" or "Pending" or "Queued"); resume.IsEnabled = !showUps && s.Any(d => d.Status is "Paused" or "Failed" or "Queued"); fast.IsEnabled = !showUps && s.Any(d => d.Active); cancel.IsEnabled = showUps ? ups.SelectedItems.Count > 0 : s.Count > 0; clear.IsEnabled = showUps ? ur.Any(r => r.Up.Live == 0) : dr.Any(r => r.D.Status == "Completed"); int run = dr.Count(r => r.D.Status is "Running" or "Connecting"); sum.Text = dr.Count == 0 && !showUps ? Lang.T("No downloads yet.") : ur.Count == 0 && showUps ? Lang.T("Nobody is downloading from you right now.") : showUps ? Lang.F("Uploaded: {0}", Fmt.Size(E.Mesh.TotalUp)) : Lang.F("{0} active, {1:0.0} KB/s", run, E.Tr.Rate / 1024);
    }
}

public sealed class ChatWindow : Dlg
{
    readonly StackPanel log = new() { Margin = new(8) }; readonly ScrollViewer sv; readonly TextBox entry; readonly TextBlock who;
    public ChatWindow() : base(Lang.T("iMesh Chat"), 480, 380)
    {
        ShowInTaskbar = true; var g = new Grid(); g.ColumnDefinitions.Add(new()); g.ColumnDefinitions.Add(new() { Width = new(112) }); g.RowDefinitions.Add(new()); g.RowDefinitions.Add(new() { Height = new(56) }); sv = new ScrollViewer { Content = log, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; g.Children.Add(new Border { Margin = new(8, 8, 0, 6), BorderBrush = Skin.B(0xb5b5b5), BorderThickness = new(1), Background = Brushes.White, Child = sv }); entry = new TextBox { Height = 42, MaxLength = 500 }; entry.KeyDown += (_, e) => { if (e.Key == Key.Enter) Send(); }; g.Children.Add(entry.M(8, 0, 0, 10).At(1));
        var send = U.Btn(Lang.T("Send"), Send, 76); send.Height = 34; send.Foreground = Brushes.White; send.FontWeight = FontWeights.Bold; send.Background = new LinearGradientBrush(Skin.C(0x7ed56a), Skin.C(0x36a11f), 90); send.BorderBrush = Skin.B(0x2f8a1b); g.Children.Add(send.At(1, 1)); who = U.Text("", 11.4, 0x444444); who.TextWrapping = TextWrapping.Wrap; g.Children.Add(U.Col(new Border { Width = 76, Height = 76, Background = Skin.B(0xe4e9ee), Child = new Ico { Kind = "people", Fill = Skin.B(0xb4bfca), Width = 54, Height = 54 } }, who.M(4, 8)).M(0, 10).At(0, 1)); Body.Content = g; Loaded += (_, _) => entry.Focus(); People();
    }
    void People() => who.Text = E.Mesh.Peers.IsEmpty ? Lang.T("Nobody else is online yet.") : string.Join("\n", E.Mesh.Peers.Values.Select(p => p.Nick).Take(10));
    void Send() { var t = entry.Text.Trim(); if (t.Length == 0) return; E.Mesh.Say("Lobby", t); Add(E.Set.Nick.Length > 0 ? E.Set.Nick : Lang.T("Guest"), t, 0x1a5c97); entry.Text = ""; People(); }
    public void Line(ChatLine m) { Add(m.Nick, m.Text, 0xc03a6a); People(); }
    void Add(string n, string t, uint c) { var b = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 0, 5) }; b.Inlines.Add(new System.Windows.Documents.Run(n + ": ") { Foreground = Skin.B(c), FontWeight = FontWeights.Bold }); b.Inlines.Add(new System.Windows.Documents.Run(t)); if (Lang.IsRtl(t)) b.FlowDirection = FlowDirection.RightToLeft; log.Children.Add(b); if (log.Children.Count > 400) log.Children.RemoveAt(0); sv.ScrollToEnd(); }
}

public sealed class PrefsWindow : Dlg
{
    static readonly string[] pages = { "General", "Library & Downloads", "Audio & Video", "Alerts", "Parental Control", "Connections", "Privacy", "About" }; readonly StackPanel nav = new() { Margin = new(0, 12, 0, 0) }, page = new() { Margin = new(22, 18, 22, 10) }; readonly Settings d; bool unlocked; string cur;
    public PrefsWindow(string first) : base(Lang.T("iMesh Preferences"), 642, 498)
    {
        d = System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(E.Set)); unlocked = d.PassHash.Length == 0; var g = new Grid(); g.ColumnDefinitions.Add(new() { Width = new(198) }); g.ColumnDefinitions.Add(new()); g.RowDefinitions.Add(new()); g.RowDefinitions.Add(new() { Height = new(61) }); var left = new Border { Child = nav }; left.SetResourceReference(Border.BackgroundProperty, "NavBg"); g.Children.Add(left); g.Children.Add(new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }.At(0, 1));
        var ok = U.Btn(Lang.T("OK"), () => { if (Apply()) Ok(); }); ok.IsDefault = true; g.Children.Add(new Border { BorderBrush = Skin.B(0xdcdcdc), BorderThickness = new(0, 1, 0, 0) }.At(1, 0, 2)); g.Children.Add(U.Link(Lang.T("Restore default settings"), Defaults, 11.4, 0x999999).M(14, 0, 200).At(1, 0, 2)); var b = Buttons(ok, U.Btn(Lang.T("Apply"), () => Apply()), U.Btn(Lang.T("Cancel"), Close)); foreach (Button x in b.Children) x.Height = 27; g.Children.Add(b.M(0, 0, 12).At(1, 0, 2)); Body.Content = g; Show(pages.Contains(first) ? first : "General");
    }
    T P<T>(T e, double top = 0) where T : FrameworkElement { e.Margin = new(e.Margin.Left, top, 0, 0); page.Children.Add(e); return e; }
    CheckBox Tick(string t, bool v, Action<bool> set, double top = 9) { var c = new CheckBox { Content = new TextBlock { Text = Lang.T(t), TextWrapping = TextWrapping.Wrap }, IsChecked = v, VerticalContentAlignment = VerticalAlignment.Center }; c.Click += (_, _) => set(c.IsChecked == true); return P(c, top); }
    void Dots() => P(new System.Windows.Shapes.Line { X2 = 392, Stroke = Skin.B(0x9a9a9a), StrokeDashArray = new() { 1, 2 }, StrokeThickness = 1 }, 13); void Label(string t, double top = 13) => P(U.Text(Lang.T(t), 12, 0x222222), top);
    ComboBox Pick(string label, string[] names, int i, Action<int> set, double w = 150) { var c = new ComboBox { ItemsSource = names, SelectedIndex = i, Width = w }; c.SelectionChanged += (_, _) => set(c.SelectedIndex); var l = U.Text(Lang.T(label), 12, 0x222222); l.Width = 200; P(U.Row(l, c), 10); return c; }
    TextBox Field(string label, string v, Action<string> set, double w = 150) { var t = new TextBox { Text = v, Width = w }; t.TextChanged += (_, _) => set(t.Text.Trim()); var l = U.Text(Lang.T(label), 12, 0x222222); l.Width = 200; P(U.Row(l, t), 10); return t; }
    void Show(string p)
    {
        cur = p; nav.Children.Clear(); foreach (var x in pages) { var b = new Border { Height = 28, Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = U.Text(Lang.T(x), 12, x == p ? 0xffffffu : 0x1a1a1au, x == p).M(15, 0, 6) }; if (x == p) b.SetResourceReference(Border.BackgroundProperty, "NavSel"); nav.Children.Add(b.Click(() => Show(x))); } page.Children.Clear(); page.Children.Add(U.Text(Lang.T(p), 14, 0x666666, true, U.Verdana)); Dots();
        switch (p)
        {
            case "General":
                Label("Configuration:"); Tick("Run iMesh when Windows starts", d.Startup, v => d.Startup = v); Tick("Show the opening screen", d.Splash, v => d.Splash = v); Tick("Desktop shortcut", d.DesktopIcon, v => d.DesktopIcon = v); Dots(); Field("User name:", d.Nick, v => d.Nick = v); Pick("Language:", new[] { "English", "עברית" }, d.Language == "he" ? 1 : 0, i => d.Language = i == 1 ? "he" : "en"); Pick("Colour:", Skin.All.Select(s => Lang.T(s.name)).ToArray(), Math.Max(0, Array.FindIndex(Skin.All, s => s.name == d.Skin)), i => d.Skin = Skin.All[i].name); Dots(); Label("When a download is complete:"); Tick("Play new tracks in Now Playing", d.PlayWhenDone, v => d.PlayWhenDone = v); break;
            case "Library & Downloads":
                Label("Save downloads in:"); var tf = new TextBox { Text = d.Downloads, Width = 300, FlowDirection = FlowDirection.LeftToRight }; tf.TextChanged += (_, _) => d.Downloads = tf.Text.Trim(); P(U.Row(tf, U.Btn(Lang.T("Change..."), () => { var f = new Microsoft.Win32.OpenFolderDialog(); if (f.ShowDialog(this) == true) tf.Text = f.FolderName; }).M(6)), 7); Label("Library folders. Everyone who is connected to you can see the music and videos in them:"); ((TextBlock)page.Children[^1]).TextWrapping = TextWrapping.Wrap;
                var lb = new ListBox { Height = 92, FlowDirection = FlowDirection.LeftToRight }; void F() { lb.Items.Clear(); foreach (var s in E.Set.Shared) lb.Items.Add(s); } F(); P(lb, 7); P(U.Row(U.Btn(Lang.T("Add..."), () => { var f = new Microsoft.Win32.OpenFolderDialog(); if (f.ShowDialog(this) == true) { MainWindow.ShareFolder(this, f.FolderName); F(); } }), U.Btn(Lang.T("Remove"), () => { if (lb.SelectedItem is string s) { E.Set.Shared.Remove(s); E.Set.Save(); F(); } }).M(6)), 7); Dots(); Pick("Simultaneous downloads:", Enumerable.Range(1, 10).Select(i => i.ToString()).ToArray(), Math.Clamp(d.MaxDown, 1, 10) - 1, i => d.MaxDown = i + 1, 70); Tick("Scan downloads with Windows Defender", d.Scan, v => d.Scan = v); break;
            case "Audio & Video":
                Tick("Shuffle", d.Shuffle, v => d.Shuffle = v); Tick("Repeat", d.Repeat, v => d.Repeat = v); Dots(); Label("Playback uses the codecs of Windows. If a file does not play, installing its codec from the Microsoft Store helps."); ((TextBlock)page.Children[^1]).TextWrapping = TextWrapping.Wrap; break;
            case "Alerts":
                Label("When a download is complete:"); Tick("Show a message in the window", d.AlertMessage, v => d.AlertMessage = v); Tick("Show a notification near the clock", d.AlertTray, v => d.AlertTray = v); Tick("Play a sound", d.AlertSound, v => d.AlertSound = v); break;
            case "Parental Control": Parental(); break;
            case "Connections":
                Tick("Search other iMesh users", d.Peers, v => d.Peers = v); Tick("Search the music catalog (plays on YouTube)", d.Catalog, v => d.Catalog = v); Tick("Search free online collections", d.Archive, v => d.Archive = v); Dots(); Tick("Allow friends over the Internet (opens a port on the router with UPnP)", d.Upnp, v => d.Upnp = v); Field("Port:", d.Port.ToString(), v => { if (int.TryParse(v, out int n) && n is > 1023 and < 65000) d.Port = n; }, 70); var ks = new[] { 0, 16, 32, 64, 128, 256, 512, 1024, 5120 }; Pick("Upload speed limit (KB/s):", ks.Select(k => k == 0 ? Lang.T("Unlimited") : k.ToString()).ToArray(), Math.Max(0, Array.IndexOf(ks, d.UpKB)), i => d.UpKB = ks[i], 100); Dots(); Tick("Use a SOCKS5 proxy for online collections", d.Proxy, v => d.Proxy = v); Field("Proxy address:", d.ProxyHost, v => d.ProxyHost = v); Field("Proxy port:", d.ProxyPort.ToString(), v => { if (int.TryParse(v, out int n) && n is > 0 and < 65536) d.ProxyPort = n; }, 70); break;
            case "Privacy":
                Label("Accept messages from:"); var r1 = new RadioButton { Content = Lang.T("Everyone"), IsChecked = !d.FriendsOnly }; var r2 = new RadioButton { Content = Lang.T("Only users in my friends list"), IsChecked = d.FriendsOnly, Margin = new(30, 0, 0, 0) }; r1.Checked += (_, _) => d.FriendsOnly = false; r2.Checked += (_, _) => d.FriendsOnly = true; P(U.Row(r1, r2), 9); Label("You can also block messages from single users (one name per line):"); var bl = new TextBox { Text = string.Join("\n", d.Blocked), AcceptsReturn = true, Height = 76, VerticalContentAlignment = VerticalAlignment.Top, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; bl.TextChanged += (_, _) => d.Blocked = bl.Text.Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).ToList(); P(bl, 8); Dots(); Tick("Remember my music and video searches", d.KeepHistory, v => d.KeepHistory = v); var c = U.Btn(Lang.T("Clear history"), () => { E.Set.History.Clear(); E.Set.Save(); }); c.HorizontalAlignment = HorizontalAlignment.Left; P(c, 9); break;
            case "About":
                var w = new System.Windows.Shapes.Path { Data = Geometry.Parse(Logo.Word), Fill = Brushes.Black, Stretch = Stretch.Uniform, Height = 32 }; P(new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left, Children = { new Bug { Width = 44, Height = 44, Margin = new(0, 0, 8, 0) }, w } }, 12); P(U.Text(Lang.F("Version {0}", "1.1.0 (iMesh Retro)"), 12, 0x666666), 10); P(Wrap(Lang.T("ABOUT_TEXT")), 10); break;
        }
    }
    void Parental()
    {
        if (!unlocked) { Label("Enter the parental control password:"); var pw = new PasswordBox { Width = 160 }; var bad = U.Text("", 12, 0xc03020); void Try() { if (E.Set.CheckPass(pw.Password)) { unlocked = true; Show(cur); } else { pw.Clear(); bad.Text = Lang.T("Wrong password"); } } pw.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Try(); } }; P(U.Row(pw, U.Btn(Lang.T("OK"), Try).M(6)), 8); P(bad, 6); return; }
        Tick("Turn on parental control", d.Restrict, v => d.Restrict = v); Tick("Block all videos", d.BlockVideo, v => d.BlockVideo = v); Tick("Block tracks with these words (one per line):", d.BlockWords, v => d.BlockWords = v); var t = new TextBox { Text = string.Join("\n", d.Words), AcceptsReturn = true, Height = 90, VerticalContentAlignment = VerticalAlignment.Top, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; t.TextChanged += (_, _) => d.Words = t.Text.Split('\n').Select(s => s.Trim()).Where(s => s.Length > 1).ToList(); P(t, 8); Dots(); Label("Password for this page:"); var a = new PasswordBox { Width = 130 }; var b = new PasswordBox { Width = 130 }; var st = U.Text(d.PassHash.Length > 0 ? Lang.T("A password is set.") : "", 12, 0x666666);
        P(U.Row(a, b.M(6), U.Btn(Lang.T("Set"), () => { if (a.Password.Length < 3 || a.Password != b.Password) { st.Text = Lang.T("The passwords are too short or do not match."); return; } d.PassHash = Settings.Hash(a.Password); a.Clear(); b.Clear(); st.Text = Lang.T("A password is set."); }).M(6), U.Btn(Lang.T("Remove"), () => { d.PassHash = ""; st.Text = Lang.T("No password."); }).M(6)), 8); P(st, 7);
    }
    void Defaults() { if (!unlocked) { AskWindow.Tell(this, Lang.T("Unlock Parental Control first.")); return; } if (!AskWindow.Confirm(this, Lang.T("Restore all settings to their defaults? Your library, playlists and friends are kept."))) return; var n = new Settings(); foreach (var p in fields.Where(f => f is not ("Nick" or "Downloads" or "Language"))) { var i = typeof(Settings).GetProperty(p); i.SetValue(d, i.GetValue(n)); } Show(cur); }
    static readonly string[] fields = { "Nick", "Language", "Downloads", "Skin", "Port", "MaxDown", "UpKB", "AlertMessage", "AlertTray", "AlertSound", "Startup", "Splash", "DesktopIcon", "Scan", "Archive", "Catalog", "Peers", "Upnp", "Proxy", "ProxyHost", "ProxyPort", "PlayWhenDone", "FriendsOnly", "KeepHistory", "Blocked", "Restrict", "BlockVideo", "BlockWords", "Words", "PassHash", "Shuffle", "Repeat" };
    bool Apply()
    {
        var s = E.Set; try { d.Downloads = Path.GetFullPath(Environment.ExpandEnvironmentVariables(d.Downloads)); Directory.CreateDirectory(d.Downloads); } catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException or NotSupportedException) { AskWindow.Tell(this, e.Message); return false; } if (!Guard.MayShare(d.Downloads)) { AskWindow.Tell(this, Lang.T("The download folder is shared, so please choose a separate folder for it.")); return false; }
        d.Nick = Wire.Cut(d.Nick, 24); if (d.Nick.Length == 1) d.Nick = s.Nick; bool net = d.Port != s.Port || d.Upnp != s.Upnp, on = E.Mesh.Online, start = d.Startup != s.Startup, desk = d.DesktopIcon != s.DesktopIcon; if (net && on) E.Mesh.Disconnect(); foreach (var p in fields) { var i = typeof(Settings).GetProperty(p); i.SetValue(s, i.GetValue(d)); } s.Save(); Skin.Apply(s.Skin); if (net && on) E.Mesh.Connect();
        try { if (start) Integration.Startup(s.Startup); if (desk) Integration.Desktop(s.DesktopIcon); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or COMException) { AskWindow.Tell(this, e.Message); } return true;
    }
}

public static class Integration
{
    public static void Startup(bool on) { using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"); if (on) k.SetValue("iMesh Retro", $"\"{Environment.ProcessPath}\" --tray"); else k.DeleteValue("iMesh Retro", false); }
    public static void Desktop(bool on) { var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "iMesh.lnk"); if (!on) { File.Delete(f); return; } dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); var l = sh.CreateShortcut(f); l.TargetPath = Environment.ProcessPath; l.WorkingDirectory = AppContext.BaseDirectory; l.Save(); }
}

public sealed class SplashWindow : Window
{
    public SplashWindow()
    {
        Width = 380; Height = 190; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = new LinearGradientBrush(Colors.White, Skin.C(0xcfeafd), 90); var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { new Bug { Width = 74, Height = 74, Margin = new(0, 0, 12, 0) }, new System.Windows.Shapes.Path { Data = Geometry.Parse(Logo.Word), Fill = Brushes.Black, Stretch = Stretch.Uniform, Height = 54 } } }; var edge = new Border { BorderThickness = new(1), Child = row }; edge.SetResourceReference(Border.BorderBrushProperty, "HeadLine"); Content = edge; MouseDown += (_, _) => Close(); var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.4) }; t.Tick += (_, _) => { t.Stop(); Close(); }; t.Start();
    }
}
