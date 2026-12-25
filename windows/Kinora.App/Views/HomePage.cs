using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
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
        var column = new StackPanel { Margin = new(0, 0, 0, 20) };
        if (featured.Result.Count > 0) column.Children.Add(new Hero(featured.Result));
        var inner = new StackPanel { Margin = new(29, featured.Result.Count > 0 ? 0 : 14, 21, 0) };
        inner.Children.Add(tiles);
        inner.Children.Add(resume);
        if (latest.Result.Count > 0)
            inner.Children.Add(Ui.Column(7, Ui.Header(S.T("latest"), S.T("seeall2"), () => Shell.Go(new ListPage(S.T("latest"), () => Api.Latest(null, 100)))), Cards(latest.Result, 1)).Margin(0, 16));
        if (featured.Result.Count + watching.Result.Count + latest.Result.Count == 0) inner.Children.Add(Ui.Message("film", S.T("empty")));
        column.Children.Add(inner);
        return Ui.Scroll(column);
    }

    static UIElement? ResumeRow(List<Item> items)
    {
        if (items.Count == 0) return null;
        var grid = new FluidGrid { MinItemWidth = 480, Gap = 16, ItemHeight = 99, MaxRows = 1 };
        foreach (var i in items) grid.Children.Add(ResumeCard(i));
        return Ui.Column(7, Ui.Header(S.T("continue"), S.T("seeall"), () => Shell.Go(new ListPage(S.T("continue"), () => Api.Resume(100)))), grid).Margin(0, 14);
    }

    public void ViewsReady()
    {
        var grid = new FluidGrid { MinItemWidth = 120, Gap = 0, ItemHeight = 72, Stretch = true, Margin = new(44, 0, 60, 0) };
        void Add(string icon, string name, Action go)
        {
            var pink = new LinearGradientBrush(Ui.Hex("#FFB8FF"), Ui.Hex("#B565F4"), 90);
            var label = Ui.Text(name, 15.6).Align(HorizontalAlignment.Center);
            var button = Ui.Button("Button", Ui.Column(4, ((FrameworkElement)Icons.Make(icon, 36, pink, 1.7)).Align(HorizontalAlignment.Center), label), go, 72, 14, name);
            var line = new Rectangle { Width = 1.2, Height = 50, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false, Fill = new LinearGradientBrush(new GradientStopCollection { new(Ui.Hex("#003A3560"), 0), new(Ui.Hex("#FF3A3560"), .5), new(Ui.Hex("#003A3560"), 1) }, 90), Visibility = grid.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed };
            grid.Children.Add(Ui.Layers(button.Margin(8, 0, 8), line));
        }
        foreach (var v in Session.Views) Add(Session.IconFor(v), v.Name, () => Shell.Open(new LibraryPage(v), v.Id));
        if (Session.HasLiveTv) Add("live", S.T("livetv"), () => Shell.Open(new LiveTvPage(), "livetv"));
        tiles.Content = grid.Children.Count > 0 ? grid : null;
    }
}

/// <summary>Świetlna fala pod banerem: z lewej opada, z prawej się wznosi.</summary>
class Wave : FrameworkElement
{
    /// <summary>Wysokość samego banera; poniżej jest już tylko poświata.</summary>
    public double Edge { get; set; }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight, e = Edge;
        if (w <= 0) return;
        Geometry Shape(FormattableString path) => Geometry.Parse(FormattableString.Invariant(path));
        double left = Math.Min(330, w * .3), right = w * .57;
        FormattableString fall = $"M0,{e - 60} C{left * .3},{e - 36} {left * .62},{e - 8} {left},{e}";
        FormattableString rise = $"M{right},{e} C{right + (w - right) * .2},{e - 14} {right + (w - right) * .36},{e - 38} {right + (w - right) * .56},{e - 40} S{w - 50},{e - 48} {w},{e - 74}";
        // Obraz kończy się na fali.
        var under = Shape($"{FormattableString.Invariant(rise)} V{e + 1} H{right} Z");
        dc.DrawGeometry(Ui.Solid("#0B0C20"), null, under);
        dc.DrawEllipse(new RadialGradientBrush(Ui.Hex("#706A2BD0"), Ui.Hex("#006A2BD0")), null, new Point(50, e - 70), 110, 170);
        // Poświata tylko pod falą; dalej od krawędzi okna sama gaśnie.
        void Glow(FormattableString line, double x, double y, double width, double height, string color)
        {
            var path = FormattableString.Invariant(line);
            dc.PushClip(Shape($"{path} {(x > 0 ? "" : FormattableString.Invariant($"H{w}"))} V{h} H0 {(x > 0 ? FormattableString.Invariant($"V{e}") : "")} Z"));
            dc.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new(Ui.Hex("#F0" + color), 0), new(Ui.Hex("#90" + color), .4), new(Ui.Hex("#00" + color), 1) }), null, new Point(x, y), width, height);
            dc.Pop();
        }
        Glow(fall, 0, e - 40, left * 1.5, 135, "5A28A8");
        Glow(rise, w, e - 70, (w - right) * 1.05, 165, "6A2CC0");
        // Końce fali gasną, a środek świeci.
        Brush Along(byte alpha, string color, bool rising)
        {
            var c = Ui.Hex(color);
            Color A(double k) => Color.FromArgb((byte)(alpha * k), c.R, c.G, c.B);
            return rising ? new LinearGradientBrush(new GradientStopCollection { new(A(0), 0), new(A(.5), .3), new(A(1), .62), new(A(.8), 1) }, new Point(right, 0), new Point(w, 0)) { MappingMode = BrushMappingMode.Absolute }
                : new LinearGradientBrush(new GradientStopCollection { new(A(.75), 0), new(A(1), .35), new(A(.4), .7), new(A(0), 1) }, new Point(0, 0), new Point(left, 0)) { MappingMode = BrushMappingMode.Absolute };
        }
        foreach (var rising in new[] { false, true })
        {
            var line = Shape(rising ? rise : fall);
            foreach (var (width, alpha, color) in new[] { (34.0, 14, "#8A35F0"), (20.0, 26, "#8A35F0"), (11.0, 48, "#9A3BFA"), (5.0, 110, "#B050FF"), (1.8, 235, "#E3A0FF") })
                dc.DrawGeometry(null, new Pen(Along((byte)alpha, color, rising), width) { StartLineCap = PenLineCap.Flat }, line);
            // Cieńsze smugi obok głównej linii.
            foreach (var (shift, alpha) in new[] { (7.0, 60), (13.0, 34) })
            {
                dc.PushTransform(new TranslateTransform(0, shift));
                dc.DrawGeometry(null, new Pen(Along((byte)alpha, "#A040FF", rising), 1.2), line);
                dc.Pop();
            }
        }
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
        Height = 403;
        Children.Add(slide);
        if (items.Count > 1)
        {
            Button Arrow(string icon, string name, int step, HorizontalAlignment side)
            {
                var b = Ui.Round(icon, S.T(name), () => Show(index + step), 42);
                (b.HorizontalAlignment, b.Margin, b.BorderBrush) = (side, new(22, 141, 28, 0), Brushes.Transparent);
                (b.VerticalAlignment, b.Background) = (VerticalAlignment.Top, Ui.Solid("#C01A1B33"));
                b.Content = Icons.Make(icon, 24, null, 2.7);
                return b;
            }
            Children.Add(Arrow("left", "previous", -1, HorizontalAlignment.Left));
            Children.Add(Arrow("right", "next", 1, HorizontalAlignment.Right));
            Children.Add(dots.Align(HorizontalAlignment.Center, VerticalAlignment.Bottom).Margin(0, 0, 30, 28.5));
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
            var dot = Ui.Button("Button", new Border { Width = 31, Height = 5, CornerRadius = new(2.5), Background = Ui.Solid(i == index ? "#F0C8FF" : "#5E5988"), Effect = i == index ? new System.Windows.Media.Effects.DropShadowEffect { Color = Ui.Hex("#C050FF"), BlurRadius = 10, ShadowDepth = 0 } : null }, () => Show(n), 16, 6, items[i].Name);
            dot.Width = 40.6;
            dots.Children.Add(dot);
        }
    }

    static UIElement Slide(Item item)
    {
        // Obraz zajmuje prawą część i przechodzi w ciemne tło po lewej.
        var picture = Pictures.Cover(0, 1700, Api.Backdrop(item));
        var shade = new Border { Background = new LinearGradientBrush(new GradientStopCollection { new(Ui.Hex("#060813"), 0), new(Ui.Hex("#FA060813"), .2), new(Ui.Hex("#B0060813"), .34), new(Ui.Hex("#00060813"), .56) }, 0) };
        var foot = new Border { Background = new LinearGradientBrush(new GradientStopCollection { new(Ui.Hex("#00060813"), .72), new(Ui.Hex("#D0080A1A"), .93), new(Ui.Hex("#0A0B1C"), 1) }, 90) };
        var title = Ui.Wrap(item.Name, 52, null, 2).Set(t => { (t.FontFamily, t.FontWeight, t.FontStyle, t.LineHeight, t.LineStackingStrategy, t.MaxHeight) = (Ui.Title, FontWeights.Bold, FontStyles.Italic, 50, LineStackingStrategy.BlockLineHeight, 104); t.MaxWidth = 460; t.HorizontalAlignment = HorizontalAlignment.Left; });
        if (item.Name.Length > 22) (title.FontSize, title.LineHeight, title.MaxHeight, title.MaxWidth) = (36, 40, 84, 640);
        var line = string.Join("   •   ", item.Genres.Take(2).Append(item.ProductionYear?.ToString() ?? "").Where(t => t != ""));
        var badges = Ui.Row(18, [.. item.Badges().Select(Ui.Quality)]);
        var add = Ui.Round(item.UserData.IsFavorite ? "check" : "plus", S.T("addlist"), () => { }, 52);
        add.Click += async (_, _) =>
        {
            var on = !item.UserData.IsFavorite;
            if (!await Page.Try(() => Api.SetFavorite(item.Id, on))) return;
            item.UserData.IsFavorite = on;
            add.Content = Icons.Make(on ? "check" : "plus", 26, null, 2.6);
            add.ToolTip = S.T(on ? "removelist" : "addlist");
        };
        var watch = Ui.Button("Primary", Ui.Row(17, Icons.Make("play", 23), Ui.Text(S.T("watch"), 17.3, FontWeights.SemiBold)), () => PlayerView.OpenAny(item), 50, 25, S.T("watch"));
        watch.Width = 209;
        var trailer = Ui.Button("Ghost", Ui.Row(18, Icons.Make("playcircle", 27, null, 1.8), Ui.Text(S.T("trailer"), 17)), () => TrailerView.Open(item), 50, 25, S.T("trailer"));
        trailer.Width = 180;
        var info = new StackPanel { Margin = new(97, 28, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, MaxWidth = 700 };
        info.Children.Add(Ui.Badge(S.T("premiere"), 14.8).Set(b => b.Visibility = item.ProductionYear == DateTime.Now.Year ? Visibility.Visible : Visibility.Hidden));
        info.Children.Add(((FrameworkElement)Pictures.Logo(Api.Logo(item), title, 420, 100, HorizontalAlignment.Left)).Margin(0, 14).Set(l => l.MinHeight = 50));
        info.Children.Add(Ui.Text(line, 16.2).Margin(0, 3));
        if (badges.Children.Count > 0) info.Children.Add(badges.Margin(0, 17));
        info.Children.Add(Ui.Wrap(item.Overview ?? "", 15.6, Ui.Solid("#ECEAF8"), 2).Set(t => { t.MaxWidth = 390; t.HorizontalAlignment = HorizontalAlignment.Left; t.LineHeight = 23.7; t.MaxHeight = 48; }).Margin(0, 17));
        info.Children.Add(Ui.Row(19.5, watch, trailer, add).Margin(0, 14));
        var click = new Border { Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand };
        click.MouseLeftButtonUp += (_, _) => Page.OpenItem(item);
        return Ui.Layers(picture, shade, foot, new Wave { Edge = 403, Height = 500, Margin = new(0, 0, 0, -97), VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false }, click, info);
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
