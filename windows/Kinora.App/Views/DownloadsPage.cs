using System.Windows;
using System.Windows.Controls;
using Kinora.App.Player;
using Kinora.Core;

namespace Kinora.App.Views;

class DownloadsPage : Page
{
    readonly StackPanel list = new();
    readonly Dictionary<Download, (DownloadState State, ContentControl Host, TextBlock Text, ContentControl Bar)> rows = [];

    public DownloadsPage()
    {
        Content = Ui.Scroll(Ui.Column(22, Heading(S.T("downloads")), list).Set(p => p.Margin = Inset));
        Loaded += (_, _) => Shell.DownloadsChanged += Sync;
        Unloaded += (_, _) => Shell.DownloadsChanged -= Sync;
    }

    public override void Shown() { rows.Clear(); list.Children.Clear(); Sync(); }

    void Sync()
    {
        if (Shell.Session == null) return;
        var items = Shell.Downloads.For(Session.Profile);
        if (items.Count != rows.Count || items.Any(d => !rows.TryGetValue(d, out var r) || r.State != d.State))
        {
            rows.Clear();
            list.Children.Clear();
            if (items.Count == 0) list.Children.Add(Ui.Message("download", S.T("downloadsempty")));
            foreach (var d in items) list.Children.Add(Row(d));
        }
        foreach (var d in items) { rows[d].Text.Text = Status(d); rows[d].Bar.Content = d.State == DownloadState.Done || d.Total == 0 ? null : Ui.Progress(d.Received * 100.0 / d.Total, 7); }
    }

    static string Size(long bytes) => bytes >= 1L << 30 ? $"{bytes / (double)(1L << 30):0.0} GB" : $"{bytes / (1 << 20)} MB";
    static string Status(Download d) => d.State switch
    {
        DownloadState.Done => Size(d.Total) + (d.PositionTicks > 0 ? "  •  " + S.T("resumefrom", Format.Time(d.PositionTicks / Format.TicksPerSecond)) : ""),
        DownloadState.Failed => S.T(d.Error ?? "network"),
        DownloadState.Queued => S.T("queued"),
        var s => (s == DownloadState.Paused ? S.T("paused") + "  •  " : "") + $"{Size(d.Received)} / {(d.Total > 0 ? Size(d.Total) : "…")}",
    };

    FrameworkElement Row(Download d)
    {
        var text = Ui.Text(Status(d), 15, null, d.State == DownloadState.Failed ? Ui.Solid("#FF8BA0") : Ui.Res("Muted"));
        var bar = new ContentControl { Focusable = false, MaxWidth = 520, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        var actions = Ui.Row(10,
            d.State == DownloadState.Done ? Ui.Round("play", S.T("play"), () => PlayerView.OpenLocal(d), 46, "Primary") : null,
            d.State is DownloadState.Queued or DownloadState.Running ? Ui.Round("pause", S.T("pause"), () => Shell.Downloads.Pause(d), 46) : null,
            d.State is DownloadState.Paused or DownloadState.Failed ? Ui.Round("download", S.T(d.State == DownloadState.Failed ? "retry" : "resume"), () => Shell.Downloads.Resume(d), 46) : null,
            Ui.Round("trash", S.T("remove"), () => Shell.Ask(S.T("removeask", d.Item.Label), S.T("remove"), () => Shell.Downloads.Remove(d)), 46));
        rows[d] = (d.State, bar, text, bar);
        var picture = Pictures.Cover(10, 320, d.Backdrop, d.Poster, Api.Backdrop(d.Item, 800)).Size(150, 84);
        var middle = Ui.Column(6, Ui.Text(d.Item.Label, 18, FontWeights.SemiBold), text, bar).Set(c => { c.VerticalAlignment = VerticalAlignment.Center; c.Margin = new(18, 0, 18, 0); });
        var line = Ui.Between(middle, actions);
        DockPanel.SetDock(picture, Dock.Left);
        line.Children.Insert(0, picture);
        return Ui.Tile(line.Margin(12, 12, 18, 12)).Margin(0, 0, 0, 12);
    }
}
