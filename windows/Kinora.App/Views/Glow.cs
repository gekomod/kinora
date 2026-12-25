using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kinora.App.Views;

/// <summary>Świetlna fala pod banerem i maska, która wtapia w nią obraz. Liczone punkt po punkcie, więc nic nie ma krawędzi.</summary>
class Glow : FrameworkElement
{
    /// <summary>Wysokość banera i zapas, na którym poświata gaśnie.</summary>
    public const double Edge = 403, Below = 170;
    const int Top = 130;
    double menu;
    ImageSource? image;

    /// <summary>Szerokość menu: baner leży także pod nim.</summary>
    public double Menu { get => menu; set { if (menu == value) return; (menu, image) = (value, null); InvalidateVisual(); } }

    public Glow() => (IsHitTestVisible, Height, VerticalAlignment, Margin) = (false, Edge + Below, VerticalAlignment.Top, new(0, 0, 0, -Below));

    static double Step(double from, double to, double x) { var t = Math.Clamp((x - from) / (to - from), 0, 1); return t * t * (3 - 2 * t); }

    // Prawa część fali: położenie i wysokość nad dolną krawędzią, z makiety.
    static readonly (double X, double Y)[] rise = [(0, 0), (.23, 20), (.4, 36), (.6, 41), (.72, 42), (.86, 48), (1, 74)];

    static double Rise(double t)
    {
        if (t <= 0) return 0;
        var i = 0;
        while (i < rise.Length - 2 && t > rise[i + 1].X) i++;
        double Slope(int n) => n == 0 ? 0 : n == rise.Length - 1 ? 240 : (rise[n + 1].Y - rise[n - 1].Y) / (rise[n + 1].X - rise[n - 1].X);
        double w = rise[i + 1].X - rise[i].X, u = Math.Min(1, (t - rise[i].X) / w), u2 = u * u, u3 = u2 * u;
        return (2 * u3 - 3 * u2 + 1) * rise[i].Y + (u3 - 2 * u2 + u) * w * Slope(i) + (3 * u2 - 2 * u3) * rise[i + 1].Y + (u3 - u2) * w * Slope(i + 1);
    }

    /// <summary>Wysokość fali i jej siła w danym miejscu.</summary>
    static (double Y, double Strength, double Right) At(double x, double width, double menu)
    {
        double page = width - menu, u = x - menu, reach = Math.Min(330, page * .3), t = (u / page - .57) / .43;
        if (t > 0) return (Edge - Rise(t), Step(0, .6, t), t);
        var fall = u < 0 ? 62 - u * .41 : 62 * Math.Exp(-u / (reach * .45));
        return (Edge - fall, Step(-110, 30, u) * (1 - Step(reach * .1, reach * 1.05, u)), 0);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var width = (int)Math.Ceiling(ActualWidth);
        if (width <= 0) return;
        if (image == null || image.Width != width) image = Draw(width, menu);
        dc.DrawImage(image, new Rect(0, Edge - Top, width, image.Height));
    }

    static BitmapSource Draw(int width, double menu)
    {
        const int height = Top + (int)Below;
        var pixels = new byte[width * height * 4];
        Color core = Ui.Hex("#F0A8FF"), line = Ui.Hex("#B04CFA"), haze = Ui.Hex("#6A2CD0");
        Parallel.For(0, width, x =>
        {
            var (at, strength, _) = At(x + .5, width, menu);
            if (strength <= 0) return;
            // Pod menu wchodzi sama poświata, bez linii.
            var sharp = Step(-35, 35, x - menu);
            var noise = new Random(x);
            for (var y = 0; y < height; y++)
            {
                double d = y + .5 + Edge - Top - at, far = Math.Abs(d);
                // Poświata gaśnie do zera, zanim skończy się obraz.
                var end = Step(0, 45, y) * Step(height, height - 70, y);
                double r = 0, g = 0, b = 0, a = 0;
                void Over(Color c, double k) { k = Math.Clamp(k * strength, 0, 1); r = c.R * k + r * (1 - k); g = c.G * k + g * (1 - k); b = c.B * k + b * (1 - k); a = k + a * (1 - k); }
                Over(haze, .68 * Math.Exp(-far / (d < 0 ? 30 : 58)) * end);
                Over(line, .6 * sharp * Math.Exp(-far / 7.5));
                Over(core, .85 * sharp * Math.Exp(-far * far / 2.2));
                // Drobny szum usuwa widoczne stopnie w ciemnych przejściach.
                byte Put(double v) => (byte)Math.Clamp(v + (a > .004 ? noise.NextDouble() : 0), 0, 255);
                var i = (y * width + x) * 4;
                var alpha = (byte)Math.Clamp(Math.Ceiling(a * 255) + 1, 0, 255);
                if (a <= .004) continue;
                (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (Math.Min(alpha, Put(b)), Math.Min(alpha, Put(g)), Math.Min(alpha, Put(r)), alpha);
            }
        });
        var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, width * 4);
        image.Freeze();
        return image;
    }

    /// <summary>Maska obrazu banera: gaśnie w stronę menu i kończy się na fali.</summary>
    public static Brush Mask(double width, double menu)
    {
        const int step = 3;
        int w = Math.Max(1, (int)(width / step)), h = (int)(Edge / step);
        var pixels = new byte[w * h * 4];
        for (var x = 0; x < w; x++)
        {
            var px = (x + .5) * width / w;
            var (at, _, t) = At(px, width, menu);
            // W środku fali nie widać, więc obraz gaśnie tam dłużej.
            var end = t > 0 ? at : Edge;
            double soft = 150 - 105 * Step(0, .5, t), side = Step(.12, .56, (px - menu) / (width - menu));
            for (var y = 0; y < h; y++)
                pixels[(y * w + x) * 4 + 3] = (byte)(255 * side * (1 - Step(end - soft, end + 1, (y + .5) * Edge / h)));
        }
        var image = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, pixels, w * 4);
        image.Freeze();
        return new ImageBrush(image) { Stretch = Stretch.Fill };
    }
}
