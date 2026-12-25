using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace IMesh;

/// <summary>The official YouTube IFrame player in a WebView2, with its own controls and adverts untouched.</summary>
public sealed class Tube : Border, ITube
{
    const string Host = "imesh-retro.example"; WebView2 web; Task<bool> ready; TaskCompletionSource<bool> loading; public event Action<string, double, double> State; public event Action<bool> FullScreen; public bool Active { get; private set; }
    public Tube() { Background = Brushes.Black; Visibility = Visibility.Collapsed; FlowDirection = FlowDirection.LeftToRight; }
    async Task<bool> Init()
    {
        try
        {
            var dir = Path.Combine(Settings.Dir, "player"); Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "player.html"), Page); web = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.Black }; Child = web;
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Settings.Dir, "webview"), new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required")); await web.EnsureCoreWebView2Async(env); var c = web.CoreWebView2;
            c.Settings.AreDevToolsEnabled = c.Settings.AreDefaultContextMenusEnabled = c.Settings.IsStatusBarEnabled = c.Settings.AreHostObjectsAllowed = false; c.SetVirtualHostNameToFolderMapping(Host, dir, CoreWebView2HostResourceAccessKind.Allow);
            c.NewWindowRequested += (_, e) => { e.Handled = true; if (e.Uri.StartsWith("https://")) MainWindow.Shell(e.Uri); }; c.NavigationStarting += (_, e) => { if (!e.Uri.StartsWith($"https://{Host}/")) e.Cancel = true; }; c.ContainsFullScreenElementChanged += (_, _) => FullScreen?.Invoke(c.ContainsFullScreenElement);
            var done = new TaskCompletionSource<bool>(); c.WebMessageReceived += (_, e) => { if (!e.Source.StartsWith($"https://{Host}/")) return; try { using var d = JsonDocument.Parse(e.WebMessageAsJson); var j = d.RootElement; var s = j.GetProperty("s").GetString(); double P(string k) => j.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0; if (s == "ready") { done.TrySetResult(true); return; } if (s == "playing") loading?.TrySetResult(true); if (s == "error" && loading?.TrySetResult(false) == true) return; if (Active) State?.Invoke(s, P("p"), P("l")); } catch (Exception x) when (x is JsonException or KeyNotFoundException or InvalidOperationException) { } };
            c.ProcessFailed += (_, _) => { ready = null; }; c.Navigate($"https://{Host}/player.html"); return await Task.WhenAny(done.Task, Task.Delay(15000)) == done.Task;
        }
        catch (Exception e) when (e is WebView2RuntimeNotFoundException or System.Runtime.InteropServices.COMException or InvalidOperationException or IOException or UnauthorizedAccessException) { return false; }
    }
    public async Task<bool> Load(string id)
    {
        Visibility = Visibility.Visible; Active = true; if (!await (ready ??= Init())) { ready = null; Close(); return false; } var my = loading = new(); await web.ExecuteScriptAsync($"load('{id}',{(int)(E.Play.Volume * 100)},{(E.Play.Muted ? 1 : 0)})"); var first = await Task.WhenAny(my.Task, Task.Delay(12000));
        return first != my.Task || my.Task.Result; // a slow start (or an advert) is not a failure
    }
    public void Cmd(string js) { if (Active && web?.CoreWebView2 != null) web.ExecuteScriptAsync(js); }
    public void Close() { if (web?.CoreWebView2 != null) web.ExecuteScriptAsync("halt()"); Active = false; Visibility = Visibility.Collapsed; }
    public void Kill() { Active = false; web?.Dispose(); web = null; ready = null; }
    const string Page = """
        <!doctype html><html><head><meta charset="utf-8"><meta name="referrer" content="strict-origin-when-cross-origin"><style>html,body{margin:0;height:100%;background:#000;overflow:hidden}#p{width:100%;height:100%}</style></head><body><div id="p"></div>
        <script>
        let p,ok=false,m=(s,x)=>chrome.webview.postMessage(Object.assign({s:s,p:ok&&p.getCurrentTime?p.getCurrentTime():0,l:ok&&p.getDuration?p.getDuration():0},x||{}));
        function onYouTubeIframeAPIReady(){p=new YT.Player('p',{width:'100%',height:'100%',playerVars:{autoplay:1,rel:0,playsinline:1,origin:location.origin},events:{onReady:()=>{ok=true;m('ready')},onStateChange:e=>{if(e.data==1)m('playing');if(e.data==2)m('paused');if(e.data==0)m('ended')},onError:e=>m('error',{c:e.data})}})}
        function load(id,v,q){vol(v,q);p.loadVideoById(id)} function play(){p.playVideo()} function pause(){p.pauseVideo()} function halt(){if(ok)p.stopVideo()} function seek(t){p.seekTo(t,true)} function vol(v,q){p.setVolume(v);q?p.mute():p.unMute()}
        setInterval(()=>{if(ok&&p.getPlayerState&&p.getPlayerState()==1)m('time')},500);
        </script><script src="https://www.youtube.com/iframe_api"></script></body></html>
        """;
}
