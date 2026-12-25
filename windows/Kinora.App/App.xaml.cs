using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using Kinora.Core;

namespace Kinora.App;

public partial class App : Application
{
    public static string DataDir { get; private set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KINORA");
    public static string Version { get; } = typeof(App).Assembly.GetName().Version!.ToString(3);
    public static int Build { get; } = int.Parse(typeof(App).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "KinoraBuild").Value!);
    Mutex? single;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnCrash;
        var test = false;
#if DEBUG
        test = Shots.Prepare(e.Args, dir => DataDir = dir);
#endif
        // Instalator po tej nazwie poznaje, że Kinora działa.
        single = new Mutex(true, "KINORA.App", out var first);
        if (!first && !test) { Kinora.App.MainWindow.ActivateRunning(); Shutdown(); return; }
        ProfileStore.Version = Version;
        Pictures.CacheDir = Path.Combine(DataDir, "cache");
        _ = Task.Run(Pictures.Trim);
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
#if DEBUG
        if (test) Shots.Run(window, e.Args);
#endif
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Serwer ma jeszcze dostać pozycję filmu i zwolnić tuner.
        try { Player.PlayerView.LastStop.Wait(TimeSpan.FromSeconds(3)); } catch (AggregateException) { }
        base.OnExit(e);
    }

    void OnCrash(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Sam typ i miejsce błędu: treść mogłaby zawierać adres serwera.
        try
        {
            Directory.CreateDirectory(DataDir);
            File.AppendAllText(Path.Combine(DataDir, "errors.log"), $"{DateTime.Now:s} {Version} {e.Exception.GetType().Name}\n{e.Exception.StackTrace}\n\n");
        }
        catch (IOException) { }
        e.Handled = MainWindow is { IsLoaded: true };
    }
}
