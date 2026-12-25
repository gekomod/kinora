using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Kinora.App.Player;
using Kinora.Core;

namespace Kinora.App.Views;

/// <summary>Karta filmu, serialu albo odcinka.</summary>
class DetailPage : Page
{
    readonly Item source;
    readonly ContentControl body = new(), actions = new() { Focusable = false }, episodes = new() { Focusable = false };
    Item item = null!;
    Item? next;
    string? season;
    readonly Button back = Ui.Round("left", S.T("back"), Shell.Back, 46).Align(HorizontalAlignment.Left, VerticalAlignment.Top);
    StackPanel? column;
    bool loaded;

    public DetailPage(Item source)
    {
        this.source = source;
        Content = body;
        Loaded += (_, _) => Shell.DownloadsChanged += DownloadsChanged;
        Unloaded += (_, _) => Shell.DownloadsChanged -= DownloadsChanged;
    }

    void DownloadsChanged() { if (loaded && Shell.Session != null) { ShowActions(); } }

    public override void Shown()
    {
        if (!loaded) Load(body, Build);
        // Po powrocie z odtwarzacza: nowa pozycja i plakietki.
        else _ = Refresh();
    }

    async Task Refresh()
    {
        try { await Fetch(); ShowActions(); if (item.Type == "Series") await ShowEpisodes(); } catch (Exception e) when (Session.IsNetwork(e)) { }
    }

    async Task Fetch()
    {
        item = await Api.Item(source.Id);
        next = item.Type == "Series" ? await Api.NextEpisode(item.Id) : null;
    }

    async Task<UIElement?> Build()
    {
        await Fetch();
        loaded = true;
        ShowActions();
        var logoTitle = Ui.Wrap(item.Name, 42, null, 2).Set(t => { t.FontFamily = Ui.Title; t.FontWeight = FontWeights.Bold; });
        var facts = Ui.Row(14, item.CommunityRating is { } r ? Ui.Row(6, Icons.Make("starfill", 17, Ui.Solid("#FFC83D")), Ui.Text(r.ToString("0.0"), 17, FontWeights.SemiBold)) : null);
        foreach (var t in new[] { item.ProductionYear?.ToString(), item.RunTimeTicks is { } run && item.Type != "Series" ? Format.Duration(run) : null }.OfType<string>()) facts.Children.Add(Ui.Text(t, 17).Margin(facts.Children.Count > 0 ? 16 : 0));
        if (Format.Age(item.OfficialRating) is { } age) facts.Children.Add(new Border { BorderBrush = Ui.Solid("#7D74A8"), BorderThickness = new(1.2), CornerRadius = new(6), Padding = new(7, 1, 7, 2), Margin = new(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = Ui.Text(age, 14) });
        foreach (var b in item.Badges()) facts.Children.Add(Ui.Quality(b).Margin(14));

        var info = Ui.Column(14, Ui.Badge(S.T(item.Type switch { "Series" => "series", "Episode" => "episode", _ => "movie" }), 13),
            item.Type == "Episode" ? Ui.Text(item.SeriesName ?? "", 22, FontWeights.SemiBold, Ui.Solid("#D9B8FF")) : null,
            Pictures.Logo(item.Type == "Episode" ? null : Api.Logo(item), item.Type == "Episode" ? Ui.Wrap($"S{item.ParentIndexNumber ?? 0}:O{item.IndexNumber ?? 0} {item.Name}", 34, null, 2).Set(t => t.FontWeight = FontWeights.Bold) : logoTitle, 460, 130, HorizontalAlignment.Left),
            facts, Ui.Wrap(item.Overview ?? "", 16.5, Ui.Solid("#ECEAF8")).Set(t => { t.MaxWidth = 760; t.HorizontalAlignment = HorizontalAlignment.Left; }), actions);
        info.Margin = new(0, 66, 0, 10);

        var column = Ui.Column(28, info);
        if (item.Type == "Series") { column.Children.Add(episodes.Margin(0, 28)); await ShowEpisodes(); }
        column.Children.Add(Details().Margin(0, 26));
        var cast = item.People.Where(p => p.Id != "").Take(20).ToList();
        if (cast.Count > 0)
        {
            var grid = new FluidGrid { MinItemWidth = 120, ItemHeight = 172, Gap = 12, MaxRows = 2 };
            foreach (var p in cast) grid.Children.Add(SearchPage.PersonCard(p.Id, p.Name, p.Role, p.PrimaryImageTag != null));
            column.Children.Add(Ui.Column(12, Ui.Header(S.T("cast")), grid).Margin(0, 28));
        }
        var similar = item.Type == "Episode" ? [] : await Api.Similar(item.Id);
        if (Section(S.T("similar"), similar, i => Cards(i, 1)) is FrameworkElement more) column.Children.Add(more.Margin(0, 28));
        this.column = column;
        MenuChanged();

        // Obraz wchodzi pod menu i gaśnie w tle okna.
        var picture = Ui.Fade(Pictures.Cover(0, 1920, Api.Backdrop(item)), [(0, 0), (.16, .08), (.45, .42), (.8, 1)], [(0, .82), (.4, .6), (1, 0)]);
        return Ui.Layers(((FrameworkElement)picture).Set(g => { g.Height = 560; g.VerticalAlignment = VerticalAlignment.Top; }), Ui.Scroll(column), back);
    }

    public override bool Wide => true;
    public override void MenuChanged()
    {
        if (column == null) return;
        column.Margin = new(Shell.MenuWidth + Inset.Left, Inset.Top, Inset.Right, Inset.Bottom);
        back.Margin = new(Shell.MenuWidth + 30, 18, 0, 0);
    }

    FrameworkElement Details()
    {
        var rows = new List<(string, string)>();
        void Add(string key, string? value) { if (!string.IsNullOrEmpty(value)) rows.Add((S.T(key), value)); }
        Add("genre", string.Join(", ", item.Genres));
        Add("production", string.Join(", ", item.ProductionLocations));
        var streams = item.MediaSources.FirstOrDefault()?.MediaStreams ?? [];
        string Names(string type) => string.Join(", ", streams.Where(s => s.Type == type).Select(s => s.DisplayTitle ?? s.Language).OfType<string>().Distinct().Take(6));
        Add("sound", Names("Audio"));
        Add("subtitles", Names("Subtitle"));
        if (rows.Count == 0) return new Border();
        var grid = new Grid { ColumnDefinitions = { new() { Width = GridLength.Auto }, new() } };
        foreach (var (name, value) in rows)
        {
            grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var (n, v) = (Ui.Text(name, 15.5, null, Ui.Res("Muted")).Margin(0, 5, 30, 5), Ui.Wrap(value, 15.5).Margin(0, 5, 0, 5));
            n.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetRow(n, grid.RowDefinitions.Count - 1); Grid.SetRow(v, grid.RowDefinitions.Count - 1); Grid.SetColumn(v, 1);
            grid.Children.Add(n); grid.Children.Add(v);
        }
        return Ui.Tile(grid.Margin(20, 12, 20, 12)).Set(b => { b.HorizontalAlignment = HorizontalAlignment.Left; b.MaxWidth = 900; });
    }

    void ShowActions()
    {
        var row = new WrapPanel();
        void Add(FrameworkElement e) => row.Children.Add(e.Set(x => x.Margin = new(0, 0, 14, 10)));
        var target = item.Type == "Series" ? next : item;
        if (target != null)
        {
            var at = target.UserData.PlaybackPositionTicks;
            var text = at > 0 ? S.T("resumefrom", Format.Time(at / Format.TicksPerSecond)) : S.T("watch");
            if (item.Type == "Series") text += $"  S{target.ParentIndexNumber ?? 0}:O{target.IndexNumber ?? 0}";
            Add(Ui.Pill("Primary", "play", text, () => PlayerView.Open(target, at)));
            if (at > 0) Add(Ui.Pill("Ghost", null, S.T("fromstart"), () => PlayerView.Open(target, 0)));
        }
        if (item.Type != "Episode") Add(Ui.Pill("Ghost", "playcircle", S.T("trailer"), () => TrailerView.Open(item)));
        if (item.IsPlayable) DownloadButton(item, Add);
        var (favorite, played) = (item.UserData.IsFavorite, item.UserData.Played);
        Add(Ui.Round(favorite ? "check" : "plus", S.T(favorite ? "removelist" : "addlist"), async () => { if (await Try(() => Api.SetFavorite(item.Id, !favorite))) { item.UserData.IsFavorite = !favorite; ShowActions(); } }));
        Add(Ui.Round("checkcircle", S.T(played ? "markunwatched" : "markwatched"), async () => { if (await Try(() => Api.SetPlayed(item.Id, !played))) await Refresh(); }, 50, played ? "Primary" : "Ghost"));
        actions.Content = row;
    }

    static void DownloadButton(Item item, Action<FrameworkElement> add)
    {
        if (Shell.Downloads.Find(Session.Profile, item.Id) is { } d)
        {
            var text = d.State switch { DownloadState.Done => S.T("downloaded"), DownloadState.Running => d.Total > 0 ? $"{d.Received * 100 / d.Total}%" : "…", DownloadState.Paused => S.T("paused"), DownloadState.Failed => S.T(d.Error ?? "network"), _ => S.T("queued") };
            add(Ui.Pill("Ghost", d.State == DownloadState.Done ? "check" : "download", text, () => Shell.Go(new DownloadsPage(), "downloads")));
        }
        else if (Session.CanDownload) add(Ui.Pill("Ghost", "download", S.T("download"), () => Shell.Downloads.Add(Api, Session.Profile, item)));
    }

    async Task ShowEpisodes()
    {
        var seasons = await Api.Seasons(item.Id);
        if (seasons.Count == 0) return;
        season ??= seasons.FirstOrDefault(s => s.Id == next?.SeasonId)?.Id ?? seasons[0].Id;
        var list = await Api.Episodes(item.Id, season);
        var pick = Ui.Choice([.. seasons.Select(s => (s.Id, s.Name))], season, async v => { season = v; await Try(ShowEpisodes); });
        var grid = new FluidGrid { MinItemWidth = 430, ItemHeight = 132, Gap = 14 };
        foreach (var e in list) grid.Children.Add(EpisodeCard(e));
        episodes.Content = Ui.Column(14, Ui.Between(Ui.Header(S.T("episodes")), pick), grid);
    }

    static UIElement EpisodeCard(Item e)
    {
        var picture = Pictures.Cover(12, 400, e.ImageTags.ContainsKey("Primary") ? Api.ImageUrl(e.Id, "Primary", 500) : null, Api.Backdrop(e, 800)).Size(196, 110);
        var bar = e.WatchedPercent() is { } p ? ((FrameworkElement)Ui.Progress(p, 5)).Margin(8, 0, 8, 7).Set(b => b.VerticalAlignment = VerticalAlignment.Bottom) : null;
        var seen = e.UserData.Played ? ((FrameworkElement)Icons.Make("checkcircle", 24, Ui.Solid("#D77BFF"), 2)).Align(HorizontalAlignment.Right, VerticalAlignment.Top).Margin(0, 7, 7) : null;
        var text = Ui.Column(4, Ui.Wrap($"{e.IndexNumber}. {e.Name}", 16.5, null, 1).Set(t => t.FontWeight = FontWeights.SemiBold), Ui.Text(e.RunTimeTicks is { } r ? Format.Duration(r) : "", 13.5, null, Ui.Res("Muted")), Ui.Wrap(e.Overview ?? "", 13.5, Ui.Solid("#CFCBE4"), 3));
        var grid = new Grid { ColumnDefinitions = { new() { Width = new(196) }, new() }, Margin = new(11) };
        text.Margin = new(14, 2, 34, 0);
        Grid.SetColumn(text, 1);
        grid.Children.Add(Ui.Layers(picture, ((FrameworkElement)Icons.Make("play", 30)).Align(HorizontalAlignment.Center), bar, seen));
        grid.Children.Add(text);
        var card = Ui.Button("Card", Ui.Layers(new Border { CornerRadius = new(16), Background = Ui.Solid("#C0100E2A") }, grid), () => PlayerView.Open(e, e.UserData.PlaybackPositionTicks), double.NaN, 16, e.Label);
        var more = Ui.Button("Button", Icons.Make("info", 20, Ui.Res("Muted")), () => Shell.Go(new DetailPage(e)), 34, 17, S.T("about")).Align(HorizontalAlignment.Right, VerticalAlignment.Top).Margin(0, 8, 8);
        more.Width = 34;
        return Ui.Layers(card, more);
    }
}
