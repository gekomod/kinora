using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Kinora.Setup.Engine;
using Kinora.Shared;
using Path = System.Windows.Shapes.Path;

namespace Kinora.Setup
{
    /// <summary>Okno instalatora. Położenia i rozmiary są w pikselach makiety (okno 537×345), K powiększa całość.</summary>
    class SetupWindow : Window
    {
        const double K = 1, Round = 14 * K, W = 537, H = 345, Bar = 35, Foot = 284, Edge = 20;
        static readonly FontFamily Body = new FontFamily(new Uri("pack://application:,,,/"), "./Fonts/#Figtree");
        static readonly FontFamily Title2 = new FontFamily(new Uri("pack://application:,,,/"), "./Fonts/#Montserrat");

        public int ExitCode { get; private set; } = 1;
        readonly bool update;
        readonly WindowsSystem system = new WindowsSystem();
        readonly string? removeDir;
        readonly long size;
        Canvas page = new Canvas();
        readonly Grid host = new Grid();

        bool accepted, desktop = true, startMenu = true, runAfter;
        string folder;
        string target = "";
        CancellationTokenSource? work;

        public SetupWindow(bool remove, bool update, string? dir)
        {
            this.update = update;
            removeDir = remove ? dir : null;
            Title = remove ? Texts.WindowRemove : Texts.Window;
            (Width, Height, WindowStyle, AllowsTransparency, ResizeMode) = (W * K + 24, H * K + 24, WindowStyle.None, true, ResizeMode.CanMinimize);
            (Background, FontFamily, WindowStartupLocation, UseLayoutRounding) = (Brushes.Transparent, Body, WindowStartupLocation.CenterScreen, true);
            Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/kinora.ico"));
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            var installed = remove ? null : WindowsSystem.InstalledDir;
            folder = dir ?? installed ?? App.DefaultDir;
            if (installed != null) (desktop, startMenu) = (system.HasShortcut(Shortcut.Desktop), system.HasShortcut(Shortcut.StartMenu));
            if (!remove)
                try { using (var stream = App.PayloadStream) if (stream != null) using (var payload = new Payload(stream)) size = payload.Size; }
                catch (InvalidDataException) { size = -1; }

            var frame = new Grid { Width = W * K, Height = H * K, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            frame.Children.Add(new Border { CornerRadius = new CornerRadius(Round), Background = new LinearGradientBrush(C("#0C1019"), C("#0F131C"), 90), Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 22, ShadowDepth = 0, Opacity = .7 } });
            var clip = new Grid { Clip = new RectangleGeometry(new Rect(0, 0, W * K, H * K), Round, Round) };
            clip.Children.Add(host);
            clip.Children.Add(TitleBar());
            frame.Children.Add(clip);
            frame.Children.Add(new Border { CornerRadius = new CornerRadius(Round), BorderThickness = new Thickness(1.5), IsHitTestVisible = false, BorderBrush = FrameLine() });
            Content = frame;

            KeyDown += (_, e) => { if (e.Key == Key.Escape) TryClose(); };
            Closing += (_, e) => { if (work != null) { e.Cancel = true; work.Cancel(); } };
            if (remove) Remove();
            else if (size < 0) Problem(Texts.Failed, Texts.Broken, null);
            else if (update && installed != null) { target = installed; folder = installed; Loaded += (_, __) => Install(); }
            else Welcome();
        }

        // ───── Klocki

        static Color C(string c) => (Color)ColorConverter.ConvertFromString(c);
        static Brush B(string c) => new SolidColorBrush(C(c));

        /// <summary>Ramka okna: jasna u góry, ciemna po bokach, nieco jaśniejsza u dołu.</summary>
        static Brush FrameLine() => new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(C("#9CA0B2"), 0), new GradientStop(C("#666A7C"), .08), new GradientStop(C("#454959"), .4), new GradientStop(C("#454959"), .9), new GradientStop(C("#656976"), 1),
        }, 90);

        void Clear() { page = new Canvas(); host.Children.Clear(); host.Children.Add(page); }

        T Put<T>(T e, double x, double y) where T : UIElement { Canvas.SetLeft(e, x * K); Canvas.SetTop(e, y * K); page.Children.Add(e); return e; }

        /// <summary>Tekst z podanym środkiem pierwszego wiersza i odstępem między wierszami.</summary>
        TextBlock Text(string text, double x, double middle, double size, bool bold = false, double width = double.NaN, double line = 18, string color = "#ECEDF3")
        {
            return Put(new TextBlock { Text = text, FontSize = size * K, FontWeight = bold ? FontWeights.Bold : FontWeights.Medium, Foreground = B(bold ? "#FFFFFF" : color), LineHeight = line * K, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, Width = width * K, TextWrapping = double.IsNaN(width) ? TextWrapping.NoWrap : TextWrapping.Wrap }, x, middle - line * .52);
        }

        /// <summary>Ikona, tytuł i opis u góry kroku.</summary>
        TextBlock Head(string icon, double x, double y, double size, string title, string hint, double left, double titleAt, double hintAt)
        {
            Put(Glyph(icon, size), x, y);
            Text(title, left, titleAt, 19.5, true);
            return Text(hint, left, hintAt, 14);
        }

        static readonly string Gear = MakeGear();
        const string Doc = "M14.5,2.5 H6.5 A2,2 0 0 0 4.5,4.5 V19.5 A2,2 0 0 0 6.5,21.5 H17.5 A2,2 0 0 0 19.5,19.5 V7.5 Z M14.5,2.5 V7.5 H19.5 M8.6,12.4 H15.4 M8.6,16 H14.4",
            FolderShape = "M2,6.5 A1.8,1.8 0 0 1 3.8,4.7 H8.4 L10.6,7.2 H20.2 A1.8,1.8 0 0 1 22,9 V18.2 A1.8,1.8 0 0 1 20.2,20 H3.8 A1.8,1.8 0 0 1 2,18.2 Z",
            Tray = "M12,2 V15.6 M6.4,10.4 L12,16 L17.6,10.4 M2,17 V20 A1.6,1.6 0 0 0 3.6,21.6 H20.4 A1.6,1.6 0 0 0 22,20 V17",
            Drive = "M6.2,5 H17.8 L22,15 V18.4 A1.6,1.6 0 0 1 20.4,20 H3.6 A1.6,1.6 0 0 1 2,18.4 V15 Z M2.2,15 H21.8 M15.4,17.5 H15.5 M18.4,17.5 H18.5",
            Tick = "M12,1.5 A10.5,10.5 0 1 1 11.99,1.5 Z M7.3,12.4 L10.6,15.7 L16.9,8.9",
            Bin = "M3.5,6 H20.5 M9,6 V3 H15 V6 M5.5,6 L6.5,21 H17.5 L18.5,6 M10,10 V17 M14,10 V17",
            Info = "M12,2 A10,10 0 1 1 11.99,2 Z M12,11 V17 M12,7.2 V7.3";

        static string MakeGear()
        {
            var text = new System.Text.StringBuilder();
            for (var i = 0; i < 8; i++)
                foreach (var (turn, radius) in new[] { (-15.5, 7.9), (-9.5, 10.4), (9.5, 10.4), (15.5, 7.9) })
                {
                    var a = (i * 45 + turn) * Math.PI / 180;
                    text.Append(FormattableString.Invariant($"{(text.Length == 0 ? "M" : "L")}{12 + radius * Math.Sin(a):0.##},{12 - radius * Math.Cos(a):0.##} "));
                }
            return text + "Z M12,9 A3,3 0 1 1 11.99,9 Z";
        }

        static UIElement Glyph(string data, double size, Brush? brush = null, double thickness = 1.75)
        {
            var canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(new Path { Data = Geometry.Parse(data), Stroke = brush ?? Brushes.White, StrokeThickness = thickness, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
            return new Viewbox { Width = size * K, Height = size * K, Child = canvas };
        }

        Button Push(string text, string style, double x, double y, double w, double h, Action click)
        {
            var b = new Button { Content = new TextBlock { Text = text }, Style = (Style)Application.Current.Resources[style], Width = w * K, Height = h * K, Tag = new CornerRadius(7 * K), FontSize = 14.3 * K, FontWeight = FontWeights.SemiBold };
            if (style == "Ghost") { b.BorderBrush = B("#575B68"); b.Background = B("#1B1F2B"); }
            else b.BorderBrush = new LinearGradientBrush(C("#CD85F7"), C("#AE5FE8"), 90);
            b.Click += (_, __) => click();
            return Put(b, x, y);
        }

        CheckBox Check(string text, double x, double middle, bool on, Action<bool> changed)
        {
            const double scale = .9 * K;
            var box = new CheckBox { BorderBrush = B("#DCDFEA"), IsChecked = on, Content = new TextBlock { Text = text, FontSize = 14.8 * K / scale, FontWeight = FontWeights.Medium }, LayoutTransform = new ScaleTransform(scale, scale) };
            box.Click += (_, __) => changed(box.IsChecked == true);
            return Put(box, x, middle - 12 * scale / K);
        }

        /// <summary>Dolny pasek z przyciskami, oddzielony cienką linią.</summary>
        void Footer(double left = 0)
        {
            Put(new Rectangle { Width = (W - left) * K, Height = (H - Foot) * K, Fill = B("#0F131D") }, left, Foot);
            Put(new Rectangle { Width = (W - left) * K, Height = 1, Fill = B("#191D28") }, left, Foot);
        }

        Button CancelButton(Action click) => Push(Texts.Cancel, "Ghost", W - Edge - 97, Foot + 12.5, 97, 35, click);

        UIElement TitleBar()
        {
            var bar = new Canvas { Height = Bar * K, VerticalAlignment = VerticalAlignment.Top, Background = B("#1A1E2A") };
            void Add(UIElement e, double x, double y) { Canvas.SetLeft(e, x * K); Canvas.SetTop(e, y * K); bar.Children.Add(e); }
            Add(new LogoMark { Height = 15.5 * K }, 15, 10.5);
            Add(new TextBlock { Text = Title, FontSize = 13.6 * K, FontWeight = FontWeights.Medium, Foreground = Brushes.White }, 44, 9.6);
            Button Small(string data, string name, Action click)
            {
                var b = new Button { Style = (Style)Application.Current.Resources["Button"], Width = 30 * K, Height = 27 * K, Tag = new CornerRadius(6 * K), Content = new Path { Data = Geometry.Parse(data), Stroke = B("#E4E5EC"), StrokeThickness = 1.35, LayoutTransform = new ScaleTransform(K, K), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round } };
                AutomationProperties.SetName(b, name);
                b.Click += (_, __) => click();
                return b;
            }
            Add(Small("M0,6 H14", Texts.Minimize, () => WindowState = WindowState.Minimized), 447, 4);
            Add(Small("M0,0 L11,11 M11,0 L0,11", Texts.Close, TryClose), 496, 4);
            bar.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            return bar;
        }

        void TryClose() { if (work != null) work.Cancel(); else Close(); }

        /// <summary>Lewa strona z górami: pierwszy i ostatni krok.</summary>
        void Picture(double width, double height, bool dusk, double logoAt, double logo)
        {
            var night = new Night { Width = width * K, Height = height * K, Dusk = dusk, Horizon = dusk ? .72 : .61 };
            if (!dusk) night.Peaks = new[] { new[] { .36, 3.3, 7.5 }, new[] { .02, 2.2, 8.0 }, new[] { .72, 2.5, 8.5 }, new[] { 1.0, 2.6, 8.0 }, new[] { .55, 1.7, 5.8 } };
            Put(night, 0, Bar);
            double middle = width / 2 + 3, name = logo * 2.66, small = logo * 2.1;
            Put(new LogoMark { Height = logo * K }, middle - logo * LogoMark.Ratio / 2, logoAt);
            Put(Letters("KINORA", logo * .51, name, FontWeights.Bold, Title2, "#FFFFFF"), middle - name / 2, logoAt + logo * 1.18);
            Put(Letters("Premium Cinema", logo * .2, small, FontWeights.Medium, Body, "#B9BDD6"), middle - small / 2, logoAt + logo * 1.83);
        }

        /// <summary>Napis z literami rozsuniętymi na podaną szerokość.</summary>
        static UIElement Letters(string text, double size, double width, FontWeight weight, FontFamily font, string color)
        {
            var grid = new Grid();
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var c in text) row.Children.Add(new TextBlock { Text = c.ToString(), FontSize = size * K, FontWeight = weight, FontFamily = font, Foreground = B(color) });
            row.Measure(new Size(1000, 1000));
            var gap = (width * K - row.DesiredSize.Width) / (text.Length - 1);
            foreach (TextBlock t in row.Children.OfType<TextBlock>().Take(text.Length - 1).ToList()) t.Margin = new Thickness(0, 0, gap, 0);
            grid.Children.Add(row);
            return grid;
        }

        void Buttons(Action? back, Action next, out Button nextButton, double left = 0)
        {
            Footer(left);
            if (back != null) Push(Texts.Back, "Ghost", 202, Foot + 12.5, 98, 35, back);
            nextButton = back == null ? Push(Texts.Next, "Solid", 295, Foot + 12.5, 115, 35, next) : Push(Texts.Next, "Solid", 310, Foot + 12.5, 101, 35, next);
            CancelButton(Close);
            nextButton.IsDefault = true;
            var focus = nextButton;
            Dispatcher.BeginInvoke(new Action(() => focus.Focus()));
        }

        // ───── Kroki

        void Welcome()
        {
            Clear();
            Picture(237, Foot - Bar, true, 79, 53);
            Text(Texts.Welcome, 258.5, 78.5, 22.3, true, double.NaN, 28.6);
            Text(Texts.Welcome1, 258.5, 149, 12.7);
            Text(Texts.Welcome2, 258.5, 200, 12.7);
            Buttons(null, License, out _);
        }

        void License()
        {
            Clear();
            Head(Doc, 38, 59, 41, Texts.License, Texts.LicenseHint, 98, 63, 88.5);
            string full;
            using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("license.txt")!)) full = reader.ReadToEnd();
            TextBlock Part(string text, double size, bool bold, double top) => new TextBlock { Text = text, FontSize = size * K, FontWeight = bold ? FontWeights.Bold : FontWeights.Medium, Foreground = B(bold ? "#FFFFFF" : "#ECEDF3"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, top * K, 0, 0), LineHeight = size * K * 1.24 };
            var text = new StackPanel { Margin = new Thickness(12.5 * K, 0, 10 * K, 6 * K) };
            text.Children.Add(Part(Texts.LicenseName, 14.6, true, 0));
            text.Children.Add(Part(Texts.LicenseGeneral, 14.3, true, 12.5));
            text.Children.Add(Part(Texts.LicenseBody, 14, false, 0));
            text.Children.Add(Part(Texts.LicenseFull, 14.3, true, 12.5));
            var gpl = Part(full, 11, false, 6);
            gpl.FontFamily = new FontFamily("Consolas");
            gpl.TextWrapping = TextWrapping.Wrap;
            text.Children.Add(gpl);
            var scroll = new ScrollViewer { Content = text, VerticalScrollBarVisibility = ScrollBarVisibility.Visible, Margin = new Thickness(0, 7.5 * K, 4 * K, 6 * K), Focusable = true, FocusVisualStyle = null };
            // Miejsce na strzałki nad i pod suwakiem.
            scroll.Loaded += (_, __) => { if (scroll.Template.FindName("PART_VerticalScrollBar", scroll) is FrameworkElement bar) bar.Margin = new Thickness(0, 7 * K, 0, 9 * K); };
            var box = new Grid { Width = 480 * K, Height = 116 * K };
            box.Children.Add(new Border { CornerRadius = new CornerRadius(7 * K), Background = B("#141923"), BorderBrush = B("#444957"), BorderThickness = new Thickness(1.2) });
            box.Children.Add(scroll);
            foreach (var up in new[] { true, false })
            {
                var arrow = new Button { Style = (Style)Application.Current.Resources["Button"], Width = 16 * K, Height = 14 * K, Tag = new CornerRadius(3 * K), Focusable = false, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = up ? VerticalAlignment.Top : VerticalAlignment.Bottom, Margin = new Thickness(0, 2 * K, 1.5 * K, 2 * K), Content = new Path { Data = Geometry.Parse(up ? "M0,4 L3.5,0 L7,4" : "M0,0 L3.5,4 L7,0"), Stroke = B("#9A9DAE"), StrokeThickness = 1.35, LayoutTransform = new ScaleTransform(K, K), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round } };
                arrow.Click += (_, __) => { if (up) scroll.LineUp(); else scroll.LineDown(); };
                box.Children.Add(arrow);
            }
            Put(box, 28, 129);
            Button? next = null;
            Check(Texts.Accept, 28.5, 268.5, accepted, on => { accepted = on; next!.IsEnabled = on; });
            Buttons(Welcome, Folder, out next);
            next.IsEnabled = accepted;
        }

        static string Size(long bytes)
        {
            var culture = System.Globalization.CultureInfo.CurrentUICulture;
            return bytes >= 1L << 30 ? (bytes / (double)(1L << 30)).ToString(bytes >= 10L << 30 ? "0" : "0.0", culture) + " GB" : Math.Max(1, bytes >> 20) + " MB";
        }

        void Folder()
        {
            Clear();
            Head(FolderShape, 35, 64, 45, Texts.Folder, Texts.FolderHint, 106, 73, 103);
            var field = Put(new TextBox { Text = folder, Width = 361 * K, Height = 36 * K, FontSize = 14.2 * K, Tag = new CornerRadius(7 * K), Padding = new Thickness(10 * K, 0, 9 * K, 0), Background = B("#121621"), BorderBrush = B("#535764") }, 32, 150);
            AutomationProperties.SetName(field, Texts.Folder);
            Put(Glyph(Drive, 34), 37, 219);
            Text(Texts.Needed(Size(size)), 89, 226, 14.2, false, double.NaN, 19);
            var free = Text("", 89, 245, 14.2, false, double.NaN, 19);
            var note = Text("", 32, 270, 11.8, false, 485, 15, "#FFC98A");
            Button? next = null;
            void Validate()
            {
                folder = field.Text;
                var result = InstallPath.Resolve(folder);
                target = result.Path ?? "";
                string problem = "";
                free.Text = "";
                if (result.Path == null) problem = Texts.PathError(result.Error);
                else
                    try
                    {
                        var available = system.FreeSpace(target);
                        free.Text = Texts.Free(Size(available));
                        if (available < size + 20_000_000) problem = Texts.NoSpace;
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { problem = Texts.PathError(PathError.Invalid); }
                var typed = folder.Trim().Trim('"').TrimEnd('\\');
                note.Text = problem != "" ? problem : !string.Equals(target, typed, StringComparison.OrdinalIgnoreCase) ? Texts.Subfolder(target) : "";
                // Dwa wiersze uwagi mieszczą się tylko bliżej tekstu powyżej.
                Canvas.SetTop(note, (note.Text.Contains("\n") ? 255 : 262) * K);
                next!.IsEnabled = problem == "";
            }
            Push(Texts.Browse, "Ghost", W - Edge - 109, 150.5, 109, 35, () =>
            {
                using (var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = Texts.FolderHint, SelectedPath = Directory.Exists(folder) ? folder : Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) })
                    if (dialog.ShowDialog(new DialogOwner(this)) == System.Windows.Forms.DialogResult.OK) field.Text = dialog.SelectedPath;
            });
            Buttons(License, Tasks, out next);
            field.TextChanged += (_, __) => Validate();
            Validate();
        }

        class DialogOwner : System.Windows.Forms.IWin32Window
        {
            public DialogOwner(Window w) => Handle = new System.Windows.Interop.WindowInteropHelper(w).Handle;
            public IntPtr Handle { get; }
        }

        void Tasks()
        {
            Clear();
            Head(Gear, 43, 55, 49, Texts.Tasks, Texts.TasksHint, 120, 62, 90);
            Check(Texts.Desktop, 65.5, 145, desktop, on => desktop = on);
            Check(Texts.StartMenu, 65.5, 180, startMenu, on => startMenu = on);
            Check(Texts.RunAfter, 65.5, 215.5, runAfter, on => runAfter = on);
            Buttons(Folder, Install, out _);
        }

        // ───── Praca

        FrameworkElement ProgressBar(out Action<double> set)
        {
            var width = 402 * K;
            var bar = new Grid { Width = width, Height = 16 * K };
            bar.Children.Add(new Border { CornerRadius = new CornerRadius(8 * K), Background = B("#3F4454") });
            var fill = new Border { CornerRadius = new CornerRadius(8 * K), Background = new LinearGradientBrush(C("#CB74F6"), C("#8F3CEB"), 0), HorizontalAlignment = HorizontalAlignment.Left, Width = 16 * K };
            bar.Children.Add(fill);
            set = v => fill.Width = Math.Max(16 * K, width * v);
            return bar;
        }

        (TextBlock Hint, Action<double> Set, TextBlock Percent, TextBlock File) Working(string title, string text)
        {
            var hint = Head(Tray, 37, 61, 43, title, text, 107, 71, 98);
            Put(ProgressBar(out var set), 34, 149.5);
            var percent = Text("0%", 453, 157.5, 16.5);
            Text(Texts.Copying, 34, 191, 14.2);
            var file = Text("", 34, 211, 14.2);
            Footer();
            return (hint, set, percent, file);
        }

        async void Install()
        {
            if (WindowsSystem.AppRunning && !await AppClosed(Install)) return;
            Clear();
            var (hint, set, percent, file) = Working(update ? Texts.Updating : Texts.Installing, update ? Texts.UpdatingHint : Texts.InstallingHint);
            Button? cancel = null;
            cancel = CancelButton(() => work?.Cancel());

            var mine = work = new CancellationTokenSource();
            mine.Token.Register(() => Dispatcher.BeginInvoke(new Action(() => { cancel.IsEnabled = false; hint.Text = Texts.Undoing; file.Text = ""; })));
            var progress = new Progress<double>(v => { set(v); percent.Text = (int)(v * 100) + "%"; });
            var copying = new Progress<string>(name => { if (!mine.IsCancellationRequested) file.Text = System.IO.Path.GetFileName(name); }) as IProgress<string>;
            var options = new InstallOptions { Dir = target, Version = App.Version, DesktopShortcut = update ? (bool?)null : desktop, StartShortcut = update ? (bool?)null : startMenu };
            Exception? error = null;
            try { await Task.Run(() => { using (var payload = new Payload(App.PayloadStream!)) Installer.Run(options, payload, system, progress, mine.Token, copying.Report); }); }
            catch (Exception e) { error = e; }
            work = null;
            if (error is OperationCanceledException) { Close(); return; }
            if (error != null) { Problem(Texts.Failed, error is NoSpaceException ? Texts.NoSpace : error is InvalidDataException ? Texts.Broken : Texts.FailedHint, Install); return; }
            ExitCode = 0;
            if (update || runAfter) { App.Launch(target); if (update) { Close(); return; } }
            Finished();
        }

        /// <summary>Kinora zamyka się sama tylko przy aktualizacji; poza tym prosimy o zamknięcie, nigdy nie wymuszamy.</summary>
        async Task<bool> AppClosed(Action again)
        {
            Clear();
            Put(Glyph(Info, 43), 37, 61);
            Text(Texts.Running, 107, 72, 19.5, true, double.NaN, 25);
            Footer();
            var cancelled = false;
            CancelButton(() => { cancelled = true; Close(); });
            while (WindowsSystem.AppRunning && !cancelled && IsLoaded) await Task.Delay(300);
            return !cancelled && IsLoaded;
        }

        void Problem(string title, string text, Action? retry)
        {
            Clear();
            Put(Glyph(Info, 43), 37, 61);
            Text(title, 107, 71, 19.5, true);
            Text(text, 107, 98, 14, false, 400);
            Footer();
            if (retry != null) Push(Texts.Retry, "Solid", 244, Foot + 12.5, 165, 35, retry);
            Push(Texts.Close, "Ghost", W - Edge - 97, Foot + 12.5, 97, 35, Close);
        }

        void Finished()
        {
            Clear();
            const double left = 195;
            Picture(left, H - Bar, false, 68, 48);
            Put(Glyph(Tick, 48, new LinearGradientBrush(C("#C868F4"), C("#A04CF0"), 90), 1.45), 215.5, 64);
            Text(removeDir != null ? Texts.Removed : Texts.Done, 286, 76, 20.5, true, double.NaN, 25.6);
            Text(removeDir != null ? Texts.RemovedHint : Texts.DoneHint, 217, 135.5, 14.3, false, double.NaN, 20.4);
            var launch = removeDir == null && !runAfter;
            if (launch) Check(Texts.Launch, 221.5, 202, true, on => launch = on);
            Footer(left);
            var finish = Push(removeDir != null ? Texts.Close : Texts.Finish, "Solid", W - Edge - 142, Foot + 12.5, 142, 35, () => { if (launch) App.Launch(target); Close(); });
            finish.IsDefault = true;
            Dispatcher.BeginInvoke(new Action(() => finish.Focus()));
        }

        void Remove()
        {
            var settings = false;
            Clear();
            Head(Bin, 37, 60, 43, Texts.RemoveTitle, Texts.RemoveHint, 107, 65, 91);
            Check(Texts.RemoveSettings, 34, 172, false, on => settings = on);
            Footer();
            Push(Texts.Remove, "Solid", 290, Foot + 12.5, 120, 35, Work);
            CancelButton(Close);
            Closed += (_, __) => App.RemoveTempCopy();

            async void Work()
            {
                if (WindowsSystem.AppRunning && !await AppClosed(Work)) return;
                Clear();
                Put(Glyph(Bin, 43), 37, 60);
                Text(Texts.RemoveTitle, 107, 65, 19.5, true);
                Footer();
                bool clean;
                try { clean = await Task.Run(() => Uninstaller.Run(removeDir!, settings, system)); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException) { clean = false; }
                if (!clean) { Problem(Texts.RemoveFailed, Texts.RemoveFailedHint, Work); return; }
                ExitCode = 0;
                Finished();
            }
        }

#if DEBUG
        /// <summary>Zrzuty wszystkich kroków do porównania z makietą.</summary>
        public static void Shots(string dir)
        {
            Directory.CreateDirectory(dir);
            var w = new SetupWindow(false, false, @"C:\Program Files\KINORA") { ShowActivated = false, accepted = true, Left = 0, Top = 0, WindowStartupLocation = WindowStartupLocation.Manual };
            w.Show();
            void Shot(string name, Action step)
            {
                step();
                w.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                var root = (FrameworkElement)w.Content;
                var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)w.Width, (int)w.Height, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(root);
                var png = new System.Windows.Media.Imaging.PngBitmapEncoder { Frames = { System.Windows.Media.Imaging.BitmapFrame.Create(bitmap) } };
                using (var file = File.Create(System.IO.Path.Combine(dir, name + ".png"))) png.Save(file);
            }
            Shot("1", w.Welcome);
            Shot("2", w.License);
            Shot("3", w.Folder);
            Shot("4", w.Tasks);
            Shot("5", w.Finished);
            Shot("6", () =>
            {
                w.Clear();
                var (_, set, percent, file) = w.Working(Texts.Installing, Texts.InstallingHint);
                set(.72);
                (percent.Text, file.Text) = ("72%", "KINORA.exe");
                w.CancelButton(w.Close);
            });
            Shot("7", () => w.Problem(Texts.Failed, Texts.FailedHint, w.Install));
            Shot("8", w.Remove);
        }
#endif
    }
}
