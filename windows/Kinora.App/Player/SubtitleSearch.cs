using System.Windows;
using System.Windows.Controls;
using Kinora.Core;

namespace Kinora.App.Player;

/// <summary>Szukanie napisów przez serwer. Szuka od razu: w preferowanym języku napisów, a bez niego w języku aplikacji.</summary>
class SubtitleSearch : ContentControl
{
    static readonly string[] Languages = ["pl", "en", "de"];
    readonly PlayerView player;
    readonly Action close;
    readonly StackPanel languages = Ui.Row(8);
    readonly ContentControl body = new() { Focusable = false };
    string language;
    // Odpowiedź na poprzednie pytanie nie może nadpisać nowszego.
    int run;
    bool downloading;

    public SubtitleSearch(PlayerView player, Action close)
    {
        (this.player, this.close, Focusable) = (player, close, false);
        var preferred = MainWindow.Shell.Settings.Subtitles;
        language = Languages.Contains(preferred) ? preferred : S.Language;
        Content = Ui.Column(14, Ui.Text(S.T("findsubs"), 17, FontWeights.Bold), languages, body).Margin(18, 16, 18, 16).Set(c => c.Width = 520);
        Search();
    }

    void Message(string text) => body.Content = Ui.Wrap(text, 15.5, Ui.Res("Muted")).Margin(0, 8, 0, 8);
    void Failed(Exception e) => Message(S.T(e is HttpError { Code: 403 } ? "subsdenied" : "errnet"));

    async void Search()
    {
        var mine = ++run;
        languages.Children.Clear();
        foreach (var l in Languages)
            languages.Children.Add(Ui.Pill(l == language ? "Primary" : "Ghost", null, S.T(l), () => { if (downloading) return; language = l; Search(); }, 38).Margin(0, 0, 8));
        body.Content = Ui.Spinner(40);
        try
        {
            var found = await player.FindSubtitles(language);
            if (mine == run) Show(found);
        }
        catch (Exception e) when (Session.IsNetwork(e)) { if (mine == run) Failed(e); }
    }

    void Show(List<RemoteSubtitle> found)
    {
        if (found.Count == 0) { Message(S.T("subsnone")); return; }
        var list = Ui.Column(2);
        foreach (var s in found)
        {
            string?[] details = [s.IsHashMatch == true ? S.T("subsmatch") : null, s.DownloadCount is { } n ? S.T("subscount", n.ToString("N0")) : null];
            var text = string.Join("  •  ", details.OfType<string>());
            var b = Ui.Button("Button", Ui.Column(2, Ui.Text(s.Name, 15.5), text == "" ? null : Ui.Text(text, 13, null, Ui.Res("Muted"))), () => Pick(s), 56, 8, s.Name);
            (b.HorizontalContentAlignment, b.Padding, b.ToolTip) = (HorizontalAlignment.Stretch, new(14, 0, 12, 0), s.Name);
            list.Children.Add(b);
        }
        body.Content = Ui.Scroll(list).Set(s => s.MaxHeight = 300);
    }

    async void Pick(RemoteSubtitle subtitle)
    {
        if (downloading) return;
        downloading = true;
        body.Content = Ui.Column(12, Ui.Spinner(40), Ui.Text(S.T("subsloading"), 15.5).Align(HorizontalAlignment.Center));
        try
        {
            if (await player.AddSubtitle(subtitle)) close(); else Message(S.T("subsmissing"));
        }
        catch (Exception e) when (Session.IsNetwork(e)) { Failed(e); }
        finally { downloading = false; }
    }
}
