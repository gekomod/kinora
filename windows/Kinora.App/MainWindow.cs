using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Kinora.App.Views;
using Kinora.Core;
using Kinora.Shared;
using Page = Kinora.App.Views.Page;

namespace Kinora.App;

/// <summary>Ramka okna, menu boczne i nawigacja.</summary>
class MainWindow : Window
{
    public static MainWindow Shell { get; private set; } = null!;
    public AppSettings Settings { get; }
    public ProfileStore Store { get; }
    public DownloadManager Downloads { get; }
    public Session? Session { get; private set; }
    public Update? Update { get; private set; }

    readonly Grid root = new() { ClipToBounds = true };
    const double Bar = 59;
    readonly Grid titleBar = new() { Height = Bar, VerticalAlignment = VerticalAlignment.Top };
    readonly Grid appArea = new() { Margin = new(0, Bar, 0, 0) };
    readonly ContentControl content = new() { Focusable = false }, sidebar = new() { Focusable = false }, modal = new() { Focusable = false }, layer = new() { Focusable = false }, toastHost = new() { Focusable = false, IsHitTestVisible = false };
    Grid searchHost = new(), accountHost = new();
    readonly TextBox searchBox = new();
    readonly Stack<(Page Page, string Nav)> history = new();
    readonly DispatcherTimer searchDelay = new() { Interval = TimeSpan.FromMilliseconds(350) }, toastTimer = new() { Interval = TimeSpan.FromSeconds(4) };
    Button maxButton = null!;
    Border bellDot = null!;
    (Page Page, string Nav)? current;
    string nav = "start";
    bool libraryOpen = true, compact, low, updating;

    public MainWindow()
    {
        Shell = this;
        Settings = AppSettings.Load(App.DataDir);
        S.Use(Settings.Language);
        Palette.Use(Settings.Theme);
        Store = new ProfileStore(App.DataDir);
        Downloads = new DownloadManager(App.DataDir, () => Settings.DownloadDir);
        Title = "KINORA";
        (MinWidth, MinHeight) = (900, 480);
        var area = SystemParameters.WorkArea;
        (Width, Height) = (Math.Min(1672, area.Width * .92), Math.Min(941, area.Height * .94));
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/KINORA;component/kinora.ico"));
        (Background, Foreground, FontFamily, FontSize, UseLayoutRounding) = (Ui.Res("Bg"), Brushes.White, Ui.Body, 16, true);
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        ApplyChrome();

        root.Children.Add(Backdrop());
        root.Children.Add(appArea);
        root.Children.Add(titleBar);
        root.Children.Add(layer);
        root.Children.Add(modal);
        root.Children.Add(toastHost);
        Content = root;
        appArea.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        appArea.ColumnDefinitions.Add(new());
        // Obraz strony może leżeć pod menu.
        Panel.SetZIndex(sidebar, 1);
        appArea.Children.Add(sidebar);
        appArea.Children.Add(content);
        toastTimer.Tick += (_, _) => { toastTimer.Stop(); toastHost.Content = null; };
        searchDelay.Tick += (_, _) => { searchDelay.Stop(); RunSearch(); };
        searchBox.TextChanged += (_, _) => { searchDelay.Stop(); searchDelay.Start(); };
        BuildTitle();
        SizeChanged += (_, _) => { var c = ActualWidth < 1100; var l = ActualHeight < (c ? 620 : 780); if (c != compact || l != low) { (compact, low) = (c, l); BuildSidebar(); BuildTitle(); current?.Page.MenuChanged(); } };
        StateChanged += (_, _) => FitState();
        PreviewKeyDown += OnKey;
        MouseDown += (_, e) => { if (e.ChangedButton == MouseButton.XButton1 && modal.Content == null && layer.Content == null) Back(); };
        Downloads.Changed += () => Dispatcher.BeginInvoke(() => DownloadsChanged?.Invoke());
        Closed += (_, _) => { (layer.Content as IDisposable)?.Dispose(); Downloads.Dispose(); Settings.Save(); };
        ShowProfiles();
        _ = UpdateLoop();
        Screensaver.Watch(this);
    }

    public event Action? DownloadsChanged;

    static UIElement Backdrop()
    {
        // Fioletowa mgiełka w lewym dolnym rogu, jak na makiecie.
        var haze = new Rectangle { Width = 520, Height = 460, Margin = new(-60, 0, 0, -120), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Fill = new RadialGradientBrush(Ui.Hex("#50401A80"), Ui.Hex("#00401A80")) };
        return Ui.Layers(new Rectangle { Fill = new LinearGradientBrush(new GradientStopCollection { new(Ui.Hex("#090C18"), 0), new(Ui.Hex("#080B18"), .15), new(Ui.Hex("#060813"), .4), new(Ui.Hex("#060813"), 1) }, 0) }, haze);
    }

    // ───── Ramka okna

    void ApplyChrome() => WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = Bar, ResizeBorderThickness = new(6), GlassFrameThickness = new(0, 0, 0, 1), CornerRadius = new(0), UseAeroCaptionButtons = false });

    void FitState()
    {
        // Zmaksymalizowane okno Windows wystaje poza ekran o grubość ramki.
        var frame = SystemParameters.WindowResizeBorderThickness.Left + SystemParameters.FixedFrameVerticalBorderWidth + 1;
        root.Margin = new(WindowState == WindowState.Maximized && !fullscreen ? frame : 0);
        maxButton.Content = Icons.Make(WindowState == WindowState.Maximized ? "restore" : "max", 19, null, 1.9);
    }

    static T Live<T>(T e) where T : UIElement { WindowChrome.SetIsHitTestVisibleInChrome(e, true); return e; }

    void BuildTitle()
    {
        titleBar.Children.Clear();
        (searchHost, accountHost) = (new(), new() { VerticalAlignment = VerticalAlignment.Center });
        (searchBox.Parent as Panel)?.Children.Clear();
        titleBar.ColumnDefinitions.Clear();
        foreach (var w in new[] { compact || Session == null ? GridLength.Auto : new GridLength(335), new GridLength(1, GridUnitType.Star), GridLength.Auto }) titleBar.ColumnDefinitions.Add(new() { Width = w });
        titleBar.Children.Add(new Border { BorderBrush = Ui.Solid("#1B2036"), BorderThickness = new(0, 0, 0, 1), Background = Ui.Solid("#FF090C19") }.Set(b => Grid.SetColumnSpan(b, 3)));

        var name = Ui.Column(0, Ui.Text("KINORA", 21.4, FontWeights.Bold).Set(t => (t.FontFamily, t.LineHeight, t.LineStackingStrategy) = (Ui.Title, 21, LineStackingStrategy.BlockLineHeight)), Ui.Text("Premium Cinema", 11.7, FontWeights.SemiBold).Set(t => (t.LineHeight, t.LineStackingStrategy) = (12, LineStackingStrategy.BlockLineHeight)));
        var brand = Ui.Row(8.5, new LogoMark { Height = 30, VerticalAlignment = VerticalAlignment.Center }, name.Set(n => n.VerticalAlignment = VerticalAlignment.Center)).Margin(28, 0, 20);
        brand.HorizontalAlignment = HorizontalAlignment.Left;
        titleBar.Children.Add(brand);

        if (Session != null)
        {
            var field = Ui.Field(searchBox, S.T("search"), "search", 37, 18.5);
            (searchBox.FontSize, field.MaxWidth) = (16.3, 625);
            ((TextBlock)field.Children[1]).FontSize = 16.3;
            ((TextBlock)field.Children[1]).Margin = new(53, 0, 14, 0);
            ((FrameworkElement)field.Children[2]).Margin = new(16.5, 0, 0, 0);
            searchBox.Padding = new(50, 0, 40, 0);
            searchHost.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star), MaxWidth = 625 });
            searchHost.Children.Add(Live(field));
            searchHost.Margin = compact ? new(0) : new(0, 0, 40, 0);
            titleBar.Children.Add(searchHost);
            Grid.SetColumn(searchHost, 1);

            var bell = Ui.Button("Button", Icons.Make("bell", 28, null, 1.8), OpenBell, 44, 22, S.T("news"));
            bell.Width = 44;
            bellDot = new Border { Width = 9, Height = 9, CornerRadius = new(4.5), Background = Ui.Res("Bar"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 6, 5, 0), IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            var avatar = Ui.Button("Button", Ui.Row(15, Pictures.Avatar(Session.Api.Avatar(Session.Profile.UserId, Session.Profile.ImageTag), Session.Profile.UserName, 41), Icons.Make("down", 12, null, 3)), ShowProfiles, 45, 22, S.T("switch"));
            (avatar.Padding, avatar.ToolTip) = (new(2, 0, 7, 0), S.T("switch"));
            accountHost.Children.Add(Ui.Row(14, Live(Ui.Layers(bell, bellDot)), Live(avatar)).Margin(0, 0, 25));
        }

        Button Control(string icon, string name, Action click, double size)
        {
            var b = Ui.Button("Button", Icons.Make(icon, size, null, 2), click, 40, 8, S.T(name));
            (b.Width, b.ToolTip) = (56.5, S.T(name));
            return Live(b);
        }
        maxButton = Control("max", "maximize", ToggleMax, 19);
        var controls = Ui.Row(0, accountHost, Control("min", "minimize", () => WindowState = WindowState.Minimized, 21), maxButton, Control("close", "close", Close, 21)).Margin(0, 0, 7);
        Grid.SetColumn(controls, 2);
        titleBar.Children.Add(controls);
        FitState();
        _ = CheckBell();
    }

    void ToggleMax() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)!.AddHook(Hook);
    }

    /// <summary>Windows 11 pokazuje układy okien nad przyciskiem, który przedstawi się jako „maksymalizuj”.</summary>
    nint Hook(nint hwnd, int message, nint w, nint l, ref bool handled)
    {
        const int hitTest = 0x84, clientDown = 0xA1, clientUp = 0xA2, leave = 0x2A2, maxZone = 9;
        if (message == hitTest && !fullscreen && maxButton.IsVisible)
        {
            var p = maxButton.PointFromScreen(new Point((short)(l & 0xffff), (short)(l >> 16 & 0xffff)));
            var over = p.X >= 0 && p.Y >= 0 && p.X < maxButton.ActualWidth && p.Y < maxButton.ActualHeight;
            maxButton.Background = over ? Ui.Solid("#26B57BFF") : Brushes.Transparent;
            if (over) { handled = true; return maxZone; }
        }
        if (message == leave) maxButton.Background = Brushes.Transparent;
        if (message is clientDown or clientUp && w == maxZone) { handled = true; if (message == clientUp) ToggleMax(); }
        return 0;
    }

    // ───── Menu boczne

    public double MenuWidth => compact ? 72 : 238;

    public void BuildSidebar()
    {
        if (Session == null) { sidebar.Content = null; return; }
        var items = new StackPanel();

        Button Item(string id, string icon, string text, Action go, bool sub = false, UIElement? right = null, bool lower = false)
        {
            var active = nav == id;
            var label = Ui.Text(text, sub ? 14.7 : 16.6, active ? FontWeights.SemiBold : FontWeights.Medium);
            UIElement glyph = Icons.Make(icon, sub ? 23 : 25, null, sub ? 1.8 : 1.75);
            var row = compact ? Ui.Layers(((FrameworkElement)glyph).Align(HorizontalAlignment.Center)) : (UIElement)Ui.Between(Ui.Row(sub ? 16.5 : 20.5, glyph, label), right);
            var b = Ui.Button(active ? "Solid" : "Button", row, go, low ? compact ? 37 : sub ? 31 : lower ? 40 : 43 : sub ? 35.2 : lower ? 47.5 : active ? 46 : 50, 10, text);
            if (active && !sub && !lower && !low) b.Margin = new(0, 2, 0, 2);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            b.Padding = compact ? new(0) : new(sub ? 48.5 : lower ? 23.5 : 15.5, 0, 6, 0);
            if (compact) b.ToolTip = text;
            AutomationProperties.SetAutomationId(b, "nav-" + id);
            return b;
        }

        items.Children.Add(Item("start", "home", S.T("start"), () => Open(new HomePage(), "start")));
        items.Children.Add(Item("discover", "compass", S.T("discover"), () => Open(new DiscoverPage(), "discover")).Set(b => b.Margin = new(0, b.Margin.Top + 5, 0, b.Margin.Bottom)));
        if (compact)
            items.Children.Add(Item("library", "library", S.T("library"), () => Open(new LibrariesPage(), "library")));
        else
        {
            items.Children.Add(Item("library", "library", S.T("library"), () => { libraryOpen = !libraryOpen; BuildSidebar(); }, false,
                ((FrameworkElement)Icons.Make(libraryOpen ? "down" : "right", 13, null, 2.8)).Margin(0, 0, 6)).Set(b => AutomationProperties.SetHelpText(b, libraryOpen ? "−" : "+")));
            if (libraryOpen)
                items.Children.Add(new Border { Height = 2 });
            if (libraryOpen)
                foreach (var v in Session.Views) items.Children.Add(Item(v.Id, Session.IconFor(v), v.Name, () => Open(new LibraryPage(v), v.Id), true));
        }
        items.Children.Add(new Rectangle { Height = 1.2, Fill = Ui.Solid("#2C2F48"), Margin = compact ? new(10, 5, 10, 5) : low ? new(2, 9, 2, 6) : new(2, 15, 2, 9) });
        if (Session.HasLiveTv && compact) items.Children.Add(Item("livetv", "live", S.T("livetv"), () => Open(new LiveTvPage(), "livetv"), lower: true));
        items.Children.Add(Item("mylist", "star", S.T("mylist"), () => Open(new MyListPage(), "mylist"), lower: true));
        items.Children.Add(Item("downloads", "download", S.T("downloads"), () => Open(new DownloadsPage(), "downloads"), lower: true));
        items.Children.Add(Item("settings", "gear", S.T("settings"), () => Open(new SettingsPage(), "settings"), lower: true));

        var p = Session.Profile;
        var picture = Pictures.Avatar(Session.Api.Avatar(p.UserId, p.ImageTag), p.UserName, compact ? 40 : 52);
        var account = Ui.Button("Card", compact ? picture : Ui.Layers(new Border { CornerRadius = new(20), Background = Ui.Solid("#C0111228") },
            Ui.Between(Ui.Row(20, picture, Ui.Column(4, Ui.Text(p.UserName, 16.3), Ui.Badge(S.T("premium"), 12.3)).Align(HorizontalAlignment.Left)).Margin(13), ((FrameworkElement)Icons.Make("right", 14, null, 2.8)).Margin(0, 0, 19))), ShowProfiles, compact ? 48 : 75, compact ? 24 : 20, S.T("switch"));
        if (compact) account.Width = 48;

        var panel = new DockPanel { LastChildFill = true, Width = MenuWidth, Background = Brushes.Transparent };
        account.Margin = compact ? new(0, 8, 0, 14) : new(20, 8, 0, low ? 16 : 27);
        DockPanel.SetDock(account, Dock.Bottom);
        panel.Children.Add(account);
        panel.Children.Add(Ui.Scroll(items).Set(s => s.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden).Margin(compact ? 9 : 26, 0, compact ? 9 : 30));
        items.Margin = new(0, compact ? low ? 8 : 20 : low ? 20 : 42, 0, 0);
        sidebar.Content = panel;
    }

    // ───── Nawigacja

    /// <summary>Pozycja z menu: czyści historię.</summary>
    public void Open(Page page, string id) { history.Clear(); current = null; Go(page, id); }

    public void Go(Page page, string? id = null)
    {
        if (current is { } c) history.Push(c);
        Show(page, id ?? nav);
    }

    void Show(Page page, string id)
    {
        (current, nav) = ((page, id), id);
        Grid.SetColumn(content, page.Wide ? 0 : 1);
        Grid.SetColumnSpan(content, page.Wide ? 2 : 1);
        content.Content = page;
        BuildSidebar();
        page.Shown();
    }

    public bool CanGoBack => history.Count > 0;

    public void Back()
    {
        if (!history.TryPop(out var last)) return;
        Show(last.Page, last.Nav);
    }

    void RunSearch()
    {
        var term = searchBox.Text.Trim();
        if (Session == null) return;
        if (current?.Page is SearchPage page) { if (term == "") Back(); else page.Search(term); }
        else if (term.Length >= 2) { var search = new SearchPage(); Go(search); search.Search(term); searchBox.Focus(); }
    }

    void OnKey(object sender, KeyEventArgs e)
    {
        if (layer.Content is ILayer l) { if (l.Key(e)) e.Handled = true; return; }
        if (e.Key == Key.Escape && modal.Content != null) { CloseModal(); e.Handled = true; return; }
        if (modal.Content != null) return;
        if (e.Key is Key.Escape || (e.Key == Key.System && e.SystemKey == Key.Left) || e.Key == Key.BrowserBack) { if (CanGoBack) { Back(); e.Handled = true; } }
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control && Session != null) { searchBox.Focus(); e.Handled = true; }
    }

    public void ShowModal(UIElement box)
    {
        var shade = new Border { Background = Ui.Solid("#C0040314") };
        modal.Content = Ui.Layers(shade, box);
        KeyboardNavigation.SetTabNavigation(modal, KeyboardNavigationMode.Cycle);
        box.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => box.MoveFocus(new(FocusNavigationDirection.First)));
    }
    public void CloseModal() => modal.Content = null;

    /// <summary>Pytanie tak/nie.</summary>
    public void Ask(string question, string yes, Action action) => ShowModal(new Border
    {
        Background = Ui.Solid("#110F2B"), BorderBrush = Ui.Solid("#8A4FD8"), BorderThickness = new(1.4), CornerRadius = new(18), Padding = new(30), Width = 460, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        Child = Ui.Column(26, Ui.Wrap(question, 18), Ui.Row(12, Ui.Pill("Ghost", null, S.T("cancel"), CloseModal, 44), Ui.Pill("Primary", null, yes, () => { CloseModal(); action(); }, 44)).Align(HorizontalAlignment.Right)),
    });

    public void Toast(string text)
    {
        toastTimer.Stop();
        toastHost.Content = Ui.Popover(Ui.Text(text, 16)).Set(b => { b.Padding = new(22, 13, 22, 14); b.HorizontalAlignment = HorizontalAlignment.Center; b.VerticalAlignment = VerticalAlignment.Bottom; b.Margin = new(0, 0, 0, 40); });
        toastTimer.Start();
    }

    // ───── Profile

    void SetSession(Session? s)
    {
        Session = s;
        history.Clear();
        current = null;
        content.Content = null;
        searchBox.Text = "";
        BuildTitle();
        BuildSidebar();
    }

    public void ShowProfiles()
    {
        CloseLayer();
        SetSession(null);
        appArea.Visibility = Visibility.Collapsed;
        Under(Store.All().Count == 0 ? new LoginView(null) : new ProfilesView());
    }

    /// <summary>Ekran bez menu, ale z ramką okna.</summary>
    public void Under(UIElement view)
    {
        (view as FrameworkElement)!.Margin = new(0, fullscreen ? 0 : Bar, 0, 0);
        var old = layer.Content;
        layer.Content = view;
        // Poprzedni odtwarzacz ma własne okno i dźwięk, więc sam nie zniknie.
        (old as IDisposable)?.Dispose();
    }

    public object? Layer => layer.Content;
#if DEBUG
    public string LayerName => layer.Content?.GetType().Name ?? "";
#endif
    public void CloseLayer() { var old = layer.Content; layer.Content = null; (old as IDisposable)?.Dispose(); }

    public async Task Enter(Profile profile)
    {
        CloseLayer();
        CloseModal();
        SetSession(new Session(profile, Store.Client(profile)));
        appArea.Visibility = Visibility.Visible;
        Open(new HomePage(), "start");
        var entered = Session!;
        try
        {
            Downloads.Attach(entered.Api, profile);
            await entered.Refresh();
            await Downloads.SyncPositions(entered.Api, profile);
        }
        catch (Exception e) when (Session.IsNetwork(e)) { }
        if (Session == entered) { BuildSidebar(); (current?.Page as HomePage)?.ViewsReady(); }
    }

    public async void RetryViews() { if (Session is { } s) { try { await s.Refresh(); } catch (Exception e) when (Session.IsNetwork(e)) { } if (Session == s) { BuildSidebar(); (current?.Page as HomePage)?.ViewsReady(); } } }

    /// <summary>Token wygasł: wracamy do logowania tego samego profilu.</summary>
    public void Expired()
    {
        if (Session is not { } s) return;
        Fullscreen = false;
        SetSession(null);
        appArea.Visibility = Visibility.Collapsed;
        Under(new LoginView(s.Profile));
        Toast(S.T("errexpired"));
    }

    // ───── Odtwarzacz

    bool fullscreen;
    WindowState before;
    public bool Fullscreen
    {
        get => fullscreen;
        set
        {
            if (fullscreen == value) return;
            fullscreen = value;
            if (value)
            {
                before = WindowState;
                WindowChrome.SetWindowChrome(this, null);
                // Zmaksymalizowane okno trzeba najpierw przywrócić, inaczej zostaje pasek zadań.
                (WindowState, WindowStyle, ResizeMode) = (WindowState.Normal, WindowStyle.None, ResizeMode.NoResize);
                WindowState = WindowState.Maximized;
            }
            else
            {
                (WindowStyle, ResizeMode) = (WindowStyle.SingleBorderWindow, ResizeMode.CanResize);
                ApplyChrome();
                WindowState = before;
            }
            titleBar.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
            if (layer.Content is FrameworkElement f) f.Margin = new(0, value ? 0 : Bar, 0, 0);
            FitState();
        }
    }

    public void Play(UIElement player)
    {
        Under(player);
        appArea.Visibility = Visibility.Collapsed;
    }

    public void StopPlaying()
    {
        Fullscreen = false;
        CloseLayer();
        appArea.Visibility = Visibility.Visible;
        current?.Page.Shown();
        Focus();
    }

    // ───── Dzwonek i aktualizacje

    readonly System.Windows.Controls.Primitives.Popup bellPopup = new() { StaysOpen = false, AllowsTransparency = true, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, HorizontalOffset = -330, VerticalOffset = 8 };
    List<Item> news = [];

    async Task CheckBell()
    {
        if (Session is not { } s) return;
        try
        {
            var seen = Settings.BellSeen.GetValueOrDefault(s.Profile.Key, DateTimeOffset.UtcNow.AddDays(-7));
            var latest = (await s.Api.Latest(null, 30)).Where(i => i.Added > seen).ToList();
            if (Session != s) return;
            news = latest;
        }
        catch (Exception e) when (Session.IsNetwork(e)) { return; }
        ShowDot();
    }

    void ShowDot() { if (bellDot != null) bellDot.Visibility = news.Count > 0 || Update != null ? Visibility.Visible : Visibility.Collapsed; }

    void OpenBell()
    {
        if (Session is not { } s) return;
        bellPopup.PlacementTarget = accountHost;
        bellPopup.Child = Ui.Popover(new Border { Width = 400, MaxHeight = 520, Padding = new(18), Child = Ui.Scroll(BellView.Build(news, item => { bellPopup.IsOpen = false; Go(new DetailPage(item)); }, () => { bellPopup.IsOpen = false; _ = InstallUpdate(); })) });
        bellPopup.IsOpen = true;
        Settings.BellSeen[s.Profile.Key] = DateTimeOffset.UtcNow;
        Settings.Save();
        news = [];
        ShowDot();
    }

    async Task UpdateLoop()
    {
        while (true)
        {
            if (Settings.CheckUpdates && App.Build > 0) try { await CheckUpdate(); } catch (Exception e) when (IsUpdateError(e)) { }
            await Task.Delay(TimeSpan.FromHours(24));
        }
    }

    public static bool IsUpdateError(Exception e) => e is IOException or HttpRequestException or TaskCanceledException or InvalidDataException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException or UnauthorizedAccessException;

    public async Task CheckUpdate()
    {
        Update = await Updates.Check(JellyfinClient.DefaultHttp, App.Build);
        ShowDot();
    }

    public async Task InstallUpdate()
    {
        if (Update is not { } update || updating) return;
        updating = true;
        try
        {
            var progress = new Progress<double>(p => Toast(S.T("updating", (int)(p * 100))));
            var file = await Updates.Download(JellyfinClient.DefaultHttp, update, System.IO.Path.Combine(App.DataDir, "update"), progress);
            Process.Start(new ProcessStartInfo(file, "/update") { UseShellExecute = true });
            Close();
        }
        // 1223: użytkownik odmówił w oknie Windows.
        catch (System.ComponentModel.Win32Exception) { }
        catch (Exception e) when (IsUpdateError(e)) { Toast(S.T("updatefail")); }
        finally { updating = false; }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindow(string? type, string title);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] static extern bool IsIconic(nint window);
    public static void ActivateRunning()
    {
        var window = FindWindow(null, "KINORA");
        if (window == 0) return;
        if (IsIconic(window)) ShowWindow(window, 9);
        SetForegroundWindow(window);
    }

    /// <summary>Po zmianie języka albo koloru budujemy wszystko od nowa.</summary>
    public void Rebuild()
    {
        S.Use(Settings.Language);
        Palette.Use(Settings.Theme);
        Background = Ui.Res("Bg");
        root.Children.RemoveAt(0);
        root.Children.Insert(0, Backdrop());
        BuildTitle();
        Open(new SettingsPage(), "settings");
    }
}

/// <summary>Warstwa na całe okno, która sama obsługuje klawisze.</summary>
interface ILayer { bool Key(KeyEventArgs e); }
