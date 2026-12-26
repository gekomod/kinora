using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Kinora.Core;

namespace Kinora.App.Player;

/// <summary>Przezroczyste okno nad obrazem: WPF nie potrafi rysować na oknie mpv.</summary>
class PlayerOverlay : Window
{
    readonly PlayerView player;
    readonly Grid root = new() { Background = Ui.Solid("#01000000") };
    readonly Grid controls = new();
    readonly ContentControl center = new() { Focusable = false, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock time = Ui.Text("", 16.5), hint = Ui.Text("", 14);
    readonly SeekBar bar = new() { Height = 26 };
    readonly SeekBar volume = new() { Height = 26, Width = 110, Maximum = 100 };
    readonly Button play, mute, next, full, tracks;
    readonly DispatcherTimer hide = new() { Interval = TimeSpan.FromSeconds(3) }, click = new() { Interval = TimeSpan.FromMilliseconds(260) };
    readonly System.Windows.Controls.Primitives.Popup menu = new() { StaysOpen = false, AllowsTransparency = true, Placement = System.Windows.Controls.Primitives.PlacementMode.Top, VerticalOffset = -10 };
    FrameworkElement? target;
    Window? owner;
    Point lastMouse;
    bool failed;
    public bool Failed => failed;

    public PlayerOverlay(PlayerView player)
    {
        this.player = player;
        (WindowStyle, AllowsTransparency, Background, ShowInTaskbar, ShowActivated, ResizeMode, FontFamily, Title) = (WindowStyle.None, true, Brushes.Transparent, false, false, ResizeMode.NoResize, Ui.Body, "KINORA – player");
        Foreground = Brushes.White;
        var item = player.What.Item;
        var live = player.What.Live != null;

        play = Ui.Round("pause", S.T("pause"), () => player.Mpv?.TogglePause(), 62, "Primary");
        mute = Ui.Round("volume", S.T("volume"), () => player.Muted = !player.Muted, 44, "Button");
        next = Ui.Round("next", S.T("nextepisode"), player.PlayNext, 48);
        full = Ui.Round("full", S.T("fullscreen"), () => MainWindow.Shell.Fullscreen = !MainWindow.Shell.Fullscreen, 48);
        tracks = Ui.Pill("Ghost", "subtitles", S.T("sound") + " / " + S.T("subtitles").ToLower(), OpenTracks, 48);
        var fit = Ui.Round("fit", S.T("fit"), () => player.Fill = !player.Fill, 48);
        var left = Ui.Row(14, live ? null : Ui.Round("back10", "−10 s", () => player.SeekBy(-10), 48), play, live ? null : Ui.Round("fwd10", "+10 s", () => player.SeekBy(10), 48), next, mute.Margin(8), volume, live ? null : time.Margin(12));
        volume.Changed += v => player.Volume = v;
        bar.Changed += v => { player.Mpv?.Seek(v); Wake(); };
        bar.Hovered += v => hint.Text = v is { } s ? Format.Time((long)s) : "";

        var api = MainWindow.Shell.Session!.Api;
        var title = Ui.Wrap(item.Type == "Episode" ? item.SeriesName ?? item.Name : item.Name, 38, null, 2).Set(t => { t.FontFamily = Ui.Title; t.FontWeight = FontWeights.Bold; });
        var brand = Ui.Column(8, Pictures.Logo(player.What.Local == null && !live ? api.Logo(item) : null, title, 380, 110, HorizontalAlignment.Left), item.Type == "Episode" ? Ui.Text($"S{item.ParentIndexNumber ?? 0}:O{item.IndexNumber ?? 0}  {item.Name}", 19) : live ? Ui.Text(item.CurrentProgram?.Name ?? "", 19) : null);
        var bottom = Ui.Column(14, Ui.Layers(brand, hint.Align(HorizontalAlignment.Center, VerticalAlignment.Bottom)), live ? null : bar, Ui.Between(left, tracks, fit.Margin(14), full.Margin(14))).Margin(40, 0, 40, 30);
        bottom.VerticalAlignment = VerticalAlignment.Bottom;
        controls.Children.Add(new Border { VerticalAlignment = VerticalAlignment.Bottom, Height = 380, Background = new LinearGradientBrush(Ui.Hex("#01020318"), Ui.Hex("#E8020318"), 90), IsHitTestVisible = false });
        controls.Children.Add(new Border { VerticalAlignment = VerticalAlignment.Top, Height = 120, Background = new LinearGradientBrush(Ui.Hex("#B0020318"), Ui.Hex("#01020318"), 90), IsHitTestVisible = false });
        controls.Children.Add(bottom);
        controls.Children.Add(Ui.Round("left", S.T("back"), MainWindow.Shell.StopPlaying, 50).Align(HorizontalAlignment.Left, VerticalAlignment.Top).Margin(40, 26));
        root.Children.Add(controls);
        root.Children.Add(center);
        Content = root;
        center.Content = Ui.Spinner(64);

        // Zwykłe kliknięcie to pauza, dwuklik to pełny ekran; stąd krótkie czekanie.
        click.Tick += (_, _) => { click.Stop(); player.Mpv?.TogglePause(); Wake(); };
        root.MouseLeftButtonDown += (_, e) =>
        {
            if (failed || e.OriginalSource != root) return;
            if (e.ClickCount == 2) { click.Stop(); MainWindow.Shell.Fullscreen = !MainWindow.Shell.Fullscreen; } else click.Start();
        };
        root.MouseWheel += (_, e) => player.Volume += Math.Sign(e.Delta) * 5;
        MouseMove += (_, e) => { var p = e.GetPosition(this); if (p != lastMouse) { lastMouse = p; Wake(); } };
        PreviewKeyDown += (_, e) => { if (player.Key(e)) e.Handled = true; };
        hide.Tick += (_, _) => { if (menu.IsOpen || failed || player.Mpv is not { Paused: false, Loaded: true } || bar.IsMouseOver) return; hide.Stop(); controls.Visibility = Visibility.Collapsed; Cursor = Cursors.None; };
        Sync();
    }

    public void Attach(Window owner, FrameworkElement target)
    {
        (this.owner, this.target, Owner) = (owner, target, owner);
        Show();
        target.LayoutUpdated += Follow;
        owner.LocationChanged += Follow;
        Follow(null, EventArgs.Empty);
        Wake();
    }

    /// <summary>Alt+F4 trafia tutaj, bo to okno ma fokus, a użytkownik zamyka aplikację.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (player.Disposed || owner == null) return;
        e.Cancel = true;
        // Gdy zamyka się samo okno główne, Windows zabiera to okno razem z nim.
        Dispatcher.BeginInvoke(() => { if (!player.Disposed && PresentationSource.FromVisual(owner) != null) owner.Close(); });
    }

    protected override void OnClosed(EventArgs e)
    {
        hide.Stop();
        click.Stop();
        menu.IsOpen = false;
        if (target != null) target.LayoutUpdated -= Follow;
        if (owner != null) owner.LocationChanged -= Follow;
        base.OnClosed(e);
    }

    [DllImport("user32.dll")] static extern bool SetWindowPos(nint window, nint after, int x, int y, int w, int h, uint flags);
    (int, int, int, int) last;
    void Follow(object? sender, EventArgs e)
    {
        if (target is not { IsVisible: true } || PresentationSource.FromVisual(target) == null || owner!.WindowState == WindowState.Minimized) return;
        var a = target.PointToScreen(new(0, 0));
        var b = target.PointToScreen(new(target.ActualWidth, target.ActualHeight));
        var now = ((int)a.X, (int)a.Y, (int)(b.X - a.X), (int)(b.Y - a.Y));
        if (now == last || now.Item3 <= 0) return;
        last = now;
        SetWindowPos(new WindowInteropHelper(this).Handle, 0, now.Item1, now.Item2, now.Item3, now.Item4, 0x0014);
    }

    public void Wake()
    {
        controls.Visibility = Visibility.Visible;
        Cursor = Cursors.Arrow;
        hide.Stop();
        hide.Start();
        Sync();
    }

    public void Error(string text)
    {
        failed = true;
        Wake();
        center.Content = Ui.Popover(Ui.Message("info", text, Ui.Pill("Primary", null, S.T("retry"), player.Retry, 46), Ui.Pill("Ghost", null, S.T("close"), MainWindow.Shell.StopPlaying, 46)));
    }

    bool? shownPaused, shownMuted, shownFull;
    public void Sync()
    {
        var m = player.Mpv;
        if (!failed) center.Visibility = m is { Buffering: false } ? Visibility.Collapsed : Visibility.Visible;
        else center.Visibility = Visibility.Visible;
        next.Visibility = player.Next != null ? Visibility.Visible : Visibility.Collapsed;
        void Icon(ref bool? shown, bool now, Button b, string on, string off, double size) { if (shown == now) return; shown = now; b.Content = Icons.Make(now ? on : off, size); }
        Icon(ref shownPaused, m?.Paused ?? false, play, "play", "pause", 26);
        Icon(ref shownMuted, player.Muted || player.Volume == 0, mute, "mute", "volume", 24);
        Icon(ref shownFull, MainWindow.Shell.Fullscreen, full, "window", "full", 21);
        volume.Set(player.Muted ? 0 : player.Volume);
        if (m == null) return;
        bar.Maximum = m.Duration;
        bar.Set(m.Position);
        time.Text = $"{Format.Time((long)m.Position)} / {Format.Time((long)m.Duration)}";
        tracks.Visibility = m.Tracks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Zawartość otwartego menu.</summary>
    public UIElement? Menu => menu.IsOpen ? menu.Child : null;
    /// <summary>Dla testów: okno w tle traci mysz, a wtedy Windows samo zamyka menu.</summary>
    public bool MenuStays { set => menu.StaysOpen = value; }

    void FindSubtitles()
    {
        UIElement? mine = null;
        // Po pobraniu zamykamy tylko to okienko, nie menu otwarte w międzyczasie.
        mine = Ui.Popover(new SubtitleSearch(player, () => { if (menu.Child == mine) menu.IsOpen = false; }));
        menu.PlacementTarget = tracks;
        menu.Child = mine;
        menu.IsOpen = true;
    }

    public void OpenTracks()
    {
        if (player.Mpv is not { } m) return;
        StackPanel List(string type, string title, bool off)
        {
            var column = Ui.Column(2, Ui.Text(title, 17, FontWeights.Bold).Margin(14, 4, 0, 8));
            void Add(string text, bool selected, int? id)
            {
                var b = Ui.Button("Button", Ui.Between(Ui.Text(text, 15.5).Set(t => t.MaxWidth = 300), selected ? ((FrameworkElement)Icons.Make("check", 16, Ui.Solid("#D77BFF"), 2.6)).Margin(14) : null), () => { m.Select(type, id); menu.IsOpen = false; }, 40, 8, text);
                (b.HorizontalContentAlignment, b.Padding) = (HorizontalAlignment.Stretch, new(14, 0, 12, 0));
                column.Children.Add(b);
            }
            var list = m.Tracks.Where(t => t.Type == type).ToList();
            if (off) Add(S.T("off"), list.All(t => !t.Selected), null);
            foreach (var t in list) Add(t.Title, t.Selected, t.Id);
            if (off && player.CanFindSubtitles)
            {
                var find = Ui.Button("Button", Ui.Row(10, Icons.Make("search", 16), Ui.Text(S.T("findsubs"), 15.5)), FindSubtitles, 40, 8, S.T("findsubs"));
                (find.HorizontalContentAlignment, find.Padding) = (HorizontalAlignment.Left, new(14, 0, 12, 0));
                column.Children.Add(find);
            }
            column.MinWidth = 220;
            return column;
        }
        menu.PlacementTarget = tracks;
        menu.Child = Ui.Popover(Ui.Scroll(Ui.Row(12, List("audio", S.T("sound"), false), List("sub", S.T("subtitles"), true)).Margin(12, 12, 12, 12)).Set(s => s.MaxHeight = 420));
        menu.IsOpen = true;
    }
}

/// <summary>Pasek przewijania i głośności.</summary>
class SeekBar : FrameworkElement
{
    double value, preview = -1;
    public double Maximum { get; set; }
    public event Action<double>? Changed;
    public event Action<double?>? Hovered;

    public SeekBar() => Cursor = Cursors.Hand;
    /// <summary>Nowa wartość z odtwarzacza; w trakcie przeciągania ignorowana.</summary>
    public void Set(double v) { if (IsMouseCaptured) return; value = v; InvalidateVisual(); }

    double At(MouseEventArgs e) => Math.Clamp(e.GetPosition(this).X / Math.Max(1, ActualWidth), 0, 1) * Maximum;
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { CaptureMouse(); value = At(e); InvalidateVisual(); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { preview = At(e); Hovered?.Invoke(preview); if (IsMouseCaptured) value = preview; InvalidateVisual(); }
    protected override void OnMouseLeave(MouseEventArgs e) { preview = -1; Hovered?.Invoke(null); InvalidateVisual(); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!IsMouseCaptured) return; ReleaseMouseCapture(); Changed?.Invoke(value); e.Handled = true; }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, y = ActualHeight / 2, h = IsMouseOver ? 9 : 7;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, ActualHeight));
        dc.DrawRoundedRectangle(Ui.Solid("#59D8CCF5"), null, new Rect(0, y - h / 2, w, h), h / 2, h / 2);
        if (Maximum <= 0) return;
        var x = Math.Clamp(value / Maximum, 0, 1) * w;
        if (x > 0) dc.DrawRoundedRectangle(Ui.Res("Bar"), null, new Rect(0, y - h / 2, x, h), h / 2, h / 2);
        dc.DrawEllipse(new RadialGradientBrush(Ui.Hex("#80B02FFA"), Ui.Hex("#00B02FFA")), null, new Point(x, y), 15, 15);
        dc.DrawEllipse(Brushes.White, null, new Point(x, y), 7.5, 7.5);
    }
}
