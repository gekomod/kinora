using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Kinora.App.Player;
using Kinora.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Kinora.App.Views;

/// <summary>Zwiastun z YouTube w WebView2; bez niego otwiera się przeglądarka.</summary>
class TrailerView : ContentControl, ILayer, IDisposable
{
    const string Host = "https://gekomod.github.io/kinora/";
    static MainWindow Shell => MainWindow.Shell;
    readonly WebView2 web = new();
    readonly string id;

    TrailerView(string id, string title)
    {
        this.id = id;
        Focusable = false;
        var top = Ui.Between(Ui.Text(title, 20, FontWeights.SemiBold), Ui.Pill("Ghost", null, S.T("openyt"), () => { Browse(id); Shell.StopPlaying(); }, 40), Ui.Round("close", S.T("close"), Shell.StopPlaying, 40).Margin(12)).Margin(28, 14, 28, 14);
        var grid = new Grid { Background = System.Windows.Media.Brushes.Black, RowDefinitions = { new() { Height = GridLength.Auto }, new() } };
        Grid.SetRow(web, 1);
        grid.Children.Add(top);
        grid.Children.Add(web);
        Content = grid;
        _ = Start();
    }

    static void Browse(string id) => Process.Start(new ProcessStartInfo("https://www.youtube.com/watch?v=" + id) { UseShellExecute = true });

    public static async void Open(Item item)
    {
        if (Shell.Session is not { } session) return;
        Mouse.OverrideCursor = Cursors.Wait;
        Trailer? trailer;
        try { trailer = await Trailers.Find(session.Api, item, S.Language); } finally { Mouse.OverrideCursor = null; }
        if (Shell.Session != session) return;
        if (trailer == null) { Shell.Toast(S.T("notrailer")); return; }
        if (trailer.File != null) { PlayerView.OpenTrailer(item, trailer.File); return; }
        try { CoreWebView2Environment.GetAvailableBrowserVersionString(); }
        catch (WebView2RuntimeNotFoundException) { Browse(trailer.YouTube!); return; }
        Shell.Play(new TrailerView(trailer.YouTube!, item.Name + " – " + S.T("trailer")));
    }

    async Task Start()
    {
        try
        {
            var options = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
            await web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, Path.Combine(App.DataDir, "webview"), options));
            var core = web.CoreWebView2;
            (core.Settings.AreDevToolsEnabled, core.Settings.AreDefaultContextMenusEnabled, core.Settings.IsStatusBarEnabled) = (false, false, false);
            // Linki z odtwarzacza otwieramy w przeglądarce, a sama ramka nie wychodzi poza swoją stronę.
            core.NewWindowRequested += (_, e) => { e.Handled = true; if (e.Uri.StartsWith("https://")) Process.Start(new ProcessStartInfo(e.Uri) { UseShellExecute = true }); };
            // YouTube wymaga strony https, a trailer.html zgłasza stan tylko ramce nadrzędnej, więc osadzamy ją w ramce pod tym samym adresem.
            core.AddWebResourceRequestedFilter(Host + "windows-trailer", CoreWebView2WebResourceContext.Document);
            core.WebResourceRequested += (_, e) =>
            {
                var html = "<!DOCTYPE html><meta charset=utf-8><style>html,body,iframe{margin:0;width:100%;height:100%;border:0;background:#000;overflow:hidden}</style>" +
                    $"<iframe allow='autoplay; encrypted-media; fullscreen' src='trailer.html#v={id}'></iframe><script>addEventListener('message',e=>chrome.webview.postMessage(String(e.data)))</script>";
                e.Response = core.Environment.CreateWebResourceResponse(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(html)), 200, "OK", "Content-Type: text/html; charset=utf-8");
            };
            core.WebMessageReceived += (_, e) =>
            {
                var message = e.TryGetWebMessageAsString();
                if (message == "kinora:ended") Dispatcher.BeginInvoke(Shell.StopPlaying);
                if (message == "kinora:error") Dispatcher.BeginInvoke(() => { Browse(id); Shell.StopPlaying(); });
            };
            core.Navigate(Host + "windows-trailer");
        }
        catch (Exception e) when (e is WebView2RuntimeNotFoundException or System.Runtime.InteropServices.COMException or IOException or UnauthorizedAccessException) { Browse(id); Shell.StopPlaying(); }
        catch (Exception e) when (e is ObjectDisposedException or InvalidOperationException) { }
    }

    public bool Key(KeyEventArgs e) { if (e.Key != System.Windows.Input.Key.Escape) return false; Shell.StopPlaying(); return true; }
    public void Dispose() => web.Dispose();
}
