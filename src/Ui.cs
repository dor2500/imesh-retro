using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace IMesh;

/// <summary>{l:T Some text} in XAML: the translated string.</summary>
public class TExtension : MarkupExtension
{
    public string Key { get; set; } public TExtension() { } public TExtension(string k) => Key = k;
    public override object ProvideValue(IServiceProvider p) => Lang.T(Key);
}

public static class Skin
{
    public static readonly (string name, uint color)[] All = { ("Blue", 0x124b84), ("Green", 0x2c641a), ("Gold", 0x8c7740), ("Red", 0x8e1f24), ("Purple", 0x553082), ("Graphite", 0x3c4249) };
    public static Color C(uint c) => Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c);
    public static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    public static SolidColorBrush B(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    public static SolidColorBrush B(uint c) => B(C(c));
    public static void Apply(string name)
    {
        var s = All.FirstOrDefault(x => x.name == name); if (s.name == null) s = All[0]; var c = C(s.color); var r = Application.Current.Resources; bool blue = s.name == "Blue";
        var g = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1) }; void G(double y, Color k) => g.GradientStops.Add(new(k, y / 81));
        G(0, blue ? C(0x285a89) : Mix(c, Colors.White, .10)); G(10, blue ? C(0x1d548a) : Mix(c, Colors.White, .05)); G(25, blue ? C(0x0f4a81) : Mix(c, Colors.Black, .03)); G(45, c); G(76, c); G(79, Mix(c, Colors.Black, .12)); g.Freeze();
        r["Head"] = g; r["HeadTop"] = B(blue ? C(0x6597c3) : Mix(c, Colors.White, .4)); r["HeadLine"] = B(Mix(c, Colors.Black, .42)); r["Ink"] = B(blue ? C(0xa1d7ff) : Mix(c, Colors.White, .72)); r["InkDim"] = B(blue ? C(0x82b0d8) : Mix(c, Colors.White, .52)); r["InkLight"] = B(blue ? C(0xc8e2fb) : Mix(c, Colors.White, .82));
        r["BarFill"] = B(Mix(c, Colors.White, .28)); r["BarBack"] = B(Mix(c, Colors.Black, .1)); r["Field"] = B(blue ? C(0xcfdceb) : Mix(c, Colors.White, .8)); r["Accent"] = B(blue ? C(0x1a6fb5) : Mix(c, Colors.White, .05)); r["SelBg"] = B(blue ? C(0xdeebf2) : Mix(c, Colors.White, .86)); r["HoverBg"] = B(blue ? C(0xeef5f9) : Mix(c, Colors.White, .93)); r["NavBg"] = B(blue ? C(0xe1ebf5) : Mix(c, Colors.White, .87)); r["NavSel"] = B(blue ? C(0x7fabd6) : Mix(c, Colors.White, .42));
    }
}

/// <summary>All icons of the program, redrawn as vectors after the 12.5 screenshots.</summary>
public class Ico : FrameworkElement
{
    static readonly Dictionary<string, string> d = new()
    {
        ["note"] = "M5.6,3.2 L14,1.4 V11.6 A2.5,2 0 1 1 12.2,9.8 V5.2 L7.4,6.2 V13.2 A2.5,2 0 1 1 5.6,11.4 Z", ["monitor"] = "F0 M0.6,2 H15.4 V11.8 H9.4 V13 H12 V14.4 H4 V13 H6.6 V11.8 H0.6 Z M2,3.4 V10.4 H14 V3.4 Z",
        ["heart"] = "M8,14.4 L1.7,8 C-0.7,5 1.2,1.7 4.3,1.7 C6.1,1.7 7.4,2.8 8,4.1 C8.6,2.8 9.9,1.7 11.7,1.7 C14.8,1.7 16.7,5 14.3,8 Z", ["clock"] = "F0 M8,0.9 A7.1,7.1 0 1 1 7.99,0.9 Z M8,2.2 A5.8,5.8 0 1 0 8.01,2.2 Z M7.2,3.8 H8.6 V7.5 H12 V8.9 H7.2 Z",
        ["device"] = "F0 M2,0.8 H14 V15.4 H2 Z M3.5,2.2 V7.4 H12.5 V2.2 Z M8,9 A2.4,2.4 0 1 0 8.01,9 Z", ["star"] = "M8,0.6 L10.2,5.6 L15.6,6.1 L11.5,9.7 L12.8,15 L8,12.1 L3.2,15 L4.5,9.7 L0.4,6.1 L5.8,5.6 Z",
        ["play"] = "M2.5,1 L14.5,8 L2.5,15 Z", ["pause"] = "M2.6,0.8 H6.4 V15.2 H2.6 Z M9.6,0.8 H13.4 V15.2 H9.6 Z", ["stop"] = "M1.5,1.5 H14.5 V14.5 H1.5 Z", ["next"] = "M0,1.5 L7,8 L0,14.5 Z M7,1.5 L14,8 L7,14.5 Z M14,1.5 H16 V14.5 H14 Z", ["prev"] = "M16,1.5 L9,8 L16,14.5 Z M9,1.5 L2,8 L9,14.5 Z M0,1.5 H2 V14.5 H0 Z",
        ["shuffle"] = "M0,3.4 H3.6 L10,10.6 H12.6 V8.4 L16,11.5 L12.6,14.6 V12.4 H9.2 L2.8,5.2 H0 Z M0,10.6 H2.8 L4.7,8.5 L5.9,9.8 L3.6,12.4 H0 Z M12.6,1.4 L16,4.5 L12.6,7.6 V5.2 H10 L7.9,7.6 L6.7,6.3 L9.2,3.4 H12.6 Z", ["repeat"] = "M0.6,10.6 V3 H14 L15.4,2.6 V8.6 H13.6 V4.8 H2.4 V9 L4.4,10.6 Z M15.4,8.6 L15.4,9.2 H9.4 V7 L5.6,10.2 L9.4,13.4 V11 H15.4 Z",
        ["volume"] = "M0.5,5.4 H3.6 L8.4,1.2 V14.8 L3.6,10.6 H0.5 Z M10,5 C11.4,6.6 11.4,9.4 10,11 L11,12 C13,9.8 13,6.2 11,4 Z M12.4,2.8 C15,5.6 15,10.4 12.4,13.2 L13.4,14.2 C16.6,10.8 16.6,5.2 13.4,1.8 Z", ["mute"] = "M0.5,5.4 H3.6 L8.4,1.2 V14.8 L3.6,10.6 H0.5 Z M10,5.8 L11,4.8 L13,6.9 L15,4.8 L16,5.8 L14,8 L16,10.2 L15,11.2 L13,9.1 L11,11.2 L10,10.2 L12,8 Z",
        ["brush"] = "M15.4,0.6 L16,2.4 L12.2,6.4 L12.8,7.6 L11,9.6 L6.6,5.4 L8.6,3.6 L10,4.2 Z M5.8,6 L10.4,10.4 C9.4,13 7.4,15 5.2,15.6 L4.6,14.4 L3.4,14.4 L3.2,13 L1.8,12.8 L1.8,11.4 L0.2,10.4 C2.6,9.8 4.6,8.4 5.8,6 Z", ["mini"] = "M5,2.4 H15.4 V14.6 H1 V8 H3 V12.8 H13.6 V4.2 H9 L5,2.4 Z M0,0.6 L4.4,4.8 L6.2,3 V8.6 H0.8 L2.8,6.6 L-1,2.4 Z",
        ["min"] = "M1,11.6 H15 V14 H1 Z", ["max"] = "F0 M1,2.4 H15 V14 H1 Z M3.4,5.4 V11.8 H12.6 V5.4 Z", ["close"] = "M1.6,3 L3.4,1.4 L8,6.2 L12.6,1.4 L14.4,3 L9.7,8 L14.4,13 L12.6,14.6 L8,9.8 L3.4,14.6 L1.6,13 L6.3,8 Z", ["tri"] = "M2,5 H14 L8,11.5 Z", ["triup"] = "M2,11 H14 L8,4.5 Z",
        ["glass"] = "F0 M9.6,0.8 A5.6,5.6 0 1 1 9.59,0.8 Z M9.6,2.9 A3.5,3.5 0 1 0 9.61,2.9 Z M5,9.2 L6.8,11 L2.2,15.4 L0.4,13.6 Z", ["list"] = "M0,1.6 H16 V4.4 H0 Z M0,6.6 H13 V9.4 H0 Z M0,11.6 H9.6 V14.4 H0 Z", ["rows"] = "M1.5,2.4 H14.5 V4.4 H1.5 Z M1.5,7 H14.5 V9 H1.5 Z M1.5,11.6 H14.5 V13.6 H1.5 Z",
        ["person"] = "M8,0.8 C10.8,0.8 11.6,3 11.2,5.2 C10.9,7 10.2,7.8 9.9,8.6 C10,10.2 11.4,10.4 13,11.1 C14.6,11.9 15.2,13 15.3,15 H0.7 C0.8,13 1.4,11.9 3,11.1 C4.6,10.4 6,10.2 6.1,8.6 C5.8,7.8 5.1,7 4.8,5.2 C4.4,3 5.2,0.8 8,0.8 Z", ["people"] = "M10,1.4 C12.6,1.4 13.4,3.4 13,5.2 C12.7,6.6 12.6,7.2 13.2,8 C14.6,9.6 16,10.4 16,12.4 C16,14.2 13.8,14.8 10.6,14.8 C7.4,14.8 5.4,14.2 5.4,12.4 C5.4,10.4 6.8,9.6 7.6,8 C8,7.2 7.4,6.6 7.1,5.2 C6.7,3.4 7.4,1.4 10,1.4 Z M6.4,0.6 L7.4,1.2 C5.6,2.6 5.4,4.4 6,6.4 C6.4,8 5.2,8.8 4.4,9.8 C3.6,10.9 3.6,12 3.9,13 L0.6,12 C0,9.6 1.6,8.8 2.8,7.2 C3.6,6 3,5 3,3.8 C3,1.6 4.6,0.4 6.4,0.6 Z",
        ["artist"] = "M6.4,1 C9,1 9.6,3 9.3,5 C9,6.8 8.3,7.6 8.1,8.3 C8.2,9.8 9.4,10 10.8,10.6 C12.2,11.3 12.7,12.4 12.8,14.6 H0 C0.1,12.4 0.6,11.3 2,10.6 C3.4,10 4.6,9.8 4.7,8.3 C4.5,7.6 3.8,6.8 3.5,5 C3.2,3 3.8,1 6.4,1 Z M11.2,6.4 L13.6,4.6 L16,8 V14 H14.6 V8.6 L13,7 L12,8 Z", ["album"] = "F0 M1.4,1.4 H14.6 V14.6 H1.4 Z M8,2.6 A5.4,5.4 0 1 0 8.01,2.6 Z M8,6 A2,2 0 1 1 7.99,6 Z",
        ["down"] = "M5.6,0.8 H10.4 V5.8 H14.2 L8,12 L1.8,5.8 H5.6 Z M2.4,13.2 H13.6 V15 H2.4 Z", ["send"] = "M8.6,2 L15.8,8 L8.6,14 V10.8 H4.6 V5.2 H8.6 Z M0.4,5.2 H3.4 V6.8 H0.4 Z M1.4,7.4 H3.4 V8.8 H1.4 Z M0.4,9.4 H3.4 V10.8 H0.4 Z", ["plus"] = "M6.4,1.4 H9.6 V6.4 H14.6 V9.6 H9.6 V14.6 H6.4 V9.6 H1.4 V6.4 H6.4 Z", ["up"] = "M1.6,11 L8,4.6 L14.4,11 L12.6,12.8 L8,8.2 L3.4,12.8 Z", ["chev"] = "M1.6,5 L8,11.4 L14.4,5 L12.6,3.2 L8,7.8 L3.4,3.2 Z",
        ["back"] = "M12,1.4 V14.6 L4,8 Z", ["fwd"] = "M4,1.4 V14.6 L12,8 Z", ["warn"] = "M6.4,0.6 H9.6 L9,10 H7 Z M6.4,12 H9.6 V15.2 H6.4 Z", ["folder"] = "M0.6,3 H6.2 L7.8,4.8 H15.4 V13.8 H0.6 Z", ["bubble"] = "M8,1.4 C12.6,1.4 15.6,3.8 15.6,7 C15.6,10.2 12.6,12.6 8.6,12.6 L4.6,15.4 L5,12 C2.2,11.2 0.4,9.4 0.4,7 C0.4,3.8 3.4,1.4 8,1.4 Z",
        ["home"] = "M8,1.2 L11.8,4.8 V1.8 H13.6 V6.5 L15.8,8.6 L14.6,9.8 L13.6,8.9 V15.2 H9.8 V10.6 H6.2 V15.2 H2.4 V8.9 L1.4,9.8 L0.2,8.6 Z", ["twitter"] = "M4.4,1 H7.6 V4.4 H12.4 V7.4 H7.6 V9.4 C7.6,10.8 8.4,11.4 9.6,11.4 H12.4 V14.6 H9 C6,14.6 4.4,12.8 4.4,10 Z", ["facebook"] = "M9,16 V9 H7 V6.2 H9 V4.2 C9,1.8 10.4,0.6 12.6,0.6 H14.8 V3.4 H13.2 C12.4,3.4 12.2,3.8 12.2,4.6 V6.2 H14.8 L14.4,9 H12.2 V16 Z",
    };
    static readonly Dictionary<string, Geometry> cache = new();
    static Geometry G(string k) { if (!cache.TryGetValue(k, out var g)) { g = Geometry.Parse(d[k]); g.Freeze(); cache[k] = g; } return g; }
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register("Kind", typeof(string), typeof(Ico), new FrameworkPropertyMetadata("note", FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register("Fill", typeof(Brush), typeof(Ico), new FrameworkPropertyMetadata(Skin.B(0x707070), FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty HollowProperty = DependencyProperty.Register("Hollow", typeof(bool), typeof(Ico), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public bool Hollow { get => (bool)GetValue(HollowProperty); set => SetValue(HollowProperty, value); }
    public Ico() { Width = Height = 12; FlowDirection = FlowDirection.LeftToRight; HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Center; }
    static Brush Two(uint a, uint b) { var g = new LinearGradientBrush(Skin.C(a), Skin.C(b), 90); g.Freeze(); return g; }
    protected override void OnRender(DrawingContext c)
    {
        double k = Math.Min(ActualWidth, ActualHeight) / 16; c.DrawRectangle(Brushes.Transparent, null, new(0, 0, ActualWidth, ActualHeight)); c.PushTransform(new ScaleTransform(k, k));
        void E(double x, double y, double r, Brush b, Pen p = null) => c.DrawEllipse(b, p, new(x, y), r, r);
        switch (Kind)
        {
            case "tabhome": c.DrawGeometry(Two(0x4fb0b8, 0x2f8e98), null, G("home")); break;
            case "tablib": { var g = Skin.B(0x4fae4c); var p = new Pen(Skin.B(0x8ccb8a), 1.1); for (int i = 0; i < 3; i++) c.DrawGeometry(null, p, Geometry.Parse($"M{3.2 + i * 2 + .8},1.6 C{.2 + i * 2},5 {.2 + i * 2},11 {3.2 + i * 2 + .8},14.4")); c.DrawEllipse(g, null, new(11, 8), 5, 6.8); c.DrawEllipse(Brushes.White, null, new(11, 8), 1.3, 1.7); break; }
            case "tabdj": E(8, 8, 7.4, Two(0xe5739b, 0xcf4c7c)); E(7.4, 8.4, 4, Brushes.White); E(7.4, 8.4, 1.7, Skin.B(0xd95f8b)); c.DrawLine(new Pen(Brushes.White, 1.3), new(12.4, 4.4), new(12, 9.6)); c.DrawLine(new Pen(Brushes.White, 1.3), new(12, 9.6), new(9.4, 12.6)); break;
            case "tabpeople": c.DrawGeometry(Two(0xf3bd2f, 0xe39c10), null, G("bubble")); break;
            case "tabdiscover": { var b = Skin.B(0x5b9fdc); c.DrawGeometry(null, new Pen(b, 1.6), Geometry.Parse("M1.8,8.6 C1.8,-1 14.2,-1 14.2,8.6")); c.DrawRoundedRectangle(b, null, new(0, 7.2, 3.6, 6.4), 1.4, 1.4); c.DrawRoundedRectangle(b, null, new(12.4, 7.2, 3.6, 6.4), 1.4, 1.4); c.DrawRoundedRectangle(b, null, new(3.4, 4.4, 9.2, 11), 4, 4); var w = new Pen(Brushes.White, 1); c.DrawLine(w, new(8, 5), new(8, 10)); c.DrawLine(w, new(4.4, 10), new(11.6, 10)); c.DrawLine(w, new(5.4, 7.4), new(10.6, 7.4)); break; }
            case "sqdj": Sq(0xee7fae, 0xd9558b); E(7.8, 8.2, 5.4, Brushes.White); E(7.8, 8.2, 2, Skin.B(0xe06a9b)); E(7.8, 8.2, .8, Brushes.White); c.DrawLine(new Pen(Skin.B(0xe06a9b), 1), new(12, 6), new(10.4, 11)); break;
            case "sqvideo": Sq(0xf0a544, 0xd47d1a); E(8, 8, 5.6, null, new Pen(Brushes.White, 1.1)); c.DrawGeometry(Brushes.White, null, Geometry.Parse("M6,4.8 L11.6,8 L6,11.2 Z")); break;
            case "sqfb": Sq(0x6d87c4, 0x3f5b9e); c.PushTransform(new ScaleTransform(.92, .92)); c.DrawGeometry(Brushes.White, null, G("facebook")); c.Pop(); break;
            case "sqtw": Sq(0x6fcbe8, 0x32a9d2); c.PushTransform(new MatrixTransform(.78, 0, 0, .78, 1.6, 1.8)); c.DrawGeometry(Brushes.White, null, G("twitter")); c.Pop(); break;
            case "disc": E(8, 8, 8, Skin.B(0xe1e1e1)); E(8, 8, 2.7, Brushes.White); E(8, 8, 1.1, Skin.B(0xe1e1e1)); break;
            default: var geo = G(Kind); if (Hollow) c.DrawGeometry(null, new Pen(Fill, 1.2) { LineJoin = PenLineJoin.Round }, geo); else c.DrawGeometry(Fill, null, geo); break;
        }
        void Sq(uint a, uint b) => c.DrawRectangle(Two(a, b), new Pen(Skin.B(b), .6), new(.3, .3, 15.4, 15.4));
        c.Pop();
    }
}

/// <summary>The ladybird, drawn with the numbers of tools/trace.py.</summary>
public class Bug : FrameworkElement
{
    public Brush Fill { get; set; } = Skin.B(0xff3e0a); public Brush Inside { get; set; } = Brushes.White;
    public Bug() { Width = Height = 48; FlowDirection = FlowDirection.LeftToRight; }
    protected override void OnRender(DrawingContext c)
    {
        c.PushTransform(new ScaleTransform(ActualWidth / 64, ActualHeight / 64)); void E(double x, double y, double r, Brush b, double ry = 0) => c.DrawEllipse(b, null, new(x, y), r, ry > 0 ? ry : r);
        E(25, 9, 9.5, Fill, 8); E(32, 35, 28, Fill); E(32, 31.5, 23, Inside); c.DrawGeometry(null, new Pen(Fill, 4.6), Geometry.Parse("M27,8 C27,24 40,30 40,57")); foreach (var (x, y) in new[] { (20.0, 31.0), (37.5, 19.5), (30, 41), (51, 31) }) E(x, y, 5.2, Fill); c.Pop();
    }
}

public class TabShape : FrameworkElement
{
    public bool First, Small; bool on, hot;
    public bool On { get => on; set { on = value; InvalidateVisual(); } } public bool Hot { get => hot; set { hot = value; InvalidateVisual(); } }
    protected override void OnRender(DrawingContext c)
    {
        double w = ActualWidth, h = ActualHeight; var line = new Pen(Skin.B(on ? 0x6f6f6fu : 0x979797u), 1); string p;
        if (Small) p = $"M3.5,.5 H{w - 8} Q{w - 5},.5 {w - 4},3.5 L{w - .8},{h - 4} Q{w},{h - .5} {w - 3.5},{h - .5} H8 Q5,{h - .5} 4,{h - 3.5} L.8,4 Q0,.5 3.5,.5 Z";
        else p = (First ? $"M.5,{h - .5} V4 Q.5,.5 4,.5" : $"M0,{h - .5} Q1.5,{h - .5} 2,{h - 2.5} L7,4 Q7.8,.5 11,.5") + $" H{w - 11} Q{w - 7.8},.5 {w - 7},4 L{w - 2},{h - 2.5} Q{w - 1.5},{h - .5} {w},{h - .5}";
        var g = Geometry.Parse(System.FormattableString.Invariant($"{p}")); Brush f = on ? Brushes.White : hot ? Skin.B(0xfafafa) : new LinearGradientBrush(Skin.C(0xf6f6f6), Skin.C(0xececec), 90);
        c.DrawGeometry(f, line, g); if (on && !Small) c.DrawRectangle(Brushes.White, null, new(1.5, h - 1, w - 3, 1.5));
    }
}

/// <summary>Thin outlined bar with a glowing handle: the seek bar and the volume bar.</summary>
public class Bar : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register("Value", typeof(double), typeof(Bar), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); } public bool Round { get; set; } public bool Dragging; public event Action<double> Changed, Dropped; public bool Handle { get; set; } = true;
    public Bar() { FlowDirection = FlowDirection.LeftToRight; Height = 17; Cursor = Cursors.Hand; SetResourceReference(InkProperty, "Ink"); SetResourceReference(FillProperty, "BarFill"); SetResourceReference(BackProperty, "BarBack"); }
    static DependencyProperty P(string n) => DependencyProperty.Register(n, typeof(Brush), typeof(Bar), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty InkProperty = P("Ink"), FillProperty = P("Fill"), BackProperty = P("Back");
    protected override void OnRender(DrawingContext c)
    {
        double w = ActualWidth, h = ActualHeight, y = Math.Floor(h / 2) - 3, half = Round ? 5.5 : 10, x = half + Value * (w - half * 2); c.DrawRectangle(Brushes.Transparent, null, new(0, 0, w, h));
        c.DrawRectangle((Brush)GetValue(BackProperty), new Pen((Brush)GetValue(InkProperty), 1), new(.5, y + .5, w - 1, 6)); if (!Handle) return; c.DrawRectangle((Brush)GetValue(FillProperty), null, new(1, y + 1, Math.Max(0, x - 1), 5));
        if (Round) { c.DrawEllipse(Brushes.White, null, new(x, y + 3.5), 5.5, 5.5); return; }
        var g = new RadialGradientBrush(Color.FromArgb(190, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)); c.DrawEllipse(g, null, new(x, y + 3.5), 17, 9); c.DrawRectangle(Brushes.White, null, new(x - 10, y, 20, 7));
    }
    void To(MouseEventArgs e) { double half = Round ? 5.5 : 10; Value = Math.Clamp((e.GetPosition(this).X - half) / Math.Max(1, ActualWidth - half * 2), 0, 1); Changed?.Invoke(Value); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Dragging = true; CaptureMouse(); To(e); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (Dragging) To(e); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!Dragging) return; Dragging = false; ReleaseMouseCapture(); Dropped?.Invoke(Value); }
}

public class Stars : FrameworkElement
{
    public static readonly DependencyProperty CountProperty = DependencyProperty.Register("Count", typeof(int), typeof(Stars), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));
    public int Count { get => (int)GetValue(CountProperty); set => SetValue(CountProperty, value); } static readonly Geometry g = Geometry.Parse("M8,0.6 L10.2,5.6 L15.6,6.1 L11.5,9.7 L12.8,15 L8,12.1 L3.2,15 L4.5,9.7 L0.4,6.1 L5.8,5.6 Z");
    public Stars() { Width = 56; Height = 11; HorizontalAlignment = HorizontalAlignment.Left; }
    protected override void OnRender(DrawingContext c) { for (int i = 0; i < 5; i++) { c.PushTransform(new MatrixTransform(.69, 0, 0, .69, i * 11, 0)); c.DrawGeometry(Skin.B(i < Count ? 0xf2d04au : 0xe6e6e6u), new Pen(Skin.B(i < Count ? 0xdcae1eu : 0xd4d4d4u), .7), g); c.Pop(); } }
}

/// <summary>One row anywhere in the program: a library file, a search result or a queue entry.</summary>
public class Track : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler PropertyChanged; public void Up(string n = "") => PropertyChanged?.Invoke(this, new(n));
    public object Tag; public long StreamId, ArtistId, AlbumId, Rank; public string Preview; public bool Stream => StreamId > 0; public LibFile File; public Hit Hit; public string Path, Url, Sha1 = "", Cover; public bool Video => Kind.Of(Path ?? Hit?.Name ?? "") == "Video";
    public string Title { get; set; } = ""; public string Artist { get; set; } = ""; public string Album { get; set; } = ""; public double Length { get; set; } public long Size { get; set; } public int No { get; set; } public string Genre { get; set; } = ""; public int Year { get; set; }
    public string Time => Fmt.Len(Length); public string SizeText => Size > 0 ? Fmt.Size(Size) : ""; public string NoText => No > 0 ? No.ToString() : ""; public string YearText => Year > 0 ? Year.ToString() : ""; public int Availability => Stream ? 5 : Hit?.Stars ?? 0; public string GetIcon => Stream ? "plus" : "down"; public bool InLibrary => File != null || Stream && E.Set.Saved.Any(x => x.Id == StreamId); public string Key => Stream ? Sha1 : Path;
    public string Sources => Hit == null ? "" : string.Join(", ", Hit.Sources.Select(s => s.Nick).Distinct()); public string Dash => Artist.Length > 0 ? " - " + Artist : "";
    bool playing, broken; public bool Playing { get => playing; set { playing = value; Up(); } } public bool Broken { get => broken; set { broken = value; Up(); } }
    public string Icon => playing ? "play" : Video || Stream ? "monitor" : "note"; public string Status { get; set; } = "";
    public bool Fav { get => Sha1.Length > 0 && E.Set.Favs.Contains(Sha1); set { if (Sha1.Length == 0) return; if (value) { if (!Fav) E.Set.Favs.Add(Sha1); if (Stream) Keep(); } else E.Set.Favs.Remove(Sha1); E.Set.Save(); Up(); } }
    /// <summary>Puts a catalog song into the library as a stream.</summary>
    public bool Keep() { if (!Stream || InLibrary) return false; E.Set.Saved.Add(new() { Id = StreamId, Title = Title, Artist = Artist, ArtistId = ArtistId, Album = Album, AlbumId = AlbumId, Cover = Cover ?? "", Length = Length }); E.Set.Save(); return true; }
    public static Track Of(SavedTrack s) => new() { StreamId = s.Id, Sha1 = "dz:" + s.Id, Title = s.Title, Artist = s.Artist, ArtistId = s.ArtistId, Album = s.Album, AlbumId = s.AlbumId, Cover = s.Cover.Length > 0 ? s.Cover : null, Length = s.Length };
    public static Track Of(LibFile f) => new() { File = f, Path = f.Path, Sha1 = f.Sha1, Title = f.Title.Length > 0 ? f.Title : System.IO.Path.GetFileNameWithoutExtension(f.Path), Artist = f.Author, Album = f.Album, Length = f.Length, Size = f.Size, Genre = f.Category, Year = f.Year };
    public static Track Of(Hit h) { var own = E.Lib.ByHash(h.Sha1); return new() { Hit = h, File = own, Path = own?.Path, Url = h.Sources.FirstOrDefault(s => s.Web)?.Url, Sha1 = h.Sha1, Cover = h.Item.Length > 0 ? new Album(h.Item, "", "", "", 0).Cover : null, Title = h.Title.Length > 0 ? h.Title : System.IO.Path.GetFileNameWithoutExtension(h.Name), Artist = h.Author, Album = h.Album, Length = h.Length, Size = h.Size, No = h.Track, Genre = h.Category, Year = h.Year }; }
    public object Copy() { var t = (Track)MemberwiseClone(); t.PropertyChanged = null; t.playing = false; return t; }
    public override string ToString() => Artist.Length > 0 ? $"{Artist} - {Title}" : Title;
}

/// <summary>The engine. One instance lives as long as the program; windows come and go.</summary>
public static class E
{
    public static Settings Set; public static Library Lib; public static Mesh Mesh; public static Archive Arc; public static Transfers Tr; public static Player Play; public static Catalog Cat;
    public static void Start(Settings s) { Set = s; Lib = new(s); Mesh = new(s, Lib); Arc = new(s); Cat = new(Arc); Tr = new(s, Lib, Mesh, Arc); Play = new(s); }
}

/// <summary>Small builders that keep the code-made pages readable.</summary>
public static class U
{
    public static readonly FontFamily Tahoma = new("Tahoma"), Verdana = new("Verdana, Tahoma"), Arial = new("Arial");
    public static TextBlock Text(string t, double size = 12, uint color = 0x333333, bool bold = false, FontFamily f = null) => new() { Text = Lang.Bidi(t), FontSize = size, Foreground = Skin.B(color), FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, FontFamily = f ?? Tahoma, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    public static T M<T>(this T e, double l, double t = 0, double r = 0, double b = 0) where T : FrameworkElement { e.Margin = new(l, t, r, b); return e; }
    public static T At<T>(this T e, int row = 0, int col = 0, int cs = 1, int rs = 1) where T : UIElement { Grid.SetRow(e, row); Grid.SetColumn(e, col); Grid.SetColumnSpan(e, cs); Grid.SetRowSpan(e, rs); return e; }
    public static T Click<T>(this T e, Action a) where T : FrameworkElement { e.Cursor = Cursors.Hand; e.MouseLeftButtonUp += (_, ev) => { ev.Handled = true; a(); }; return e; }
    public static Button Btn(string t, Action a, double w = double.NaN, string icon = null)
    {
        object c = t; if (icon != null) c = Row(new Ico { Kind = icon, Fill = Skin.B(0x444444), Width = 11, Height = 11 }.M(0, 0, 6), new TextBlock { Text = t }); var b = new Button { Content = c, Width = w }; b.Click += (_, _) => a(); return b;
    }
    public static TextBlock Link(string t, Action a, double size = 12, uint color = 0x1a6fb5) { var x = Text(t, size, color).Click(a); x.MouseEnter += (_, _) => x.TextDecorations = TextDecorations.Underline; x.MouseLeave += (_, _) => x.TextDecorations = null; return x; }
    public static StackPanel Row(params UIElement[] l) { var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var e in l) p.Children.Add(e); return p; }
    public static StackPanel Col(params UIElement[] l) { var p = new StackPanel(); foreach (var e in l) p.Children.Add(e); return p; }
    public static Image Cover(object src, double size)
    {
        var i = new Image { Width = size, Height = size, Stretch = Stretch.UniformToFill }; if (src is ImageSource s) i.Source = s; else if (src is string u && Uri.TryCreate(u, UriKind.Absolute, out var uri)) try { var b = new System.Windows.Media.Imaging.BitmapImage(); b.BeginInit(); b.UriSource = uri; b.DecodePixelWidth = (int)(size * 2); b.EndInit(); b.DownloadFailed += (_, _) => { }; b.DecodeFailed += (_, _) => { }; i.Source = b; } catch (Exception e) when (e is NotSupportedException or IOException or InvalidOperationException) { }
        return i;
    }
    public static ImageSource TagCover(string path)
    {
        try { using var t = TagLib.File.Create(path); if (t.Tag.Pictures.Length == 0) return null; var b = new System.Windows.Media.Imaging.BitmapImage(); b.BeginInit(); b.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; b.DecodePixelWidth = 340; b.StreamSource = new MemoryStream(t.Tag.Pictures[0].Data.Data); b.EndInit(); b.Freeze(); return b; } catch { return null; }
    }
    public static MenuItem Mi(string t, Action a, bool on = true, bool check = false, params MenuItem[] sub) { var m = new MenuItem { Header = t, IsEnabled = on, IsChecked = check }; if (a != null) m.Click += (_, e) => { e.Handled = true; a(); }; foreach (var s in sub) m.Items.Add(s); return m; }
    public static void Menu(FrameworkElement at, IEnumerable<object> items, bool below = true) { var c = new ContextMenu { PlacementTarget = at, Placement = below ? System.Windows.Controls.Primitives.PlacementMode.Bottom : System.Windows.Controls.Primitives.PlacementMode.MousePoint, FlowDirection = Lang.Flow }; foreach (var i in items) if (i != null) c.Items.Add(i); c.IsOpen = true; }
}
