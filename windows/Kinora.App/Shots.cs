#if DEBUG
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Kinora.App.Views;
using Kinora.Core;
using Kinora.Shared;

namespace Kinora.App;

/// <summary>
/// Tylko w wersji Debug: zapisuje zrzuty ekranów z atrapy serwera.
/// KINORA.exe --shots folder --server adres --data folder [--size 1672x941] [--lang en] [--only start,detail]
/// </summary>
static class Shots
{
    /// <summary>Testy bez obrazu i dźwięku.</summary>
    public static bool Silent;
    public static string? Log;
    static string? Arg(string[] a, string name) { var i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

    public static bool Prepare(string[] args, Action<string> dataDir)
    {
        if (Arg(args, "--art") is { } art) { SaveArt(art); Environment.Exit(0); }
        if (Arg(args, "--icon") is { } icon) { SaveIcon(icon); Environment.Exit(0); }
        Log = Arg(args, "--mpvlog");
        Silent = Arg(args, "--silent") != null;
        if (Arg(args, "--saver") is { } seconds) (Screensaver.Delay, Screensaver.IgnoreFocus) = (long.Parse(seconds) * 1000, true);
        if (Arg(args, "--data") is { } dir) dataDir(dir);
        if (Arg(args, "--data") is { } own) { var s = AppSettings.Load(own); (s.DownloadDir, s.Language) = (Path.Combine(own, "Wideo"), Arg(args, "--lang") ?? s.Language); s.Save(); }
        return Arg(args, "--data") != null;
    }


    public static async void Run(MainWindow w, string[] args)
    {
        if (Arg(args, "--server") is not { } server) return;
        var folder = Arg(args, "--shots");
        var size = (Arg(args, "--size") ?? "1672x941").Split('x').Select(int.Parse).ToArray();
        var only = Arg(args, "--only")?.Split(',');
        // Ta sama wielkość treści niezależnie od ekranu.
        (w.Width, w.Height, w.Left, w.Top) = (size[0], size[1], 0, 0);
        // Okno nie może być większe od ekranu, ale jego treść na płótnie już tak.
        var root = (FrameworkElement)w.Content;
        w.Content = null;
        (root.Width, root.Height) = (size[0], size[1]);
        w.Content = new System.Windows.Controls.Canvas { Children = { root } };
        async Task Shot(string name, Action? go = null, int wait = 500)
        {
            if (only != null && !only.Contains(name)) return;
            go?.Invoke();
            await Task.Delay(wait);
            for (var i = 0; i < 60 && Pictures.Busy; i++) await Task.Delay(50);
            await Task.Delay(350);
            if (folder == null) return;
            Directory.CreateDirectory(folder);
            var bitmap = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } };
            using var file = File.Create(Path.Combine(folder, name + ".png"));
            png.Save(file);
        }
        try
        {
            await Shot("server");
            var device = w.Store.Device("Mateusz");
            var profile = w.Store.Save(await new JellyfinClient(server, device).Login("Mateusz", "test1234"));
            await Shot("profiles", w.ShowProfiles);
            await Shot("login", () => w.Under(new LoginView(profile)));
            await w.Enter(profile);
            await Shot("start", null, 900);
            await Shot("discover", () => w.Open(new DiscoverPage(), "discover"));
            await Shot("library", () => w.Open(new LibraryPage(w.Session!.Views[0]), w.Session.Views[0].Id));
            await Shot("movie", () => w.Go(new DetailPage(new Item { Id = "m0" })));
            await Shot("series", () => w.Go(new DetailPage(new Item { Id = "s1" })));
            await Shot("search", () => { var p = new SearchPage(); w.Go(p); p.Search("a"); });
            await Shot("person", () => w.Go(new PersonPage(new Item { Id = "p1", Name = "Anna Przykładowa", Type = "Person" })));
            await Shot("livetv", () => w.Open(new LiveTvPage(), "livetv"));
            await Shot("mylist", () => w.Open(new MyListPage(), "mylist"));
            if (folder != null) w.Downloads.Add(w.Session!.Api, profile, await w.Session.Api.Item("m0"));
            await Shot("downloads", () => w.Open(new DownloadsPage(), "downloads"), 1500);
            await Shot("settings", () => w.Open(new SettingsPage(), "settings"));
            await Shot("homeedit", () => w.Open(new SettingsPage(true), "settings"));
            // Zmiany w działającym oknie, kliknięte jak przez użytkownika.
            await Shot("changed", () => { w.Open(new SettingsPage(true), "settings"); w.UpdateLayout(); Click(w, S.T("green")); w.UpdateLayout(); Click(w, S.T("foryou")); w.UpdateLayout(); Click(w, S.T("moveup") + ": " + S.T("foryou")); });
            await Shot("changedhome", () => w.Open(new HomePage(), "start"), 900);
            await Shot("pin", () => w.ShowModal(new PinBox(S.T("pinenter", "Mateusz"), _ => S.T("pinwrong"), () => { })));
            w.CloseModal();
            if (Arg(args, "--control") is { } control) Control(w, control);
            if (Arg(args, "--play") is { } play) { Player.PlayerView.Open(await w.Session!.Api.Item(play), long.Parse(Arg(args, "--ticks") ?? "0")); return; }
            if (Arg(args, "--expire") is { } expire)
            {
                var flag = Path.Combine(App.DataDir, "czekam");
                File.WriteAllText(flag, "");
                while (File.Exists(flag)) await Task.Delay(50);
                w.Open(new DiscoverPage(), "discover");
                await Task.Delay(2500);
                File.WriteAllText(expire, w.LayerName);
                return;
            }
            if (folder != null) Application.Current.Shutdown();
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(folder ?? App.DataDir, "error.txt"), e.ToString()); Application.Current.Shutdown(1); }
    }

    static void Click(DependencyObject root, string name)
    {
        var found = false;
        void Find(DependencyObject e)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(e) && !found; i++)
            {
                var c = VisualTreeHelper.GetChild(e, i);
                if (c is System.Windows.Controls.Primitives.ButtonBase b && System.Windows.Automation.AutomationProperties.GetName(b) == name)
                {
                    found = true;
                    if (b is System.Windows.Controls.CheckBox box) box.IsChecked = box.IsChecked != true;
                    b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                }
                else Find(c);
            }
        }
        Find(root);
        if (!found) throw new InvalidOperationException("Nie ma przycisku: " + name);
    }

    /// <summary>Testy sterują odtwarzaczem plikiem z jednym poleceniem; odpowiedzią jest górny margines warstwy.</summary>
    static async void Control(MainWindow w, string file)
    {
        for (; ; await Task.Delay(30))
        {
            if (!File.Exists(file)) continue;
            var command = File.ReadAllText(file);
            File.Delete(file);
            var player = w.Layer as Player.PlayerView;
            if (command == "next") player!.PlayNext();
            if (command == "retry") player!.Retry();
            if (command == "full") w.Fullscreen = true;
            if (command == "leave") w.StopPlaying();
            if (command == "pause") player!.Mpv!.TogglePause();
            var answer = "";
            try
            {
                if (command == "tracks") { player!.Overlay.MenuStays = true; player.Overlay.OpenTracks(); }
                if (command.StartsWith("click ")) Click(player!.Overlay.Menu ?? throw new InvalidOperationException("Menu jest zamknięte"), command[6..]);
                if (command.StartsWith("menu ")) SaveMenu((FrameworkElement?)player!.Overlay.Menu ?? throw new InvalidOperationException("Menu jest zamknięte"), command[5..]);
            }
            catch (Exception e) { answer = command + ": " + e; }
            if (command == "channel") Player.PlayerView.OpenChannel(new Item { Id = "c0", Name = "Kanał Pierwszy", Type = "TvChannel" });
            File.WriteAllText(file + ".tmp", answer != "" ? answer : ((w.Layer as FrameworkElement)?.Margin.Top ?? -1).ToString());
            File.Move(file + ".tmp", file + ".ok", true);
        }
    }

    static void SaveMenu(FrameworkElement menu, string path)
    {
        var bitmap = new RenderTargetBitmap((int)menu.ActualWidth, (int)menu.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(menu);
        using var f = File.Create(path);
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } }.Save(f);
    }

    static void SaveArt(string path)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var row = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Children = { new Aurora { Width = 330, Height = 640, ShowPlay = true, Horizon = .68 }, new Aurora { Width = 1140, Height = 640 } } };
        row.Arrange(new Rect(0, 0, 1470, 640)); row.Measure(new Size(1470, 640)); row.Arrange(new Rect(0, 0, 1470, 640));
        var bitmap = new RenderTargetBitmap(1470, 640, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(row);
        using (var f = File.Create(path)) new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } }.Save(f);
        File.WriteAllText(path + ".txt", clock.ElapsedMilliseconds + " ms");
    }

    static void SaveIcon(string path)
    {
        var images = new[] { 16, 24, 32, 48, 64, 128, 256 }.Select(size =>
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRoundedRectangle(new LinearGradientBrush(Ui.Hex("#1B1440"), Ui.Hex("#07061C"), 90), null, new Rect(0, 0, size, size), size * .22, size * .22);
                var h = size * .54;
                dc.PushTransform(new TranslateTransform((size - h * LogoMark.Ratio) / 2, (size - h) / 2));
                LogoMark.Draw(dc, new Size(h * LogoMark.Ratio, h));
            }
            var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var png = new MemoryStream();
            new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } }.Save(png);
            return (Size: size, Data: png.ToArray());
        }).ToList();
        using var w = new BinaryWriter(File.Create(path));
        foreach (var v in new ushort[] { 0, 1, (ushort)images.Count }) w.Write(v);
        var at = 6 + 16 * images.Count;
        foreach (var (size, data) in images)
        {
            w.Write((byte)(size % 256)); w.Write((byte)(size % 256)); w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)32); w.Write((uint)data.Length); w.Write((uint)at);
            at += data.Length;
        }
        foreach (var (_, data) in images) w.Write(data);
    }
}
#endif
