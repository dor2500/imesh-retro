using System.Windows;

namespace IMesh;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        string Arg(string n) { int i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        Settings.Dir = Path.GetFullPath(Arg("--profile") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "iMeshRetro")); Directory.CreateDirectory(Settings.Dir); AppDomain.CurrentDomain.UnhandledException += (_, e) => Log(e.ExceptionObject);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/iMesh-Retro;component/src/Theme.xaml") }); Skin.Apply("Blue"); SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
        if (args.Contains("--selftest")) return SelfTest.Run(Arg("--out")); if (args.Contains("--shots")) return Shots.Run(Arg("--out"));
        var key = "iMeshRetro_" + Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(Encoding.UTF8.GetBytes(Settings.Dir.ToUpperInvariant())))[..16]; using var one = new Mutex(true, key, out bool mine); using var wake = new EventWaitHandle(false, EventResetMode.AutoReset, key + "_show"); if (!mine) { wake.Set(); return 0; }
        app.DispatcherUnhandledException += (_, e) => { Log(e.Exception); e.Handled = true; }; TaskScheduler.UnobservedTaskException += (_, e) => { Log(e.Exception); e.SetObserved(); };
        var s = Settings.Load(); Lang.Set(s.Language); Skin.Apply(s.Skin); E.Start(s); bool tray = args.Contains("--tray"); if (s.Splash && !tray) new SplashWindow().ShowDialog();
        MainWindow w = null; void Open(bool show) { w = new MainWindow(); w.ShowTray(); w.Closed += (_, _) => { if (w.Rebuild) Open(true); else app.Shutdown(); }; if (show) w.Show(); }
        E.Mesh.Connect(); _ = E.Lib.Refresh(); Open(!tray); var reg = ThreadPool.RegisterWaitForSingleObject(wake, (_, _) => app.Dispatcher.BeginInvoke(() => w.Restore()), null, -1, false); app.Run(); reg.Unregister(null); E.Tr.Save(); E.Mesh.Disconnect(); return 0;
    }
    static void Log(object e) { try { File.AppendAllText(Path.Combine(Settings.Dir, "error.log"), $"{DateTime.Now:s} {e}\n\n"); } catch (IOException) { } }
}
