using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Kinora.App.Player;
using Kinora.Core;
using Kinora.Shared;

namespace Kinora.App.Views;

class HomePage : Page
{
    readonly ContentControl body = new(), tiles = new() { Focusable = false }, resume = new() { Focusable = false };
    bool loaded;

    public HomePage() => Content = body;

    public override void Shown()
    {
        if (!loaded) { loaded = true; Load(body, Build); }
        // Po obejrzeniu filmu pasek postępu ma być aktualny.
        else if (resume.Content != null || resume.IsLoaded) _ = RefreshResume();
    }

    async Task RefreshResume() { try { resume.Content = ResumeRow(await Api.Resume()); } catch (Exception e) when (Session.IsNetwork(e)) { } }

    async Task<UIElement?> Build()
    {
        var featured = Api.Featured();
        var watching = Api.Resume();
        var latest = Api.Latest(null, 20);
        await Task.WhenAll(featured, watching, latest);
        ViewsReady();
        resume.Content = ResumeRow(watching.Result);
        var column = new StackPanel { Margin = new(14, 14, 15, 24) };
        if (featured.Result.Count > 0) column.Children.Add(new Hero(featured.Result));
        var inner = new StackPanel { Margin = new(17, 12, 9, 0) };
        inner.Children.Add(tiles);
        inner.Children.Add(resume);
        if (latest.Result.Count > 0)
            inner.Children.Add(Ui.Column(9, Ui.Header(S.T("latest"), S.T("seeall2"), () => Shell.Go(new ListPage(S.T("latest"), () => Api.Latest(null, 100)))), Cards(latest.Result, 1)).Margin(0, 14));
        if (featured.Result.Count + watching.Result.Count + latest.Result.Count == 0) inner.Children.Add(Ui.Message("film", S.T("empty")));
        column.Children.Add(inner);
        return Ui.Scroll(column);
    }

    static UIElement? ResumeRow(List<Item> items)
    {
        if (items.Count == 0) return null;
        var grid = new FluidGrid { MinItemWidth = 480, Gap = 20, ItemHeight = 104, MaxRows = 1 };
        foreach (var i in items) grid.Children.Add(ResumeCard(i));
        return Ui.Column(8, Ui.Header(S.T("continue"), S.T("seeall"), () => Shell.Go(new ListPage(S.T("continue"), () => Api.Resume(100)))), grid).Margin(0, 15);
    }

    public void ViewsReady()
    {
        var grid = new FluidGrid { MinItemWidth = 150, Gap = 18.6, ItemHeight = 74, Stretch = true };
        void Add(string icon, string name, Action go)
        {
            var pink = new LinearGradientBrush(Ui.Hex("#E9A0FF"), Ui.Hex("#B45CFF"), 60);
            var label = Ui.Text(name, 16).Align(HorizontalAlignment.Center);
            grid.Children.Add(Ui.Button("Card", Ui.Layers(new Border { CornerRadius = new(16), Background = Ui.Res("TileBg") },
                Ui.Column(3, ((FrameworkElement)Icons.Make(icon, 34, pink, 1.6)).Align(HorizontalAlignment.Center), label).Align(HorizontalAlignment.Center)), go, double.NaN, 16, name));
        }
        foreach (var v in Session.Views) Add(Session.IconFor(v), v.Name, () => Shell.Open(new LibraryPage(v), v.Id));
        if (Session.HasLiveTv) Add("live", S.T("livetv"), () => Shell.Open(new LiveTvPage(), "livetv"));
        tiles.Content = grid.Children.Count > 0 ? grid : null;
    }
}

/// <summary>Baner z trzema tytułami, strzałkami i kreskami.</summary>
class Hero : Grid
{
    readonly List<Item> items;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(10) };
    readonly ContentControl slide = new() { Focusable = false };
    readonly StackPanel dots = Ui.Row(0);
    int index;

    public Hero(List<Item> items)
    {
        this.items = items;
        Height = 341;
        Children.Add(slide);
        Children.Add(new Border { CornerRadius = new(20), BorderThickness = new(1.4), IsHitTestVisible = false, BorderBrush = new LinearGradientBrush(new GradientStopCollection { new(Ui.Hex("#5A4E96"), 0), new(Ui.Hex("#6A3FB0"), .6), new(Ui.Hex("#D25CFF"), 1) }, 90) });
        if (items.Count > 1)
        {
            Button Arrow(string icon, string name, int step, HorizontalAlignment side)
            {
                var b = Ui.Round(icon, S.T(name), () => Show(index + step), 52);
                (b.HorizontalAlignment, b.Margin, b.BorderBrush) = (side, new(15, 0, 13, 22), Ui.Solid("#3A3660"));
                b.Content = Icons.Make(icon, 28, null, 2.4);
                return b;
            }
            Children.Add(Arrow("left", "previous", -1, HorizontalAlignment.Left));
            Children.Add(Arrow("right", "next", 1, HorizontalAlignment.Right));
            Children.Add(dots.Align(HorizontalAlignment.Center, VerticalAlignment.Bottom).Margin(0, 0, 0, 14));
        }
        timer.Tick += (_, _) => Show(index + 1);
        MouseEnter += (_, _) => timer.Stop();
        MouseLeave += (_, _) => timer.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible && items.Count > 1) timer.Start(); else timer.Stop(); };
        Unloaded += (_, _) => timer.Stop();
        Show(0);
    }

    static JellyfinClient Api => MainWindow.Shell.Session!.Api;

    void Show(int to)
    {
        index = (to + items.Count) % items.Count;
        if (timer.IsEnabled) { timer.Stop(); timer.Start(); }
        slide.Content = Slide(items[index]);
        slide.BeginAnimation(OpacityProperty, new DoubleAnimation(.25, 1, TimeSpan.FromMilliseconds(260)));
        dots.Children.Clear();
        for (var i = 0; i < items.Count; i++)
        {
            var n = i;
            var dot = Ui.Button("Button", new Border { Width = 36, Height = 5, CornerRadius = new(2.5), Background = i == index ? Brushes.White : Ui.Solid("#7D74A8") }, () => Show(n), 16, 6, items[i].Name);
            dot.Width = 46;
            dots.Children.Add(dot);
        }
    }

    static UIElement Slide(Item item)
    {
        // Obraz zajmuje prawą część i przechodzi w ciemne tło po lewej.
        var picture = Pictures.Cover(20, 1700, Api.Backdrop(item));
        var shade = new Border { CornerRadius = new(20), Background = new LinearGradientBrush(new GradientStopCollection { new(Ui.Hex("#F5020318"), 0), new(Ui.Hex("#D8020318"), .3), new(Ui.Hex("#00020318"), .66) }, 0) };
        Border Glow(double x, string color) => new() { CornerRadius = new(20), Background = new RadialGradientBrush(Ui.Hex(color), Ui.Hex("#00" + color[3..])) { Center = new(x, 1.12), GradientOrigin = new(x, 1.12), RadiusX = .38, RadiusY = .5 } };

        var title = Ui.Wrap(item.Name, 49, null, 2).Set(t => { (t.FontFamily, t.FontWeight, t.FontStyle, t.LineHeight, t.LineStackingStrategy, t.MaxHeight) = (Ui.Title, FontWeights.Bold, FontStyles.Italic, 50, LineStackingStrategy.BlockLineHeight, 104); t.MaxWidth = 420; t.HorizontalAlignment = HorizontalAlignment.Left; });
        if (item.Name.Length > 22) (title.FontSize, title.LineHeight, title.MaxHeight, title.MaxWidth) = (36, 40, 84, 640);
        var facts = Ui.Row(12);
        var line = string.Join("   •   ", item.Genres.Take(2).Append(item.ProductionYear?.ToString() ?? "").Where(t => t != ""));
        facts.Children.Add(Ui.Text(line, 17.5));
        foreach (var (b, i) in item.Badges().Select((b, i) => (b, i))) facts.Children.Add(Ui.Quality(b).Margin(i == 0 ? 40 : 14));
        var add = Ui.Round(item.UserData.IsFavorite ? "check" : "plus", S.T("addlist"), () => { }, 56);
        add.Click += async (_, _) =>
        {
            var on = !item.UserData.IsFavorite;
            if (!await Page.Try(() => Api.SetFavorite(item.Id, on))) return;
            item.UserData.IsFavorite = on;
            add.Content = Icons.Make(on ? "check" : "plus", 26, null, 2.6);
            add.ToolTip = S.T(on ? "removelist" : "addlist");
        };
        var watch = Ui.Button("Primary", Ui.Row(17, Icons.Make("play", 23), Ui.Text(S.T("watch"), 18.5, FontWeights.SemiBold)), () => PlayerView.OpenAny(item), 50, 25, S.T("watch"));
        watch.Width = 239;
        var trailer = Ui.Button("Ghost", Ui.Row(18, Icons.Make("playcircle", 29, null, 1.7), Ui.Text(S.T("trailer"), 18)), () => TrailerView.Open(item), 50, 25, S.T("trailer"));
        trailer.Width = 191;
        var info = new StackPanel { Margin = new(105, 22, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, MaxWidth = 700 };
        info.Children.Add(Ui.Badge(S.T("premiere"), 15).Set(b => b.Visibility = item.ProductionYear == DateTime.Now.Year ? Visibility.Visible : Visibility.Hidden));
        info.Children.Add(((FrameworkElement)Pictures.Logo(Api.Logo(item), title, 420, 100, HorizontalAlignment.Left)).Margin(0, 10).Set(l => l.MinHeight = 60));
        info.Children.Add(facts.Margin(1, 0));
        info.Children.Add(Ui.Wrap(item.Overview ?? "", 16.5, Ui.Solid("#ECEAF8"), 2).Set(t => { t.MaxWidth = 520; t.HorizontalAlignment = HorizontalAlignment.Left; t.LineHeight = 21; t.MaxHeight = 43; }).Margin(1, 12));
        info.Children.Add(Ui.Row(20, watch, trailer, add).Margin(4, 11));
        var click = new Border { Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand };
        click.MouseLeftButtonUp += (_, _) => Page.OpenItem(item);
        return Ui.Layers(picture, shade, Glow(0, "#E0A02BF5"), Glow(1, "#A08A2BF5"), click, info);
    }
}

class DiscoverPage : Page
{
    readonly ContentControl body = new();
    bool loaded;
    public DiscoverPage() => Content = body;
    public override void Shown() { if (!loaded) { loaded = true; Load(body, Build); } }
    async Task<UIElement?> Build()
    {
        var next = Api.NextUp();
        var forYou = Api.Suggestions();
        var random = Api.Featured(20);
        await Task.WhenAll(next, forYou, random);
        var parts = new[] { Section(S.T("nextup"), next.Result, i => Cards(i, 1)), Section(S.T("foryou"), forYou.Result, i => Cards(i, 2)), Section(S.T("random"), random.Result, i => Posters(i, 2)) };
        if (parts.All(p => p == null)) return Ui.Message("compass", S.T("empty"));
        return Ui.Scroll(Ui.Column(26, [Heading(S.T("discover")), .. parts]).Set(p => p.Margin = Inset));
    }
}

/// <summary>Kafle bibliotek, gdy menu jest zwinięte do ikon.</summary>
class LibrariesPage : Page
{
    readonly ContentControl body = new();
    public LibrariesPage() => Content = Ui.Scroll(Ui.Column(22, Heading(S.T("library")), body).Set(p => p.Margin = Inset));
    public override void Shown() => Load(body, async () =>
    {
        if (Session.Views.Count == 0) await Session.Refresh();
        var grid = new FluidGrid { MinItemWidth = 220, ItemHeight = 110 };
        foreach (var v in Session.Views)
            grid.Children.Add(Ui.Button("Card", Ui.Layers(new Border { CornerRadius = new(16), Background = Ui.Res("TileBg") }, Ui.Row(14, Icons.Make(Session.IconFor(v), 34, Ui.Solid("#D79BFF"), 1.6), Ui.Text(v.Name, 19)).Align(HorizontalAlignment.Center)), () => Shell.Go(new LibraryPage(v)), double.NaN, 16, v.Name));
        return grid;
    });
}
