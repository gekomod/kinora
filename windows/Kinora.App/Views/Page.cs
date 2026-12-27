using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Kinora.App.Player;
using Kinora.Core;

namespace Kinora.App.Views;

/// <summary>Podstawa ekranów: wczytywanie, błąd z ponowieniem, wspólne kafle.</summary>
abstract class Page : ContentControl
{
    protected static MainWindow Shell => MainWindow.Shell;
    protected static Session Session => Shell.Session!;
    protected static JellyfinClient Api => Session.Api;
    protected static readonly Thickness Inset = new(30, 14, 25, 28);

    protected Page() => Focusable = false;

    /// <summary>Strona z obrazem sięgającym pod menu; sama odsuwa treść o Shell.MenuWidth.</summary>
    public virtual bool Wide => false;
    /// <summary>Menu zwinęło się albo rozwinęło.</summary>
    public virtual void MenuChanged() { }

    /// <summary>Wywoływane przy każdym pokazaniu, także po powrocie z odtwarzacza.</summary>
    public virtual void Shown() { }

    protected void Load(ContentControl host, Func<Task<UIElement?>> build)
    {
        host.Focusable = false;
        async void Run()
        {
            host.Content = ((FrameworkElement)Ui.Spinner()).Margin(0, 60, 0, 60);
            await Fill(host, build, Run);
        }
        Run();
    }

    /// <summary>Odświeża bez kręciołka; przy błędzie zostaje stara treść.</summary>
    protected static async Task Fill(ContentControl host, Func<Task<UIElement?>> build, Action retry)
    {
        var session = Shell.Session;
        try
        {
            var view = await build();
            if (Shell.Session == session) host.Content = view;
        }
        catch (HttpError e) when (e.Code == 401) { if (Shell.Session == session) Shell.Expired(); }
        catch (Exception e) when (Session.IsNetwork(e))
        {
            host.Content = Ui.Message("server", S.T("errnet"), Ui.Pill("Primary", null, S.T("retry"), () => { retry(); if (Session.Views.Count == 0) Shell.RetryViews(); }, 46),
                Ui.Pill("Ghost", "download", S.T("godownloads"), () => Shell.Open(new DownloadsPage(), "downloads"), 46));
        }
    }

    /// <summary>Akcja na serwerze (ulubione, obejrzane) z komunikatem przy błędzie.</summary>
    public static async Task<bool> Try(Func<Task> action)
    {
        try { await action(); return true; }
        catch (HttpError e) when (e.Code == 401) { Shell.Expired(); }
        catch (Exception e) when (Session.IsNetwork(e)) { Shell.Toast(S.T("errnet")); }
        return false;
    }

    protected static UIElement Heading(string text, params UIElement?[] right)
    {
        var back = Ui.Round("left", S.T("back"), Shell.Back, 42);
        back.Margin = new(0, 0, 16, 0);
        // Dopiero po pokazaniu wiadomo, czy jest dokąd wracać.
        back.Loaded += (_, _) => back.Visibility = Shell.CanGoBack ? Visibility.Visible : Visibility.Collapsed;
        var title = Ui.Row(0, back, Ui.Text(text, 32, FontWeights.Bold));
        return right.Length == 0 ? title.Set(t => t.Height = 46) : Ui.Between(title, right);
    }

    public static void OpenItem(Item item)
    {
        if (item.Type == "Person") Shell.Go(new PersonPage(item));
        else if (item.IsFolder) Shell.Go(new LibraryPage(item));
        else Shell.Go(new DetailPage(item));
    }

    /// <summary>Kafel z tłem i tytułem na dole, jak „Ostatnio dodane” na makiecie.</summary>
    public static Button TitleCard(Item item)
    {
        var name = item.Type == "Episode" ? item.SeriesName ?? item.Name : item.Name;
        var title = Ui.Wrap(name, 21, null, 2).Set(t => { t.FontFamily = Ui.Title; t.FontWeight = FontWeights.Bold; t.TextAlignment = TextAlignment.Center; });
        UIElement caption = Pictures.Logo(Api.Logo(item), title, 200, 62, HorizontalAlignment.Center);
        if (item.Type == "Episode") caption = Ui.Column(2, caption, Ui.Text($"S{item.ParentIndexNumber ?? 0}:O{item.IndexNumber ?? 0} {item.Name}", 14, null, Ui.Solid("#E0DCF2")).Align(HorizontalAlignment.Center));
        var shade = new Border { CornerRadius = new(16), Background = new LinearGradientBrush(new GradientStopCollection { new(Ui.Hex("#00040314"), .35), new(Ui.Hex("#D8040314"), .95) }, 90) };
        var watched = item.WatchedPercent() is { } p ? ((FrameworkElement)Ui.Progress(p, 6)).Margin(16, 0, 16, 8).Set(g => g.VerticalAlignment = VerticalAlignment.Bottom) : null;
        return Ui.Button("Card", Ui.Layers(Pictures.Cover(16, 640, Api.Backdrop(item, 800), Api.Poster(item)), shade, ((FrameworkElement)caption).Margin(16, 0, 16, 18).Set(c => c.VerticalAlignment = VerticalAlignment.Bottom), watched,
            item.IsNew(DateTimeOffset.Now) ? Ui.Badge(S.T("new"), 13).Margin(9.5, 7.5) : item.UserData.Played ? Seen() : null), () => OpenItem(item), double.NaN, 16, item.Label);
    }

    static Border Seen() => new() { Width = 28, Height = 28, CornerRadius = new(14), Background = Ui.Res("Violet"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(12), Child = Icons.Make("check", 15, null, 3) };

    /// <summary>Plakat z podpisem, do bibliotek.</summary>
    public static Button PosterCard(Item item)
    {
        var watched = item.WatchedPercent() is { } p ? ((FrameworkElement)Ui.Progress(p, 6)).Margin(12, 0, 12, 10).Set(g => g.VerticalAlignment = VerticalAlignment.Bottom) : null;
        var picture = Ui.Layers(Pictures.Cover(14, 400, item.Type == "Person" ? Api.ImageUrl(item.Id, "Primary", 400) : Api.Poster(item), Api.Backdrop(item, 800)), item.IsNew(DateTimeOffset.Now) ? Ui.Badge(S.T("new"), 11.5).Margin(9, 9) : item.UserData.Played ? Seen() : null, watched);
        var line = new Border { BorderBrush = Ui.Res("CardLine"), BorderThickness = new(1.2), CornerRadius = new(14) };
        var info = item.Type == "Episode" ? item.Label : item.ProductionYear?.ToString() ?? "";
        var grid = new Grid { RowDefinitions = { new(), new() { Height = GridLength.Auto } } };
        var top = Ui.Layers(picture, line);
        var text = Ui.Column(1, Ui.Text(item.Type == "Episode" ? item.SeriesName ?? "" : item.Name, 15.5, FontWeights.SemiBold), Ui.Text(info, 13.5, null, Ui.Res("Muted"))).Margin(4, 8, 4, 4);
        Grid.SetRow(text, 1);
        grid.Children.Add(top);
        grid.Children.Add(text);
        return Ui.Button("Button", grid, () => OpenItem(item), double.NaN, 14, item.Label).Set(b => (b.HorizontalContentAlignment, b.VerticalContentAlignment) = (HorizontalAlignment.Stretch, VerticalAlignment.Stretch));
    }

    /// <summary>Szeroki kafel „Kontynuuj oglądanie”.</summary>
    public static UIElement ResumeCard(Item item)
    {
        var total = item.RunTimeTicks ?? 0;
        var bar = new DockPanel { Height = 22 };
        var time = Ui.Text($"{Format.Duration(item.UserData.PlaybackPositionTicks)} / {Format.Duration(total)}", 14.6).Margin(18);
        DockPanel.SetDock(time, Dock.Right);
        bar.Children.Add(time);
        bar.Children.Add(Ui.Progress(item.WatchedPercent() ?? 0, 10));
        var shade = new Border { CornerRadius = new(16), Background = new LinearGradientBrush(new GradientStopCollection { new(Ui.Hex("#A0040314"), 0), new(Ui.Hex("#20040314"), .6), new(Ui.Hex("#60040314"), 1) }, 0) };
        // Kadr z filmu nie mówi, co to za film: logo, a bez niego tytuł.
        var episode = item.Type == "Episode";
        UIElement title = Pictures.Logo(Api.Logo(item), Ui.Text(item.SeriesName ?? item.Name, 19.5, FontWeights.Bold), 240, episode ? 32 : 46, HorizontalAlignment.Left);
        if (episode) title = Ui.Column(2, title, Ui.Text($"S{item.ParentIndexNumber ?? 0}:O{item.IndexNumber ?? 0} {item.Name}", 13.5, null, Ui.Solid("#E0DCF2")));
        var card = Ui.Button("Card", Ui.Layers(Pictures.Cover(16, 1000, Api.Backdrop(item, 1280), Api.Poster(item)), shade,
            ((FrameworkElement)title).Align(HorizontalAlignment.Left, VerticalAlignment.Top).Margin(20, 12, 80), bar.Margin(20, 0, 18, 9).Set(b => b.VerticalAlignment = VerticalAlignment.Bottom)), () => OpenItem(item), double.NaN, 16, item.Label);
        var play = Ui.Round("play", S.T("resume") + ": " + item.Label, () => PlayerView.Open(item, item.UserData.PlaybackPositionTicks), 41);
        (play.BorderBrush, play.Content, play.HorizontalAlignment, play.VerticalAlignment, play.Margin, play.ToolTip) = (Brushes.White, ((FrameworkElement)Icons.Make("play", 18)).Margin(3), HorizontalAlignment.Right, VerticalAlignment.Top, new(0, 13, 17, 0), S.T("resume"));
        play.BorderThickness = new(2);
        return Ui.Layers(card, play);
    }

    protected static FluidGrid Cards(IEnumerable<Item> items, int rows = int.MaxValue) { var g = new FluidGrid { MinItemWidth = 235, Gap = 15.5, ItemHeight = 179, MaxRows = rows }; foreach (var i in items) g.Children.Add(TitleCard(i)); return g; }
    public static FluidGrid Posters(IEnumerable<Item> items, int rows = int.MaxValue) { var g = new FluidGrid { MinItemWidth = 165, Gap = 16, Ratio = 1.82, MaxRows = rows }; foreach (var i in items) g.Children.Add(PosterCard(i)); return g; }
    protected static UIElement? Section(string title, IReadOnlyCollection<Item> items, Func<IEnumerable<Item>, UIElement> show) => items.Count == 0 ? null : Ui.Column(12, Ui.Header(title), show(items));
}

/// <summary>Pełna lista po „Zobacz wszystko”.</summary>
class ListPage : Page
{
    readonly ContentControl body = new();
    readonly Func<Task<List<Item>>> load;
    bool shown;
    public ListPage(string title, Func<Task<List<Item>>> load)
    {
        this.load = load;
        Content = Ui.Scroll(Ui.Column(22, Heading(title), body).Set(p => p.Margin = Inset));
    }
    public override void Shown()
    {
        if (shown) _ = Fill(body, Build, Shown); else Load(body, Build);
        shown = true;
    }
    async Task<UIElement?> Build() { var items = await load(); return items.Count == 0 ? Ui.Message("film", S.T("empty")) : Posters(items); }
}

class MyListPage : Page
{
    readonly ContentControl body = new();
    bool shown;
    public MyListPage() => Content = Ui.Scroll(Ui.Column(22, Heading(S.T("mylist")), body).Set(p => p.Margin = Inset));
    public override void Shown()
    {
        if (shown) _ = Fill(body, Build, Shown); else Load(body, Build);
        shown = true;
    }
    static async Task<UIElement?> Build() { var items = await Api.Favorites(); return items.Count == 0 ? Ui.Message("star", S.T("empty")) : Posters(items); }
}
