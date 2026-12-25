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
    readonly Grid titleBar = new() { Height = 54, VerticalAlignment = VerticalAlignment.Top };
    readonly Grid appArea = new() { Margin = new(0, 54, 0, 0) };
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
        Grid.SetColumn(content, 1);
        appArea.Children.Add(sidebar);
        appArea.Children.Add(content);
        toastTimer.Tick += (_, _) => { toastTimer.Stop(); toastHost.Content = null; };
        searchDelay.Tick += (_, _) => { searchDelay.Stop(); RunSearch(); };
        searchBox.TextChanged += (_, _) => { searchDelay.Stop(); searchDelay.Start(); };
        BuildTitle();
        SizeChanged += (_, _) => { var (c, l) = (ActualWidth < 1100, ActualHeight < 620); if (c != compact || l != low) { (compact, low) = (c, l); BuildSidebar(); BuildTitle(); } };
        StateChanged += (_, _) => FitState();
        PreviewKeyDown += OnKey;
        MouseDown += (_, e) => { if (e.ChangedButton == MouseButton.XButton1 && modal.Content == null && layer.Content == null) Back(); };
        Downloads.Changed += () => Dispatcher.BeginInvoke(() => DownloadsChanged?.Invoke());
        Closed += (_, _) => { (layer.Content as IDisposable)?.Dispose(); Downloads.Dispose(); Settings.Save(); };
        ShowProfiles();
        _ = UpdateLoop();
    }

    public event Action? DownloadsChanged;

    static UIElement Backdrop()
    {
        // Poświata przy dolnej krawędzi, jak na makiecie.
        var glow = new Ellipse { Height = 120, Margin = new(-60, 0, -60, -92), VerticalAlignment = VerticalAlignment.Bottom, Fill = new RadialGradientBrush(Ui.Hex("#C07A22F0"), Ui.Hex("#007A22F0")) };
        return Ui.Layers(new Rectangle { Fill = new LinearGradientBrush(Ui.Hex("#020318"), Ui.Hex("#03021C"), 90) }, glow);
    }

    // ───── Ramka okna

    void ApplyChrome() => WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 54, ResizeBorderThickness = new(6), GlassFrameThickness = new(0, 0, 0, 1), CornerRadius = new(0), UseAeroCaptionButtons = false });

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
        foreach (var w in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) titleBar.ColumnDefinitions.Add(new() { Width = w });
        titleBar.Children.Add(new Border { BorderBrush = Ui.Solid("#1D1B3C"), BorderThickness = new(0, 0, 0, 1), Background = Ui.Solid("#80060718") }.Set(b => Grid.SetColumnSpan(b, 3)));

        var brand = Ui.Row(8, new LogoMark { Height = 24, VerticalAlignment = VerticalAlignment.Center }, Ui.Text("KINORA", 21, FontWeights.Bold).Set(t => t.FontFamily = Ui.Title),
            compact ? null : new Rectangle { Width = 1, Height = 22, Fill = Ui.Solid("#3A3660") }.Margin(12), compact ? null : Ui.Text("Premium Cinema", 14.5, FontWeights.Medium, Ui.Solid("#E4E0F5")).Margin(12)).Margin(31, 0, 20);
        titleBar.Children.Add(brand);

        if (Session != null)
        {
            var field = Ui.Field(searchBox, S.T("search"), "search", 41, 20.5);
            (searchBox.FontSize, field.MaxWidth) = (17, 616);
            ((TextBlock)field.Children[1]).FontSize = 17.5;
            ((TextBlock)field.Children[1]).Margin = new(62, 0, 14, 0);
            ((FrameworkElement)field.Children[2]).Margin = new(19, 0, 0, 0);
            searchBox.Padding = new(59, 0, 40, 0);
            searchHost.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star), MaxWidth = 616 });
            searchHost.Children.Add(Live(field));
            // Na makiecie pole zaczyna się 90 px za napisem.
            searchHost.Margin = compact ? new(0) : new(68, 2, 60, 0);
            titleBar.Children.Add(searchHost);
            Grid.SetColumn(searchHost, 1);

            var bell = Ui.Button("Button", Icons.Make("bell", 30, null, 1.7), OpenBell, 44, 22, S.T("news"));
            bell.Width = 44;
            bellDot = new Border { Width = 11, Height = 11, CornerRadius = new(6), Background = Ui.Res("Bar"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 3, 3, 0), IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            var avatar = Ui.Button("Button", Pictures.Avatar(Session.Api.Avatar(Session.Profile.UserId, Session.Profile.ImageTag), Session.Profile.UserName, 44), ShowProfiles, 46, 23, S.T("switch"));
            (avatar.Width, avatar.ToolTip) = (46, S.T("switch"));
            accountHost.Children.Add(Ui.Row(30, Live(Ui.Layers(bell, bellDot)), Live(avatar), new Rectangle { Width = 1, Height = 22, Fill = Ui.Solid("#3A3660") }.Margin(-11)));
        }

        Button Control(string icon, string name, Action click, double size)
        {
            var b = Ui.Button("Button", Icons.Make(icon, size, null, 2), click, 40, 8, S.T(name));
            (b.Width, b.ToolTip) = (47, S.T(name));
            return Live(b);
        }
        maxButton = Control("max", "maximize", ToggleMax, 19);
        var controls = Ui.Row(0, accountHost, Control("min", "minimize", () => WindowState = WindowState.Minimized, 21).Margin(9), maxButton, Control("close", "close", Close, 21)).Margin(0, 0, 14);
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

    public void BuildSidebar()
    {
        if (Session == null) { sidebar.Content = null; return; }
        var items = new StackPanel();

        Button Item(string id, string icon, string text, Action go, bool sub = false, UIElement? right = null)
        {
            var active = nav == id;
            var label = Ui.Text(text, sub ? 16.5 : 18.5, active ? FontWeights.SemiBold : FontWeights.Medium);
            UIElement glyph = Icons.Make(icon, sub ? 23 : 27, null, sub ? 1.6 : 1.8);
            var row = compact ? Ui.Layers(((FrameworkElement)glyph).Align(HorizontalAlignment.Center)) : (UIElement)Ui.Between(Ui.Row(sub ? 16 : 26, glyph, label), right);
            var b = Ui.Button(active ? "Primary" : "Button", row, go, compact && low ? 37 : sub ? 35.6 : active ? 46 : 47.2, 12, text);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            b.Padding = compact ? new(0) : new(sub ? 55 : 25.5, 0, 12, 0);
            if (compact) b.ToolTip = text;
            AutomationProperties.SetAutomationId(b, "nav-" + id);
            return b;
        }

        items.Children.Add(Item("start", "home", S.T("start"), () => Open(new HomePage(), "start")));
        items.Children.Add(Item("discover", "compass", S.T("discover"), () => Open(new DiscoverPage(), "discover")).Margin(0, nav == "start" ? 5 : 0));
        if (compact)
            items.Children.Add(Item("library", "film", S.T("library"), () => Open(new LibrariesPage(), "library")));
        else
        {
            items.Children.Add(Item("library", "film", S.T("library"), () => { libraryOpen = !libraryOpen; BuildSidebar(); }, false,
                ((FrameworkElement)Icons.Make(libraryOpen ? "down" : "right", 15, null, 3)).Margin(0, 0, 4)).Set(b => AutomationProperties.SetHelpText(b, libraryOpen ? "−" : "+")));
            if (libraryOpen)
                items.Children.Add(new Border { Height = 2 });
            if (libraryOpen)
                foreach (var v in Session.Views) items.Children.Add(Item(v.Id, Session.IconFor(v), v.Name, () => Open(new LibraryPage(v), v.Id), true));
        }
        items.Children.Add(new Rectangle { Height = 1.4, Fill = Ui.Solid("#3A3668"), Margin = compact ? new(10, 5, 10, 5) : new(10, 9, 10, 8) });
        if (Session.HasLiveTv && compact) items.Children.Add(Item("livetv", "live", S.T("livetv"), () => Open(new LiveTvPage(), "livetv")));
        items.Children.Add(Item("mylist", "star", S.T("mylist"), () => Open(new MyListPage(), "mylist")));
        items.Children.Add(Item("downloads", "download", S.T("downloads"), () => Open(new DownloadsPage(), "downloads")));
        items.Children.Add(Item("settings", "gear", S.T("settings"), () => Open(new SettingsPage(), "settings")));

        var logo = compact && low ? new Border { Height = 10 } : compact ? (UIElement)new LogoMark { Height = 26, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 18, 0, 16) }
            : Ui.Column(0, new LogoMark { Height = 57, HorizontalAlignment = HorizontalAlignment.Center, Effect = new DropShadowEffect { Color = Ui.Hex("#8A2BFF"), BlurRadius = 24, ShadowDepth = 0, Opacity = .45 } }.Margin(0, 23),
                Ui.Spaced("KINORA", 27.5, 7.6, FontWeights.SemiBold).Margin(0, 9), Ui.Spaced("PREMIUM CINEMA", 10.8, 2.9, FontWeights.SemiBold).Margin(0, 2, 0, 28));

        var p = Session.Profile;
        var picture = Pictures.Avatar(Session.Api.Avatar(p.UserId, p.ImageTag), p.UserName, compact ? 40 : 66);
        var account = Ui.Button("Card", compact ? picture : Ui.Layers(new Border { CornerRadius = new(16), Background = new LinearGradientBrush(Ui.Hex("#241B48"), Ui.Hex("#15112F"), 90) },
            Ui.Between(Ui.Row(12, picture, Ui.Column(6, Ui.Text(p.UserName, 17.5), Ui.Badge(S.T("premium"), 13)).Align(HorizontalAlignment.Left)).Margin(6), ((FrameworkElement)Icons.Make("right", 17, null, 2.8)).Margin(0, 0, 12))), ShowProfiles, compact ? 48 : 77, compact ? 24 : 16, S.T("switch"));
        if (compact) account.Width = 48;

        var panel = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(logo, Dock.Top);
        panel.Children.Add(logo);
        account.Margin = compact ? new(0, 8, 0, 14) : new(11, 8, 11, 16);
        DockPanel.SetDock(account, Dock.Bottom);
        panel.Children.Add(account);
        panel.Children.Add(Ui.Scroll(items).Set(s => s.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden).Margin(compact ? 9 : 11, 0, compact ? 9 : 11));

        var glow = new LinearGradientBrush(Ui.Hex("#006A1FD0"), Ui.Hex("#706A1FD0"), 90);
        sidebar.Content = new Border
        {
            Width = compact ? 72 : 254, Margin = new(12, 12, 0, 16), CornerRadius = new(18), BorderThickness = new(1.2),
            BorderBrush = new LinearGradientBrush(Ui.Hex("#2E2A58"), Ui.Hex("#7A35C0"), 90), Background = new LinearGradientBrush(Ui.Hex("#0C0C27"), Ui.Hex("#07071E"), 90),
            Child = Ui.Layers(compact ? null : new Wave { VerticalAlignment = VerticalAlignment.Bottom, Height = 230, IsHitTestVisible = false },
                new Border { Height = 40, VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new(0, 0, 17, 17), Background = glow, IsHitTestVisible = false }, panel),
        };
    }

    /// <summary>Świetlna fala nad kartą profilu.</summary>
    class Wave : FrameworkElement
    {
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
            dc.DrawRectangle(new RadialGradientBrush(Ui.Hex("#5A7A20F0"), Ui.Hex("#007A20F0")) { Center = new(.72, .42), GradientOrigin = new(.72, .36), RadiusX = .9, RadiusY = .41 }, null, new Rect(0, 0, w, h));
            Geometry Line(double shift) => Geometry.Parse(FormattableString.Invariant($"M0,{h * .4 + shift} C{w * .3},{h * .5 + shift} {w * .5},{h * .4} {w * .68},{h * .31 - shift} S{w * .9},{h * .24 - shift} {w},{h * .26 - shift}"));
            foreach (var (shift, alpha) in new[] { (9, 40), (4, 70), (-5, 45) }) dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb((byte)alpha, 150, 50, 255)), 1), Line(shift));
            foreach (var (width, alpha) in new[] { (22, 18), (13, 26), (7, 50), (3.4, 120) }) dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb((byte)alpha, 165, 50, 255)), width), Line(0));
            dc.DrawGeometry(null, new Pen(new LinearGradientBrush(new GradientStopCollection { new(Ui.Hex("#7A2BE8"), 0), new(Ui.Hex("#F0A0FF"), .6), new(Ui.Hex("#C060FF"), 1) }, 0), 1.6), Line(0));
            dc.Pop();
        }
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
        (view as FrameworkElement)!.Margin = new(0, fullscreen ? 0 : 54, 0, 0);
        var old = layer.Content;
        layer.Content = view;
        // Poprzedni odtwarzacz ma własne okno i dźwięk, więc sam nie zniknie.
        (old as IDisposable)?.Dispose();
    }

#if DEBUG
    public string LayerName => layer.Content?.GetType().Name ?? "";
    public object? Layer => layer.Content;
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
            if (layer.Content is FrameworkElement f) f.Margin = new(0, value ? 0 : 54, 0, 0);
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

    /// <summary>Po zmianie języka budujemy wszystko od nowa.</summary>
    public void Rebuild()
    {
        S.Use(Settings.Language);
        BuildTitle();
        Open(new SettingsPage(), "settings");
    }
}

/// <summary>Warstwa na całe okno, która sama obsługuje klawisze.</summary>
interface ILayer { bool Key(KeyEventArgs e); }
