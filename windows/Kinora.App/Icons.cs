using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Kinora.App;

/// <summary>Własne ikony kreskowe na siatce 24×24. Wpis z prefiksem "*" jest wypełniony.</summary>
static class Icons
{
    static string Circle(double x, double y, double r) => FormattableString.Invariant($"M{x - r},{y} a{r},{r} 0 1 0 {2 * r},0 a{r},{r} 0 1 0 {-2 * r},0 Z ");
    static string Box(double x, double y, double w, double h, double r) => FormattableString.Invariant(
        $"M{x + r},{y} h{w - 2 * r} a{r},{r} 0 0 1 {r},{r} v{h - 2 * r} a{r},{r} 0 0 1 {-r},{r} h{2 * r - w} a{r},{r} 0 0 1 {-r},{-r} v{2 * r - h} a{r},{r} 0 0 1 {r},{-r} Z ");

    static readonly Dictionary<string, string> data = new()
    {
        ["home"] = "M2.5,11.5 L12,3 L21.5,11.5 M5,9.8 V20.5 H9.3 V15.5 a1.5,1.5 0 0 1 1.5,-1.5 h2.4 a1.5,1.5 0 0 1 1.5,1.5 V20.5 H19 V9.8",
        ["compass"] = Circle(12, 12, 10) + "M16.5,7.5 L14,14 L7.5,16.5 L10,10 Z " + Circle(12, 12, .6),
        ["film"] = Box(2, 3, 20, 18, 2.5) + "M7,3 V21 M17,3 V21 M7,12 H17 M2,7.5 H7 M2,12 H7 M2,16.5 H7 M17,7.5 H22 M17,12 H22 M17,16.5 H22",
        ["reel"] = Circle(12, 11.7, 9.6) + Circle(12, 6.9, 1.6) + Circle(7.2, 11.7, 1.6) + Circle(16.8, 11.7, 1.6) + Circle(12, 16.5, 1.6) + Circle(12, 11.7, .3) + "M18.6,18.6 L21.6,21.4",
        ["library"] = Box(6.5, 2.5, 15, 15.5, 2.5) + "M2.5,6 V19 A2.5,2.5 0 0 0 5,21.5 H18 M12,7.2 L17,10.2 L12,13.2 Z",
        ["tv"] = Box(1.8, 6.5, 20.4, 14.5, 2.4) + "M8,2.6 L11,6.3 M16,2.6 L13,6.3",
        ["bear"] = "M5.2,9.6 C2,8 2.6,3.6 5.8,3.6 C7.6,3.6 8.6,4.8 8.9,6 C10.8,5.3 13.2,5.3 15.1,6 C15.4,4.8 16.4,3.6 18.2,3.6 C21.4,3.6 22,8 18.8,9.6 C20.2,11.4 20.7,13 20.5,14.8 C20.1,18.6 16.4,20.8 12,20.8 C7.6,20.8 3.9,18.6 3.5,14.8 C3.3,13 3.8,11.4 5.2,9.6 Z M8.6,11.4 V12 M15.4,11.4 V12 M8.6,16.4 C8.6,14.4 10,13.6 12,13.6 C14,13.6 15.4,14.4 15.4,16.4 C15.4,18 14,18.6 12,18.6 C10,18.6 8.6,18 8.6,16.4 Z M12,15.2 V16.4",
        ["torii"] = "M1.8,3.5 C8,5.2 16,5.2 22.2,3.5 L21.6,6.8 H2.4 Z M3.4,11 H20.6 M6.4,6.8 L5.4,21 H8.2 L8.8,11 M17.6,6.8 L18.6,21 H15.8 L15.2,11 M12,6.8 V11",
        ["doc"] = "M14,2.5 H6.5 A2,2 0 0 0 4.5,4.5 V19.5 A2,2 0 0 0 6.5,21.5 H17.5 A2,2 0 0 0 19.5,19.5 V8 Z M14,2.5 V8 H19.5 M8.6,12.6 H15.4 M8.6,16.4 H14",
        ["live"] = Circle(12, 12, 1.8) + "M8.3,16 A5.6,5.6 0 0 1 8.3,8 M15.7,8 A5.6,5.6 0 0 1 15.7,16 M5,19 A10,10 0 0 1 5,5 M19,5 A10,10 0 0 1 19,19",
        ["folder"] = "M2.5,6 A2,2 0 0 1 4.5,4 H9 L11.5,7 H19.5 A2,2 0 0 1 21.5,9 V18 A2,2 0 0 1 19.5,20 H4.5 A2,2 0 0 1 2.5,18 Z",
        ["star"] = "M12,2.6 L14.9,8.7 L21.6,9.5 L16.7,14.1 L18,20.7 L12,17.4 L6,20.7 L7.3,14.1 L2.4,9.5 L9.1,8.7 Z",
        ["starfill"] = "*M12,2.6 L14.9,8.7 L21.6,9.5 L16.7,14.1 L18,20.7 L12,17.4 L6,20.7 L7.3,14.1 L2.4,9.5 L9.1,8.7 Z",
        ["download"] = "M12,2.5 V15 M6.5,10 L12,15.5 L17.5,10 M2.5,17.5 V21 H21.5 V17.5",
        ["gear"] = Circle(12, 12, 3) + "M10.2,2.8 A2,2 0 0 1 13.8,2.8 A2.4,2.4 0 0 0 17.2,4.2 A2,2 0 0 1 19.8,6.8 A2.4,2.4 0 0 0 21.2,10.2 A2,2 0 0 1 21.2,13.8 A2.4,2.4 0 0 0 19.8,17.2 A2,2 0 0 1 17.2,19.8 A2.4,2.4 0 0 0 13.8,21.2 A2,2 0 0 1 10.2,21.2 A2.4,2.4 0 0 0 6.8,19.8 A2,2 0 0 1 4.2,17.2 A2.4,2.4 0 0 0 2.8,13.8 A2,2 0 0 1 2.8,10.2 A2.4,2.4 0 0 0 4.2,6.8 A2,2 0 0 1 6.8,4.2 A2.4,2.4 0 0 0 10.2,2.8 Z",
        ["bell"] = "M12,2.5 V4 M5.5,17 C7,15.4 6.6,12.6 6.6,10 C6.6,6.4 9,4 12,4 C15,4 17.4,6.4 17.4,10 C17.4,12.6 17,15.4 18.5,17 Q19.8,18.4 18,18.4 H6 Q4.2,18.4 5.5,17 Z M9.8,21 C11,22.2 13,22.2 14.2,21",
        ["search"] = Circle(10.2, 10.2, 7.4) + "M15.8,15.8 L22,22",
        ["min"] = "M4,12 H20", ["max"] = "M4.5,4.5 H19.5 V19.5 H4.5 Z", ["restore"] = "M4,8 H16 V20 H4 Z M8,8 V4 H20 V16 H16", ["close"] = "M4.5,4.5 L19.5,19.5 M19.5,4.5 L4.5,19.5",
        ["down"] = "M5,9 L12,16 L19,9", ["up"] = "M5,16 L12,9 L19,16", ["right"] = "M8.5,4 L16.5,12 L8.5,20", ["left"] = "M15.5,4 L7.5,12 L15.5,20",
        ["play"] = "*M6,3.5 L21,12 L6,20.5 Z", ["pause"] = "*M6,4 H10 V20 H6 Z M14,4 H18 V20 H14 Z", ["next"] = "*M5,4 L16,12 L5,20 Z M17,4 H20 V20 H17 Z",
        ["playcircle"] = Circle(12, 12, 10) + "M10,8.4 L15.8,12 L10,15.6 Z",
        ["plus"] = "M12,4 V20 M4,12 H20", ["check"] = "M4,12.5 L10,18.5 L20.5,6", ["checkcircle"] = Circle(12, 12, 10) + "M7.5,12.5 L10.8,15.8 L16.6,8.8",
        ["back10"] = "M4.5,3.5 V9 H10 M4.9,8.6 A9,9 0 1 1 3,13", ["fwd10"] = "M19.5,3.5 V9 H14 M19.1,8.6 A9,9 0 1 0 21,13",
        ["volume"] = "M3,9 H7 L12.5,4.5 V19.5 L7,15 H3 Z M16,8.5 A5,5 0 0 1 16,15.5 M18.8,5.5 A9.2,9.2 0 0 1 18.8,18.5", ["mute"] = "M3,9 H7 L12.5,4.5 V19.5 L7,15 H3 Z M16.5,9 L22,15 M22,9 L16.5,15",
        ["subtitles"] = Box(2, 4.5, 20, 15, 2.5) + "M6,11.5 H9 M12,11.5 H18 M6,15.5 H13 M16,15.5 H18", ["audio"] = "M4,9.5 V14.5 M8,6 V18 M12,3 V21 M16,7 V17 M20,10 V14",
        ["full"] = "M3,8.5 V3 H8.5 M15.5,3 H21 V8.5 M21,15.5 V21 H15.5 M8.5,21 H3 V15.5", ["window"] = "M8.5,3 V8.5 H3 M21,8.5 H15.5 V3 M15.5,21 V15.5 H21 M3,15.5 H8.5 V21",
        ["fit"] = Box(2, 5, 20, 14, 2) + "M6,9.5 V14.5 M18,9.5 V14.5 M6,12 H18",
        ["trash"] = "M3.5,6 H20.5 M9,6 V3 H15 V6 M5.5,6 L6.5,21 H17.5 L18.5,6 M10,10 V17 M14,10 V17",
        ["lock"] = Box(4.5, 10.5, 15, 10.5, 2) + "M8,10.5 V7 A4,4 0 0 1 16,7 V10.5", ["user"] = Circle(12, 7.5, 4.5) + "M3.5,21 C4,16.5 7.5,14.5 12,14.5 C16.5,14.5 20,16.5 20.5,21",
        ["server"] = Box(3, 3.5, 18, 7, 2) + Box(3, 13.5, 18, 7, 2) + "M7,7 H7.1 M7,17 H7.1", ["eye"] = "M1.8,12 C6.5,4 17.5,4 22.2,12 C17.5,20 6.5,20 1.8,12 Z " + Circle(12, 12, 3),
        ["grid"] = Box(3, 3, 7.5, 7.5, 1.5) + Box(13.5, 3, 7.5, 7.5, 1.5) + Box(3, 13.5, 7.5, 7.5, 1.5) + Box(13.5, 13.5, 7.5, 7.5, 1.5), ["list"] = "M8.5,5 H21 M8.5,12 H21 M8.5,19 H21 M3.5,5 H3.6 M3.5,12 H3.6 M3.5,19 H3.6",
        ["globe"] = Circle(12, 12, 10) + "M2,12 H22 M12,2 C6.5,7.5 6.5,16.5 12,22 M12,2 C17.5,7.5 17.5,16.5 12,22", ["info"] = Circle(12, 12, 10) + "M12,11 V17 M12,7.2 V7.3",
        ["edit"] = "M4,20 L5,15.5 L16.5,4 L20,7.5 L8.5,19 Z",
    };

    public static UIElement Make(string name, double size, Brush? brush = null, double thickness = 1.9)
    {
        var text = data[name];
        var filled = text[0] == '*';
        var path = new Path { Data = Geometry.Parse(filled ? text[1..] : text), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
        brush ??= Brushes.White;
        path.Stroke = brush;
        path.StrokeThickness = filled ? 1.6 : thickness;
        if (filled) path.Fill = brush;
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(path);
        return new Viewbox { Width = size, Height = size, Child = canvas, IsHitTestVisible = false };
    }

    public static bool Has(string name) => data.ContainsKey(name);
}
