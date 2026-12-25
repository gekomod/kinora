using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Kinora.App.Player;
using Kinora.Core;

namespace Kinora.App.Views;

class LibraryPage : Page
{
    static readonly Dictionary<string, (Sort Sort, Filter Filter, bool List)> remembered = [];
    readonly Item library;
    readonly TextBox searchBox = new() { Width = 300 };
    readonly TextBlock count = Ui.Text("", 15, null, Ui.Res("Muted"));
    readonly ContentControl body = new();
    readonly ScrollViewer scroll;
    readonly DispatcherTimer delay = new() { Interval = TimeSpan.FromMilliseconds(350) };
    CancellationTokenSource cancel = new();
    Panel? panel;
    (Sort Sort, Filter Filter, bool List) mode;
    int total, loaded;
    bool shown, busy;

    public LibraryPage(Item library)
    {
        this.library = library;
        mode = remembered.GetValueOrDefault(library.Id);
        var sorts = new (string, string)[] { ("Name", S.T("sortname")), ("Added", S.T("sortadded")), ("Year", S.T("sortyear")), ("Rating", S.T("sortrating")) };
        var filters = new (string, string)[] { ("All", S.T("all")), ("Unwatched", S.T("unwatched")), ("Started", S.T("started")), ("Favorite", S.T("favorites")) };
        Button view = null!;
        view = Ui.Round(mode.List ? "grid" : "list", S.T(mode.List ? "grid" : "list"), () => { mode.List = !mode.List; view.Content = Icons.Make(mode.List ? "grid" : "list", 20); view.ToolTip = S.T(mode.List ? "grid" : "list"); Reload(); }, 42);
        var tools = new WrapPanel();
        foreach (var e in new FrameworkElement[] { Ui.Field(searchBox, S.T("searchlib"), "search", 42), Ui.Choice(filters, mode.Filter.ToString(), v => { mode.Filter = Enum.Parse<Filter>(v); Reload(); }),
            Ui.Choice(sorts, mode.Sort.ToString(), v => { mode.Sort = Enum.Parse<Sort>(v); Reload(); }, l => S.T("sort", l)), view, count })
            tools.Children.Add(e.Set(x => x.Margin = new(0, 0, 12, 8)));
        delay.Tick += (_, _) => { delay.Stop(); Reload(); };
        searchBox.TextChanged += (_, _) => { delay.Stop(); delay.Start(); };
        scroll = Ui.Scroll(Ui.Column(14, Heading(library.Name), tools, body).Set(p => p.Margin = Inset));
        scroll.ScrollChanged += (_, _) => { if (scroll.VerticalOffset + scroll.ViewportHeight * 2 > scroll.ExtentHeight) _ = More(); };
        Content = scroll;
    }

    public override void Shown() { if (!shown) { shown = true; Reload(); } }

    void Reload()
    {
        remembered[library.Id] = mode;
        cancel.Cancel();
        cancel = new();
        busy = false;
        panel = null;
        var token = cancel.Token;
        Load(body, async () =>
        {
            var page = await Fetch(0, token);
            if (token.IsCancellationRequested) return body.Content as UIElement;
            (total, loaded) = (page.TotalRecordCount, page.Items.Count);
            count.Text = S.T("count", total);
            if (loaded == 0) return Ui.Message("film", S.T(searchBox.Text.Trim() == "" && mode.Filter == Filter.All ? "empty" : "noresults"));
            panel = mode.List ? new StackPanel() : Posters([]);
            Append(page.Items);
            return panel;
        });
    }

    async Task<ItemList> Fetch(int start, CancellationToken token)
    {
        try { return await Api.Browse(library.Id, library.CollectionType, start, 60, mode.Sort, mode.Filter, searchBox.Text, token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return new(); }
    }

    void Append(List<Item> items) { foreach (var i in items) panel!.Children.Add(mode.List ? ListRow(i) : PosterCard(i)); }

    async Task More()
    {
        if (busy || panel == null || loaded >= total) return;
        busy = true;
        var token = cancel.Token;
        try
        {
            var page = await Fetch(loaded, token);
            if (token.IsCancellationRequested) return;
            if (page.Items.Count == 0) total = loaded;
            loaded += page.Items.Count;
            Append(page.Items);
        }
        catch (Exception e) when (Session.IsNetwork(e)) { await Task.Delay(2000); }
        finally { if (!token.IsCancellationRequested) busy = false; }
    }

    static Button ListRow(Item item)
    {
        var facts = string.Join("  •  ", new[] { item.ProductionYear?.ToString(), item.RunTimeTicks is { } t && item.Type != "Series" ? Format.Duration(t) : null, item.CommunityRating is { } r ? "★ " + r.ToString("0.0") : null }.OfType<string>());
        var b = Ui.Button("Button", Ui.Row(18, Pictures.Cover(8, 120, Api.Poster(item), Api.Backdrop(item, 800)).Size(50, 74), Ui.Column(4, Ui.Text(item.Name, 17.5, FontWeights.SemiBold), Ui.Text(facts, 14.5, null, Ui.Res("Muted"))).Set(c => c.VerticalAlignment = VerticalAlignment.Center)), () => OpenItem(item), 88, 12, item.Label);
        (b.HorizontalContentAlignment, b.Padding) = (HorizontalAlignment.Left, new(10, 0, 10, 0));
        return b;
    }
}

class SearchPage : Page
{
    readonly ContentControl body = new();
    CancellationTokenSource cancel = new();
    public SearchPage() => Content = Ui.Scroll(body.Set(b => b.Margin = Inset));

    public void Search(string term)
    {
        cancel.Cancel();
        cancel = new();
        var token = cancel.Token;
        Load(body, async () =>
        {
            try
            {
                var titles = Api.Search(term, token);
                var people = Api.SearchPeople(term, token);
                await Task.WhenAll(titles, people);
                var episodes = titles.Result.Where(i => i.Type == "Episode").ToList();
                var parts = new[] { Section(S.T("titles"), titles.Result.Where(i => i.Type != "Episode").ToList(), i => Posters(i)), Section(S.T("people"), people.Result, People), Section(S.T("episodes"), episodes, i => Cards(i)) };
                return parts.All(p => p == null) ? Ui.Message("search", S.T("noresults")) : Ui.Column(26, parts);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return body.Content as UIElement; }
        });
    }

    public static UIElement People(IEnumerable<Item> people)
    {
        var grid = new FluidGrid { MinItemWidth = 120, ItemHeight = 172, Gap = 12 };
        foreach (var p in people) grid.Children.Add(PersonCard(p.Id, p.Name, null, p.ImageTags.ContainsKey("Primary")));
        return grid;
    }

    public static Button PersonCard(string id, string name, string? role, bool picture) => Ui.Button("Button",
        Ui.Column(7, ((FrameworkElement)Pictures.Avatar(picture ? Api.ImageUrl(id, "Primary", 240) : null, name, 96)).Align(HorizontalAlignment.Center), Ui.Text(name, 14.5, FontWeights.SemiBold).Align(HorizontalAlignment.Center), role == null ? null : Ui.Text(role, 13, null, Ui.Res("Muted")).Align(HorizontalAlignment.Center)),
        () => Shell.Go(new PersonPage(new Item { Id = id, Name = name, Type = "Person" })), double.NaN, 14, name);
}

class PersonPage : Page
{
    readonly ContentControl body = new();
    readonly Item person;
    bool shown;
    public PersonPage(Item person) { this.person = person; Content = Ui.Scroll(Ui.Column(22, Heading(person.Name), body).Set(p => p.Margin = Inset)); }
    public override void Shown()
    {
        if (shown) return;
        shown = true;
        Load(body, async () => { var items = await Api.PersonItems(person.Id); return items.Count == 0 ? Ui.Message("user", S.T("empty")) : Posters(items); });
    }
}

class LiveTvPage : Page
{
    readonly ContentControl body = new();
    public LiveTvPage() => Content = Ui.Scroll(Ui.Column(22, Heading(S.T("livetv")), body).Set(p => p.Margin = Inset));
    public override void Shown() => Load(body, async () =>
    {
        var channels = await Api.Channels();
        if (channels.Count == 0) return Ui.Message("live", S.T("empty"));
        var grid = new FluidGrid { MinItemWidth = 300, ItemHeight = 92, Gap = 14 };
        foreach (var c in channels)
        {
            var logo = Pictures.Logo(c.ImageTags.ContainsKey("Primary") ? Api.ImageUrl(c.Id, "Primary", 200) : null, Icons.Make("live", 34, Ui.Solid("#D79BFF"), 1.6), 64, 48, HorizontalAlignment.Center).Set(l => { l.Width = 70; l.VerticalAlignment = VerticalAlignment.Center; });
            grid.Children.Add(Ui.Button("Card", Ui.Layers(new Border { CornerRadius = new(16), Background = Ui.Res("TileBg") }, Ui.Row(14, logo, Ui.Column(3, Ui.Text($"{c.ChannelNumber}  {c.Name}".Trim(), 17.5, FontWeights.SemiBold), Ui.Text(c.CurrentProgram?.Name ?? "", 14.5, null, Ui.Res("Muted"))).Set(t => t.VerticalAlignment = VerticalAlignment.Center)).Margin(12)),
                () => PlayerView.OpenChannel(c), double.NaN, 16, c.Name));
        }
        return grid;
    });
}
