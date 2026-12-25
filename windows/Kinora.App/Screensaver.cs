using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Kinora.App.Views;
using Kinora.Core;
using Kinora.Shared;

namespace Kinora.App;

/// <summary>
/// Wygaszacz w osobnym oknie nad aplikacją, bo obraz filmu (mpv) to okno systemowe, którego WPF nie przykryje.
/// Okno bierze fokus, więc klawisz i klik, które je zamykają, nie trafiają w nic pod spodem.
/// </summary>
class Screensaver : Window
{
    public static long Delay = 120_000;
    /// <summary>Tylko testy: na maszynie CI okno nie zawsze dostaje fokus.</summary>
    public static bool IgnoreFocus;

    static readonly TimeSpan Slide = TimeSpan.FromSeconds(12);
    readonly Grid pictures = new();
    readonly StackPanel caption = new() { Margin = new(44) };
    readonly DispatcherTimer timer = new() { Interval = Slide };
    List<Item> items = [];
    int index;
    Point? mouse;

    /// <summary>Sprawdza co sekundę, czy pora na wygaszacz.</summary>
    public static void Watch(MainWindow owner)
    {
        var clock = new SaverClock(Environment.TickCount64);
        Screensaver? shown = null;
        var tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        tick.Tick += (_, _) =>
        {
            if (shown != null) return;
            var active = owner.WindowState != WindowState.Minimized && (IgnoreFocus || Application.Current.Windows.OfType<Window>().Any(w => w.IsActive));
            var busy = !owner.Settings.Screensaver || !active || owner.Layer is TrailerView || owner.Layer is Player.PlayerView { Playing: true };
            if (!clock.Due(Environment.TickCount64, Idle(), busy, Delay)) return;
            var previous = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
            shown = new Screensaver(owner);
            shown.Closed += (_, _) => { shown = null; clock.Touch(Environment.TickCount64); previous?.Activate(); };
            shown.Show();
        };
        tick.Start();
        owner.Closed += (_, _) => tick.Stop();
    }

    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size, Time; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    static long Idle()
    {
        var info = new LastInput { Size = 8 };
        return GetLastInputInfo(ref info) ? unchecked((uint)Environment.TickCount - info.Time) : 0;
    }

    Screensaver(MainWindow owner)
    {
        Owner = owner;
        (WindowStyle, ResizeMode, ShowInTaskbar, Background, Cursor, FontFamily, Foreground, Title) =
            (WindowStyle.None, ResizeMode.NoResize, false, Brushes.Black, Cursors.None, Ui.Body, Brushes.White, "KINORA – screensaver");
        caption.Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 0, Color = Colors.Black };
        Content = new Grid { ClipToBounds = true, Children = { pictures, caption } };
        // Dokładnie na treści okna, także zmaksymalizowanego i na drugim monitorze.
        SourceInitialized += (_, _) =>
        {
            var area = (FrameworkElement)owner.Content;
            var (a, b) = (area.PointToScreen(new(0, 0)), area.PointToScreen(new(area.ActualWidth, area.ActualHeight)));
            SetWindowPos(new WindowInteropHelper(this).Handle, 0, (int)a.X, (int)a.Y, (int)(b.X - a.X), (int)(b.Y - a.Y), 0x0004);
        };
        PreviewKeyDown += (_, e) => { e.Handled = true; Close(); };
        // Zamykamy po puszczeniu przycisku, żeby puszczenie nie trafiło w aplikację.
        PreviewMouseUp += (_, e) => { e.Handled = true; Close(); };
        PreviewMouseWheel += (_, e) => { e.Handled = true; Close(); };
        PreviewTouchUp += (_, e) => { e.Handled = true; Close(); };
        MouseMove += (_, e) =>
        {
            var at = e.GetPosition(this);
            mouse ??= at;
            if ((at - mouse.Value).Length > 12) Close();
        };
        timer.Tick += (_, _) => { index++; Next(); };
        Closed += (_, _) => timer.Stop();
        Loaded += async (_, _) =>
        {
            Next();
            timer.Start();
            if (owner.Session?.Api is not { } api) return;
            try { items = await api.Featured(30); }
            catch (Exception e) when (Session.IsNetwork(e)) { return; }
            Next();
        };
    }

    async void Next()
    {
        var item = items.Count > 0 ? items[index % items.Count] : null;
        var url = item == null ? null : Shell?.Session?.Api.Backdrop(item);
        var bitmap = url == null ? null : await Pictures.Load(url, 1920);
        // Napis wędruje po rogach, żeby nic nie świeciło stale w jednym miejscu.
        var right = index % 4 is 1 or 2;
        var align = right ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        caption.HorizontalAlignment = align;
        caption.VerticalAlignment = index % 4 < 2 ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        caption.Children.Clear();
        void Line(string text, double size, FontWeight weight) =>
            caption.Children.Add(new TextBlock { Text = text, FontSize = size, FontWeight = weight, HorizontalAlignment = align });
        Line(item?.Name ?? "KINORA", 30, FontWeights.Bold);
        if (item?.ProductionYear is { } year) Line(year.ToString(), 17, FontWeights.Normal);
        Line(DateTime.Now.ToString("HH:mm"), 44, FontWeights.Light);
        if (bitmap == null) return;

        var zoom = new ScaleTransform(1, 1);
        var image = new Image { Source = bitmap, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransform = zoom, RenderTransformOrigin = new(.5, .5), Opacity = 0 };
        pictures.Children.Add(image);
        var grow = new DoubleAnimation(1, 1.07, Slide + TimeSpan.FromSeconds(2));
        zoom.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        zoom.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(1.5));
        fade.Completed += (_, _) => { while (pictures.Children.Count > 1 && pictures.Children[0] != image) pictures.Children.RemoveAt(0); };
        image.BeginAnimation(OpacityProperty, fade);
    }

    static MainWindow? Shell => MainWindow.Shell;
}
