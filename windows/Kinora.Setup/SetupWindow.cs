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
    /// <summary>Okno instalatora. Wymiary przeliczone z makiety na 700×530.</summary>
    class SetupWindow : Window
    {
        const double W = 700, H = 530, Bar = 56, Foot = 446, Side = 246;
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
            (Width, Height, WindowStyle, AllowsTransparency, ResizeMode) = (W + 24, H + 24, WindowStyle.None, true, ResizeMode.CanMinimize);
            (Background, FontFamily, WindowStartupLocation, UseLayoutRounding) = (Brushes.Transparent, Body, WindowStartupLocation.CenterScreen, true);
            Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/kinora.ico"));
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            var installed = remove ? null : WindowsSystem.InstalledDir;
            folder = dir ?? installed ?? App.DefaultDir;
            if (installed != null) (desktop, startMenu) = (system.HasShortcut(Shortcut.Desktop), system.HasShortcut(Shortcut.StartMenu));
            if (!remove)
                try { using (var stream = App.PayloadStream) if (stream != null) using (var payload = new Payload(stream)) size = payload.Size; }
                catch (InvalidDataException) { size = -1; }

            var frame = new Grid { Width = W, Height = H, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            frame.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = new LinearGradientBrush(C("#14122C"), C("#0E0D24"), 90), Effect = new DropShadowEffect { Color = C("#7A2BFF"), BlurRadius = 22, ShadowDepth = 0, Opacity = .55 } });
            var clip = new Grid { Clip = new RectangleGeometry(new Rect(0, 0, W, H), 14, 14) };
            clip.Children.Add(host);
            clip.Children.Add(TitleBar());
            frame.Children.Add(clip);
            frame.Children.Add(new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1.6), IsHitTestVisible = false, BorderBrush = new LinearGradientBrush(C("#7D4FC9"), C("#A968E8"), 90) });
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

        void Clear() { page = new Canvas(); host.Children.Clear(); host.Children.Add(page); }

        T Put<T>(T e, double x, double y) where T : UIElement { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); page.Children.Add(e); return e; }

        /// <summary>Tekst z podanym środkiem pierwszego wiersza.</summary>
        TextBlock Text(string text, double x, double middle, double size, bool bold = false, double width = double.NaN, string color = "#EDEBFA")
        {
            var line = size * 1.4;
            return Put(new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeights.Bold : FontWeights.Medium, Foreground = B(bold ? "#FFFFFF" : color), LineHeight = line, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, Width = width, TextWrapping = double.IsNaN(width) ? TextWrapping.NoWrap : TextWrapping.Wrap }, x, middle - line * .52);
        }

        Button Push(string text, string style, double x, double y, double w, double h, Action click)
        {
            var b = new Button { Content = new TextBlock { Text = text }, Style = (Style)Application.Current.Resources[style], Width = w, Height = h, Tag = new CornerRadius(12), FontSize = 17.5, FontWeight = style == "Primary" ? FontWeights.Bold : FontWeights.SemiBold };
            if (style == "Ghost") { b.BorderBrush = B("#6B5C9E"); b.Background = B("#801A1738"); }
            b.Click += (_, __) => click();
            return Put(b, x, y);
        }

        CheckBox Check(string text, double x, double middle, bool on, Action<bool> changed, double size = 17.5)
        {
            var box = new CheckBox { IsChecked = on, Content = new TextBlock { Text = text, FontSize = size / 1.22, FontWeight = FontWeights.Medium }, LayoutTransform = new ScaleTransform(1.22, 1.22) };
            box.Click += (_, __) => changed(box.IsChecked == true);
            return Put(box, x, middle - 14.6);
        }

        void Line(double y) => Put(new Rectangle { Width = W, Height = 1.2, Fill = B("#3A3166") }, 0, y);

        UIElement TitleBar()
        {
            var bar = new Canvas { Height = Bar, VerticalAlignment = VerticalAlignment.Top, Background = new LinearGradientBrush(C("#1C1A3A"), C("#17152F"), 90) };
            void Add(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); bar.Children.Add(e); }
            Add(new LogoMark { Height = 27 }, 14, 14.5);
            Add(new TextBlock { Text = Title, FontSize = 17.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White }, 63, 17);
            Add(new Rectangle { Width = W, Height = 1.2, Fill = B("#4A3F7A") }, 0, Bar - 1);
            Button Small(string data, string name, Action click)
            {
                var b = new Button { Style = (Style)Application.Current.Resources["Button"], Width = 42, Height = 38, Tag = new CornerRadius(8), Content = new Path { Data = Geometry.Parse(data), Stroke = B("#D9D6EC"), StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round } };
                AutomationProperties.SetName(b, name);
                b.Click += (_, __) => click();
                return b;
            }
            Add(Small("M0,8 H16", Texts.Minimize, () => WindowState = WindowState.Minimized), 595, 9);
            Add(Small("M0,0 L15,15 M15,0 L0,15", Texts.Close, TryClose), 649, 9);
            bar.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            return bar;
        }

        void TryClose() { if (work != null) work.Cancel(); else Close(); }

        /// <summary>Lewa strona z zorzą: pierwszy i ostatni krok.</summary>
        void Picture()
        {
            Put(new Aurora { Width = Side, Height = H - Bar, ShowPlay = true, Horizon = .68 }, 0, Bar);
            Put(new LogoMark { Height = 76 }, 59, 124);
            Put(Letters("KINORA", 36, 168, FontWeights.Bold, Title2, "#FFFFFF"), 39, 215);
            Put(Letters("Premium Cinema", 17, 168, FontWeights.Medium, Body, "#C9C6E8"), 39, 260);
            Put(new Rectangle { Width = 1.2, Height = H - Bar, Fill = B("#4A3F7A") }, Side, Bar);
        }

        /// <summary>Napis z literami rozsuniętymi na podaną szerokość.</summary>
        static UIElement Letters(string text, double size, double width, FontWeight weight, FontFamily font, string color)
        {
            var grid = new Grid();
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var c in text) row.Children.Add(new TextBlock { Text = c.ToString(), FontSize = size, FontWeight = weight, FontFamily = font, Foreground = B(color) });
            row.Measure(new Size(1000, 1000));
            var gap = (width - row.DesiredSize.Width) / (text.Length - 1);
            foreach (TextBlock t in row.Children.OfType<TextBlock>().Take(text.Length - 1).ToList()) t.Margin = new Thickness(0, 0, gap, 0);
            grid.Children.Add(row);
            return grid;
        }

        void Buttons(Action? back, Action next, out Button nextButton, bool line = true)
        {
            if (line) Line(Foot);
            if (back != null) Push(Texts.Back, "Ghost", 250, Foot + 19, 125, 47, back);
            nextButton = Push(Texts.Next, "Primary", back == null ? 378 : 393, Foot + 18, back == null ? 158 : 143, 49, next);
            Push(Texts.Cancel, "Ghost", 554, Foot + 19, 122, 47, Close);
            nextButton.IsDefault = true;
            var focus = nextButton;
            Dispatcher.BeginInvoke(new Action(() => focus.Focus()));
        }

        // ───── Kroki

        void Welcome()
        {
            Clear();
            Picture();
            Text(Texts.Welcome, 279, 124, Texts.Polish ? 24.5 : 25, true);
            Text(Texts.Welcome1, 279, 198, 18.5).LineHeight = 27;
            Text(Texts.Welcome2, 279, 276, 18.5).LineHeight = 27;
            Buttons(null, License, out _, false);
            Put(new Rectangle { Width = W - Side, Height = 1.2, Fill = B("#3A3166") }, Side, Foot);
        }

        void License()
        {
            Clear();
            Text(Texts.License, 48, 98, 24.5, true);
            Text(Texts.LicenseHint, 48, 138, 18).LineHeight = 27;
            string full;
            using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("license.txt")!)) full = reader.ReadToEnd();
            TextBlock Part(string text, double size, bool bold, double top) => new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeights.Bold : FontWeights.Medium, Foreground = B(bold ? "#FFFFFF" : "#EDEBFA"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, top, 0, 0), LineHeight = size * 1.45 };
            var text = new StackPanel { Margin = new Thickness(22, 20, 16, 16) };
            text.Children.Add(Part(Texts.LicenseName, 19.5, true, 0));
            text.Children.Add(Part(Texts.LicenseGeneral, 18.5, true, 22));
            text.Children.Add(Part(Texts.LicenseBody, 18, false, 2));
            text.Children.Add(Part(Texts.LicenseFull, 18.5, true, 22));
            var gpl = Part(full, 12, false, 8);
            gpl.FontFamily = new FontFamily("Consolas");
            gpl.TextWrapping = TextWrapping.Wrap;
            text.Children.Add(gpl);
            var scroll = new ScrollViewer { Content = text, VerticalScrollBarVisibility = ScrollBarVisibility.Visible, Margin = new Thickness(0, 6, 5, 22), Focusable = true, FocusVisualStyle = null };
            var box = new Grid { Width = 577, Height = 183 };
            box.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = B("#100E26"), BorderBrush = B("#75659F"), BorderThickness = new Thickness(1.4) });
            box.Children.Add(scroll);
            var down = new System.Windows.Controls.Primitives.RepeatButton { Width = 16, Height = 14, Focusable = false, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 3, 6), Style = (Style)Application.Current.Resources["Hidden"] };
            box.Children.Add(new Path { Data = Geometry.Parse("M0,0 H11 L5.5,8 Z"), Fill = B("#A79CD0"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 5, 9) });
            down.Click += (_, __) => scroll.LineDown();
            box.Children.Add(down);
            Put(box, 48, 196);
            Button? next = null;
            Check(Texts.Accept, 48, 413, accepted, on => { accepted = on; next!.IsEnabled = on; });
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
            Text(Texts.Folder, 48, 98, 24.5, true);
            Text(Texts.FolderHint, 48, 140, 18);
            Put(FolderIcon(), 48, 178);
            var field = Put(new TextBox { Text = folder, Width = 442, Height = 54, FontSize = 18, Tag = new CornerRadius(10), Padding = new Thickness(16, 0, 12, 0), BorderBrush = B("#8B79C0") }, 48, 236);
            AutomationProperties.SetName(field, Texts.Folder);
            var needed = Text(Texts.Needed(Size(size)), 48, 324, 18.5);
            var free = Text("", 48, 356, 18.5);
            var note = Text("", 48, 396, 15.5, false, 604, "#FFC98A");
            note.LineHeight = 21;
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
                next!.IsEnabled = problem == "";
            }
            Push(Texts.Browse, "Ghost", 508, 236, 144, 54, () =>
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

        static UIElement FolderIcon()
        {
            var c = new Canvas { Width = 50, Height = 42 };
            c.Children.Add(new Path { Data = Geometry.Parse("M3,6 Q3,2 7,2 H18 L23,7 H43 Q47,7 47,11 V30 H3 Z"), Fill = new LinearGradientBrush(C("#F2A21E"), C("#E08A10"), 90) });
            c.Children.Add(new Path { Data = Geometry.Parse("M2,14 Q2,11 5,11 H45 Q48,11 48,14 V36 Q48,40 44,40 H6 Q2,40 2,36 Z"), Fill = new LinearGradientBrush(C("#FFD766"), C("#F9B52B"), 90) });
            return c;
        }

        void Tasks()
        {
            Clear();
            Text(Texts.Tasks, 48, 98, 24.5, true);
            Text(Texts.TasksHint, 48, 140, 18).LineHeight = 27;
            Check(Texts.Desktop, 48, 226, desktop, on => desktop = on);
            Check(Texts.StartMenu, 48, 277, startMenu, on => startMenu = on);
            Check(Texts.RunAfter, 48, 331, runAfter, on => runAfter = on);
            Buttons(Folder, Install, out _);
        }

        // ───── Praca

        FrameworkElement ProgressBar(out Action<double> set)
        {
            var bar = new Grid { Width = 604, Height = 14 };
            bar.Children.Add(new Border { CornerRadius = new CornerRadius(7), Background = B("#2A2550") });
            var fill = new Border { CornerRadius = new CornerRadius(7), Background = (Brush)Application.Current.Resources["Violet"], HorizontalAlignment = HorizontalAlignment.Left, Width = 14, Effect = new DropShadowEffect { Color = C("#9A2BFF"), BlurRadius = 16, ShadowDepth = 0, Opacity = .8 } };
            bar.Children.Add(fill);
            set = v => fill.Width = Math.Max(14, 604 * v);
            return bar;
        }

        async void Install()
        {
            if (WindowsSystem.AppRunning && !await AppClosed(Install)) return;
            Clear();
            Text(update ? Texts.Updating : Texts.Installing, 48, 98, 24.5, true);
            var hint = Text(Texts.InstallingHint, 48, 140, 18);
            Put(ProgressBar(out var set), 48, 236);
            var percent = Text("0%", 48, 280, 18.5);
            Line(Foot);
            Button? cancel = null;
            cancel = Push(Texts.Cancel, "Ghost", 554, Foot + 19, 122, 47, () => work?.Cancel());

            var mine = work = new CancellationTokenSource();
            mine.Token.Register(() => Dispatcher.BeginInvoke(new Action(() => { cancel.IsEnabled = false; hint.Text = Texts.Undoing; })));
            var progress = new Progress<double>(v => { set(v); percent.Text = (int)(v * 100) + "%"; });
            var options = new InstallOptions { Dir = target, Version = App.Version, DesktopShortcut = update ? (bool?)null : desktop, StartShortcut = update ? (bool?)null : startMenu };
            Exception? error = null;
            try { await Task.Run(() => { using (var payload = new Payload(App.PayloadStream!)) Installer.Run(options, payload, system, progress, mine.Token); }); }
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
            Text(Texts.Running, 48, 98, 24.5, true).LineHeight = 34;
            Line(Foot);
            var cancelled = false;
            Push(Texts.Cancel, "Ghost", 554, Foot + 19, 122, 47, () => { cancelled = true; Close(); });
            while (WindowsSystem.AppRunning && !cancelled && IsLoaded) await Task.Delay(300);
            return !cancelled && IsLoaded;
        }

        void Problem(string title, string text, Action? retry)
        {
            Clear();
            Text(title, 48, 98, 24.5, true);
            Text(text, 48, 140, 18, false, 604);
            Line(Foot);
            if (retry != null) Push(Texts.Retry, "Primary", 336, Foot + 18, 200, 49, retry);
            Push(Texts.Close, "Ghost", 554, Foot + 19, 122, 47, Close);
        }

        void Finished()
        {
            Clear();
            Picture();
            const double middle = Side + (W - Side) / 2;
            void Center(TextBlock t) { t.Width = W - Side; t.TextAlignment = TextAlignment.Center; Canvas.SetLeft(t, Side); }
            Center(Text(removeDir != null ? Texts.Removed : Texts.Done, 0, 122, 24, true));
            var tick = Put(new Path { Data = Geometry.Parse("M39,1.8 A37.2,37.2 0 1 1 38.9,1.8 Z M23,40 L34.5,51.5 L56,28.5"), Stroke = B("#12D63A"), StrokeThickness = 3.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round }, middle - 39, 162);
            AutomationProperties.SetName(tick, Title);
            var hint = Text(removeDir != null ? Texts.RemovedHint : Texts.DoneHint, 0, 280, 18);
            hint.LineHeight = 27;
            Center(hint);
            var launch = removeDir == null && !runAfter;
            if (launch)
            {
                var box = Check(Texts.Launch, 0, 372, true, on => launch = on);
                box.Measure(new Size(1000, 100));
                Canvas.SetLeft(box, middle - box.DesiredSize.Width / 2);
            }
            var finish = Push(removeDir != null ? Texts.Close : Texts.Finish, "Primary", 467, 452, 209, 54, () => { if (launch) App.Launch(target); Close(); });
            finish.IsDefault = true;
            Dispatcher.BeginInvoke(new Action(() => finish.Focus()));
        }

        void Remove()
        {
            var settings = false;
            Clear();
            Text(Texts.RemoveTitle, 48, 98, 24.5, true);
            Text(Texts.RemoveHint, 48, 140, 18).LineHeight = 27;
            Check(Texts.RemoveSettings, 48, 236, false, on => settings = on);
            Line(Foot);
            Push(Texts.Remove, "Primary", 380, Foot + 18, 156, 49, Work);
            Push(Texts.Cancel, "Ghost", 554, Foot + 19, 122, 47, Close);
            Closed += (_, __) => App.RemoveTempCopy();

            async void Work()
            {
                if (WindowsSystem.AppRunning && !await AppClosed(Work)) return;
                Clear();
                Text(Texts.RemoveTitle, 48, 98, 24.5, true);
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
                var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)W + 24, (int)H + 24, 96, 96, PixelFormats.Pbgra32);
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
                w.Text(Texts.Installing, 48, 98, 24.5, true);
                w.Text(Texts.InstallingHint, 48, 140, 18);
                w.Put(w.ProgressBar(out var set), 48, 236);
                set(.6);
                w.Text("60%", 48, 280, 18.5);
                w.Line(Foot);
                w.Push(Texts.Cancel, "Ghost", 554, Foot + 19, 122, 47, w.Close);
            });
            Shot("7", () => w.Problem(Texts.Failed, Texts.FailedHint, w.Install));
            Shot("8", w.Remove);
        }
#endif
    }
}
