using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Kinora.Shared;

namespace Kinora.App;

/// <summary>Krótkie funkcje do składania widoków w kodzie.</summary>
static class Ui
{
    public static readonly FontFamily Body = new(new Uri("pack://application:,,,/KINORA;component/"), "./Fonts/#Figtree");
    public static readonly FontFamily Title = new(new Uri("pack://application:,,,/KINORA;component/"), "./Fonts/#Montserrat");
    public static Brush Res(string key) => (Brush)Application.Current.Resources[key];
    /// <summary>Kolor z makiety, przeliczony na wybrany kolor aplikacji.</summary>
    public static Color Hex(string c) => Palette.Map((Color)ColorConverter.ConvertFromString(c));
    public static Brush Solid(string c) { var b = new SolidColorBrush(Hex(c)); b.Freeze(); return b; }

    public static TextBlock Text(string text, double size = 16, FontWeight? weight = null, Brush? brush = null) => new()
    {
        Text = text, FontSize = size, FontWeight = weight ?? FontWeights.Medium, Foreground = brush ?? Brushes.White,
        TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
    };

    public static TextBlock Wrap(string text, double size = 16, Brush? brush = null, int lines = 0)
    {
        var t = Text(text, size, null, brush);
        t.TextWrapping = TextWrapping.Wrap;
        t.LineHeight = size * 1.32;
        if (lines > 0) t.MaxHeight = t.LineHeight * lines + 1;
        return t;
    }

    /// <summary>WPF nie ma odstępów między literami, więc układamy je osobno.</summary>
    public static StackPanel Spaced(string text, double size, double gap, FontWeight weight, FontFamily? font = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        for (var i = 0; i < text.Length; i++)
            row.Children.Add(new TextBlock { Text = text[i].ToString(), FontSize = size, FontWeight = weight, FontFamily = font ?? Title, Foreground = Brushes.White, Margin = new(0, 0, i < text.Length - 1 ? gap : 0, 0) });
        return row;
    }

    static StackPanel Stack(Orientation o, double gap, IEnumerable<UIElement?> children)
    {
        var p = new StackPanel { Orientation = o };
        foreach (var c in children.OfType<UIElement>())
        {
            if (p.Children.Count > 0 && c is FrameworkElement f)
                f.Margin = o == Orientation.Horizontal ? new(f.Margin.Left + gap, f.Margin.Top, f.Margin.Right, f.Margin.Bottom) : new(f.Margin.Left, f.Margin.Top + gap, f.Margin.Right, f.Margin.Bottom);
            p.Children.Add(c);
        }
        return p;
    }
    public static StackPanel Row(double gap, params UIElement?[] c) => Stack(Orientation.Horizontal, gap, c);
    public static StackPanel Column(double gap, params UIElement?[] c) => Stack(Orientation.Vertical, gap, c);
    public static Grid Layers(params UIElement?[] c) { var g = new Grid(); foreach (var e in c.OfType<UIElement>()) g.Children.Add(e); return g; }

    /// <summary>Wiersz: pierwszy element bierze całe wolne miejsce.</summary>
    public static DockPanel Between(UIElement main, params UIElement?[] right)
    {
        var d = new DockPanel();
        foreach (var e in right.Reverse().OfType<UIElement>()) { DockPanel.SetDock(e, Dock.Right); d.Children.Add(e); }
        d.Children.Add(main);
        return d;
    }

    public static T Set<T>(this T e, Action<T> change) { change(e); return e; }
    public static T Margin<T>(this T e, double l, double t = 0, double r = 0, double b = 0) where T : FrameworkElement { e.Margin = new(l, t, r, b); return e; }
    public static T Align<T>(this T e, HorizontalAlignment h, VerticalAlignment v = VerticalAlignment.Center) where T : FrameworkElement { (e.HorizontalAlignment, e.VerticalAlignment) = (h, v); return e; }
    public static T Size<T>(this T e, double w, double h) where T : FrameworkElement { (e.Width, e.Height) = (w, h); return e; }

    public static Button Button(string style, object content, Action click, double height = 50, double radius = 25, string? name = null)
    {
        var b = new Button { Style = (Style)Application.Current.Resources[style], Content = content, Height = height, Tag = new CornerRadius(radius), FontFamily = Body, FontSize = 18, FontWeight = FontWeights.SemiBold };
        b.Click += (_, _) => click();
        name ??= content as string;
        if (name != null) System.Windows.Automation.AutomationProperties.SetName(b, name);
        return b;
    }

    public static Button Pill(string style, string? icon, string text, Action click, double height = 50)
    {
        var b = Button(style, Row(height * .3, icon == null ? null : Icons.Make(icon, height * .46), Text(text, height * .36, FontWeights.SemiBold)), click, height, height / 2, text);
        b.Padding = new(height * .7, 0, height * .7, 0);
        return b;
    }

    public static Button Round(string icon, string name, Action click, double size = 50, string style = "Ghost") =>
        Button(style, Icons.Make(icon, size * .46), click, size, size / 2, name).Set(b => { b.Width = size; b.ToolTip = name; });

    public static Border Badge(string text, double size = 13.5) => new()
    {
        Background = Solid("#8A36DD"), BorderBrush = Solid("#B468F2"), BorderThickness = new(1), CornerRadius = new(size), Padding = new(size * .8, size * .22, size * .8, size * .28),
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        Child = new TextBlock { Text = text, FontSize = size, FontWeight = FontWeights.Bold, Foreground = Brushes.White, FontFamily = Body },
    };

    public static Border Quality(string text)
    {
        var color = text switch { "4K UHD" or "Full HD" or "HD" => "#F5D90A", "Dolby Atmos" or "Dolby Vision" => "#A9A6C8", _ => "#B45CFF" };
        return new Border
        {
            BorderBrush = Solid(color), BorderThickness = new(1.4), CornerRadius = new(8), Padding = new(8, 2, 8, 3), Background = Solid("#60080820"), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = text, FontSize = 14.5, FontWeight = FontWeights.SemiBold, FontFamily = Body, Foreground = text.StartsWith("Dolby") ? Brushes.White : Solid(color) },
        };
    }

    public static UIElement Header(string text, string? more = null, Action? click = null)
    {
        var bar = new Border { Width = 5, Height = 21, CornerRadius = new(2.5), Background = Solid("#DD6DFA"), Effect = new DropShadowEffect { Color = Hex("#B02FFA"), BlurRadius = 10, ShadowDepth = 0 } };
        var title = Row(13.5, bar, Text(text, 22, FontWeights.Bold));
        if (click == null) return title.Set(t => t.Height = 32);
        var link = Button("Button", Row(12, Text(more!, 14.3), Icons.Make("right", 12, null, 2.8)), click, 32, 8, more);
        link.Padding = new(8, 0, 4, 0);
        return Between(title, link);
    }

    /// <summary>Obraz, który gaśnie w bok i w dół zamiast kończyć się krawędzią. Pary: miejsce i widoczność (0–1).</summary>
    public static UIElement Fade(UIElement picture, (double At, double Alpha)[] across, (double At, double Alpha)[] down)
    {
        static Brush Mask((double At, double Alpha)[] stops, double angle) => new LinearGradientBrush(new GradientStopCollection(stops.Select(s => new GradientStop(Color.FromArgb((byte)(s.Alpha * 255), 0, 0, 0), s.At))), angle);
        return Layers(Layers(picture).Set(g => g.OpacityMask = Mask(down, 90))).Set(g => g.OpacityMask = Mask(across, 0));
    }

    public static ScrollViewer Scroll(UIElement content) => new()
    {
        Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, PanningMode = PanningMode.VerticalOnly,
    };

    public static UIElement Spinner(double size = 44)
    {
        var arc = new Path { Data = Geometry.Parse("M12,2 A10,10 0 0 1 22,12"), Stroke = Solid("#C65BFF"), StrokeThickness = 2.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 24, Height = 24 };
        var turn = new RotateTransform(0, 12, 12);
        arc.RenderTransform = turn;
        arc.Loaded += (_, _) => turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(.9)) { RepeatBehavior = RepeatBehavior.Forever });
        arc.Unloaded += (_, _) => turn.BeginAnimation(RotateTransform.AngleProperty, null);
        return new Viewbox { Width = size, Height = size, Child = arc, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    }

    public static UIElement Message(string icon, string text, params UIElement?[] actions) => Column(18,
        [((FrameworkElement)Icons.Make(icon, 54, Solid("#A78BE8"), 1.4)).Align(HorizontalAlignment.Center), Wrap(text, 18, Res("Muted")).Set(t => { t.TextAlignment = TextAlignment.Center; t.MaxWidth = 520; }),
            Row(12, actions).Align(HorizontalAlignment.Center)]).Align(HorizontalAlignment.Center).Margin(30, 60, 30, 60);

    /// <summary>Pole tekstowe z podpowiedzią i ikoną.</summary>
    public static Grid Field(Control box, string hint, string icon, double height = 50, double radius = 12)
    {
        (box.Height, box.Padding, box.FontSize, box.FontFamily, box.Tag) = (height, new(height * 1.08, 0, 16, 0), height * .35, Body, new CornerRadius(radius));
        System.Windows.Automation.AutomationProperties.SetName(box, hint);
        var label = Text(hint, height * .35, FontWeights.Medium, Solid("#D0CCE6")).Margin(height * 1.08 + 3, 0, 14);
        label.IsHitTestVisible = false;
        void Sync() => label.Visibility = (box is TextBox t ? t.Text : ((PasswordBox)box).Password) == "" ? Visibility.Visible : Visibility.Collapsed;
        if (box is TextBox text) text.TextChanged += (_, _) => Sync(); else ((PasswordBox)box).PasswordChanged += (_, _) => Sync();
        Sync();
        return Layers(box, label, ((FrameworkElement)Icons.Make(icon, height * .5)).Align(HorizontalAlignment.Left).Margin(height * .42));
    }

    /// <summary>Lista wyboru w stylu aplikacji.</summary>
    public static Button Choice(IReadOnlyList<(string Value, string Label)> options, string value, Action<string> changed, Func<string, string>? show = null)
    {
        var label = Text("", 15.5, FontWeights.SemiBold);
        string Shown(string v) { var l = options.FirstOrDefault(o => o.Value == v).Label ?? options[0].Label; return show?.Invoke(l) ?? l; }
        label.Text = Shown(value);
        Button button = null!;
        button = Button("Ghost", Row(12, label, Icons.Make("down", 12, null, 3)), () =>
        {
            var menu = new System.Windows.Controls.Primitives.Popup { PlacementTarget = button, StaysOpen = false, AllowsTransparency = true, VerticalOffset = 6, MinWidth = button.ActualWidth };
            var list = new StackPanel { Margin = new(6) };
            foreach (var o in options)
            {
                var item = Button("Button", Between(Text(o.Label, 15.5), o.Value == value ? Icons.Make("check", 16, Solid("#D77BFF"), 2.6) : null), () => { menu.IsOpen = false; value = o.Value; label.Text = Shown(value); changed(value); }, 40, 8, o.Label);
                (item.HorizontalContentAlignment, item.Padding) = (HorizontalAlignment.Stretch, new(14, 0, 12, 0));
                list.Children.Add(item);
            }
            menu.Child = Popover(list);
            menu.IsOpen = true;
            ((UIElement)list.Children[0]).Focus();
        }, 42, 12);
        button.Padding = new(18, 0, 16, 0);
        return button;
    }

    public static Border Popover(UIElement content) => new() { Background = Solid("#F2110F2B"), BorderBrush = Solid("#6A4AA8"), BorderThickness = new(1.2), CornerRadius = new(14), Child = content };

    public static Border Tile(UIElement content, double radius = 16) => new() { Background = Solid("#B0100E2A"), BorderBrush = Res("Line"), BorderThickness = new(1.2), CornerRadius = new(radius), Child = content };

    public static UIElement Progress(double percent, double height = 11) => Layers(
        new Border { CornerRadius = new(height / 2), Background = Solid("#5CB9A8D8") },
        new Grid { ColumnDefinitions = { new() { Width = new(Math.Max(percent, 1), GridUnitType.Star) }, new() { Width = new(Math.Max(100 - percent, .01), GridUnitType.Star) } },
            Children = { new Border { CornerRadius = new(height / 2), Background = Res("Bar"), Effect = new DropShadowEffect { Color = Hex("#A62FFF"), BlurRadius = 10, ShadowDepth = 0, Opacity = .7 } } } }).Set(g => { g.Height = height; g.VerticalAlignment = VerticalAlignment.Center; });
}

/// <summary>Siatka, która dobiera liczbę kolumn do szerokości.</summary>
class FluidGrid : Panel
{
    public double MinItemWidth { get; set; } = 250;
    public double Gap { get; set; } = 15.5;
    /// <summary>Wysokość elementu; 0 oznacza Ratio × szerokość.</summary>
    public double ItemHeight { get; set; }
    public double Ratio { get; set; }
    public int MaxRows { get; set; } = int.MaxValue;
    /// <summary>Mniej elementów niż kolumn: rozciągnij je na cały wiersz.</summary>
    public bool Stretch { get; set; }

    (int Columns, double Width, double Height) Layout(double width)
    {
        var columns = Math.Max(1, (int)((width + Gap) / (MinItemWidth + Gap)));
        if (Stretch) columns = Math.Max(1, Math.Min(columns, InternalChildren.Count));
        var w = Math.Max(0, (width - Gap * (columns - 1)) / columns);
        return (columns, w, ItemHeight > 0 ? ItemHeight : w * Ratio);
    }

    protected override Size MeasureOverride(Size available)
    {
        var width = double.IsInfinity(available.Width) ? 1000 : available.Width;
        var (columns, w, h) = Layout(width);
        for (var i = 0; i < InternalChildren.Count; i++) InternalChildren[i].Measure(i / columns < MaxRows ? new(w, h) : default);
        var rows = Math.Min(MaxRows, (InternalChildren.Count + columns - 1) / columns);
        return new(width, Math.Max(0, rows * (h + Gap) - Gap));
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (columns, w, h) = Layout(final.Width);
        for (var i = 0; i < InternalChildren.Count; i++)
        {
            var visible = i / columns < MaxRows;
            InternalChildren[i].Arrange(visible ? new(i % columns * (w + Gap), i / columns * (h + Gap), w, h) : new(-9999, 0, 0, 0));
            KeyboardNavigation.SetIsTabStop(InternalChildren[i], visible);
        }
        return final;
    }
}
