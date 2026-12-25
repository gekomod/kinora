using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Kinora.Shared
{
    /// <summary>Litera K z makiety, rysowana wektorowo.</summary>
    public class LogoMark : FrameworkElement
    {
        /// <summary>Szerokość do wysokości.</summary>
        public const double Ratio = 1.4;
        /// <summary>Zmiana barwy razem z kolorem aplikacji.</summary>
        public static Func<Color, Color> Tint { get; set; } = c => c;

        static Color C(string hex) => Tint((Color)ColorConverter.ConvertFromString(hex));

        static Geometry Shape(Size s, params double[] p)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(p[0] * s.Width, p[1] * s.Height), true, true);
                for (var i = 2; i < p.Length; i += 2) c.LineTo(new Point(p[i] * s.Width, p[i + 1] * s.Height), true, true);
            }
            g.Freeze();
            return g;
        }

        static Brush Down(params string[] colors)
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            for (var i = 0; i < colors.Length; i++) b.GradientStops.Add(new GradientStop(C(colors[i]), i / (double)(colors.Length - 1)));
            b.Freeze();
            return b;
        }

        public static void Draw(DrawingContext dc, Size s)
        {
            // Obrys w kolorze wypełnienia zaokrągla rogi jak na makiecie.
            Pen Round(Brush b) => new Pen(b, s.Height * .035) { LineJoin = PenLineJoin.Round };
            var arm = new LinearGradientBrush(new GradientStopCollection { new GradientStop(C("#4E27A8"), .27), new GradientStop(C("#8A42E6"), .4), new GradientStop(C("#A855F0"), .58), new GradientStop(C("#D56CF6"), 1) }, 0);
            arm.Freeze();
            var leg = Down("#8A3DE4", "#9A45EA", "#BC52F4");
            var bar = Down("#E07AF8", "#CF62F4", "#D05CF4");
            dc.DrawGeometry(arm, Round(arm), Shape(s, .76, .02, .98, .02, .275, .85, .39, .435));
            dc.DrawGeometry(leg, Round(leg), Shape(s, .638, .55, .925, .98, .685, .98, .49, .68, .56, .59));
            dc.DrawGeometry(bar, Round(bar), Shape(s, .275, .02, .46, .02, .245, .9, .19, .98, .02, .98));
        }

        protected override Size MeasureOverride(Size available)
        {
            var h = double.IsInfinity(available.Height) ? available.Width / Ratio : available.Height;
            return new Size(h * Ratio, h);
        }

        protected override void OnRender(DrawingContext dc) => Draw(dc, RenderSize);
    }

    /// <summary>Zorza nad górami: panel instalatora i tło logowania.</summary>
    public class Aurora : FrameworkElement
    {
        static ImageSource? wideMountains, tallMountains;

        /// <summary>Znak odtwarzania na tle gór, jak w instalatorze.</summary>
        public bool ShowPlay { get; set; }
        /// <summary>Wysokość, na której zaczynają się góry (0–1).</summary>
        public double Horizon { get; set; } = .7;

        static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
            dc.DrawRectangle(new LinearGradientBrush(new GradientStopCollection
            {
                new GradientStop(C("#02030F"), 0), new GradientStop(C("#060A2A"), .35), new GradientStop(C("#12185A"), Horizon), new GradientStop(C("#1B2C86"), 1),
            }, 90), null, new Rect(0, 0, w, h));
            var random = new Random(7);
            for (var i = 0; i < 60; i++)
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)random.Next(30, 150), 220, 220, 255)), null, new Point(random.NextDouble() * w, random.NextDouble() * h * Horizon * .8), .7, .7);

            dc.DrawImage(Curtain(), new Rect(0, 0, w, h));
            var wide = w > h;
            var mountains = wide ? wideMountains ?? (wideMountains = Mountains.Render(1100, 420, 21.3)) : tallMountains ?? (tallMountains = Mountains.Render(420, 520, 4.2));
            var top = h * (Horizon - .2);
            dc.DrawImage(mountains, new Rect(0, top, w, h - top));
            dc.DrawRectangle(new RadialGradientBrush(C("#A02E5BE0"), Color.FromArgb(0, 30, 60, 200)) { Center = new Point(1, 1), GradientOrigin = new Point(1, 1), RadiusX = .9, RadiusY = .9 }, null, new Rect(0, top, w, h - top));

            if (ShowPlay)
            {
                var size = Math.Min(w * .17, h * .1);
                double cx = w * .47, cy = h * (Horizon + .005);
                var play = new StreamGeometry();
                using (var c = play.Open())
                {
                    c.BeginFigure(new Point(cx - size * .45, cy - size * .58), true, true);
                    c.LineTo(new Point(cx + size * .6, cy), true, true);
                    c.LineTo(new Point(cx - size * .45, cy + size * .58), true, true);
                }
                dc.DrawEllipse(new RadialGradientBrush(C("#90B36BFF"), Colors.Transparent), null, new Point(cx, cy), size * 1.7, size * 1.7);
                var white = new LinearGradientBrush(Colors.White, C("#E2C8FF"), 90);
                dc.DrawGeometry(white, new Pen(white, size * .1) { LineJoin = PenLineJoin.Round }, play);
            }
            dc.Pop();
        }

        /// <summary>Zasłona zorzy liczona punkt po punkcie i rozciągana, więc bez pasków.</summary>
        ImageSource Curtain()
        {
            const int cw = 240, ch = 200;
            var pixels = new byte[cw * ch * 4];
            for (var x = 0; x < cw; x++)
            {
                var t = x / (double)cw;
                var foot = Horizon - .05 - .15 * t + .03 * Math.Sin(t * 7);
                var tall = .2 + .05 * Math.Sin(t * 9) + .03 * Math.Sin(t * 37) + .015 * Math.Sin(t * 83);
                var strength = .62 + .22 * Math.Sin(t * 23) * Math.Sin(t * 9) + .1 * Math.Sin(t * 61);
                var mix = Math.Max(0, Math.Min(1, t * 1.8 - .3));
                for (var y = 0; y < ch; y++)
                {
                    var d = (foot - y / (double)ch) / tall;
                    var a = d < 0 ? Math.Exp(d * 9) : Math.Exp(-d * 2.4) * Math.Max(0, 1 - d * .55);
                    a = Math.Max(0, Math.Min(1, a * strength));
                    var i = (y * cw + x) * 4;
                    double r = 165 + (25 - 165) * mix, g = 60 + (225 - 60) * mix, b = 250 + (205 - 250) * mix;
                    pixels[i] = (byte)(b * a); pixels[i + 1] = (byte)(g * a); pixels[i + 2] = (byte)(r * a); pixels[i + 3] = (byte)(255 * a);
                }
            }
            return System.Windows.Media.Imaging.BitmapSource.Create(cw, ch, 96, 96, PixelFormats.Pbgra32, null, pixels, cw * 4);
        }
    }

    /// <summary>Spokojna noc nad górami: panel instalatora.</summary>
    public class Night : FrameworkElement
    {
        /// <summary>Fioletowa łuna z lewej, jak na ekranie powitalnym.</summary>
        public bool Dusk { get; set; }
        /// <summary>Wysokość szczytów (0–1).</summary>
        public double Horizon { get; set; } = .72;
        /// <summary>Szczyty: położenie w szerokości panelu, wysokość, odległość.</summary>
        public double[][] Peaks { get; set; } = { new[] { .27, 3.0, 8.5 }, new[] { .02, 2.4, 9.0 }, new[] { .5, 2.3, 9.0 }, new[] { .72, 2.75, 9.5 }, new[] { .98, 2.9, 9.0 }, new[] { .4, 1.6, 6.5 }, new[] { .85, 1.7, 6.5 } };

        static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
            dc.DrawRectangle(new LinearGradientBrush(new GradientStopCollection
            {
                new GradientStop(C("#05070F"), 0), new GradientStop(C("#080C1C"), Horizon * .4), new GradientStop(C("#121B36"), Horizon * .84), new GradientStop(C("#4A70B4"), Horizon + .09), new GradientStop(C("#5E86C8"), 1),
            }, 90), null, new Rect(0, 0, w, h));
            void Glow(string color, double x, double y, double rx, double ry)
            {
                var c = C(color);
                dc.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(c, 0), new GradientStop(Color.FromArgb((byte)(c.A * .45), c.R, c.G, c.B), .45), new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1) }), null, new Point(x * w, y * h), rx * w, ry * h);
            }
            if (Dusk)
            {
                Glow("#F0C88AE4", -.08, Horizon + .05, .6, .2);
                Glow("#706A3CB0", .1, Horizon + .03, .7, .2);
            }
            Glow("#B08CC4F8", .78, Horizon + .08, .5, .13);
            dc.DrawImage(Rays(), new Rect(0, 0, w, h));
            // Horyzont obrazu gór jest w połowie jego wysokości, a szczyty nieco wyżej.
            double wide = Math.Max(w * 1.5, h * .9), tall = wide * .8;
            dc.DrawImage(Mountains.Render(900, 720, 4.2, Peaks.Select(p => new[] { .5 + (p[0] - .5) * w / wide, p[1], p[2] }).ToArray()), new Rect((w - wide) / 2, h * Horizon - tall * .3, wide, tall));
            dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb(0, 14, 18, 34), C("#E00D1120"), 90), null, new Rect(0, h * (Horizon + .1), w, h * (.9 - Horizon) + 1));
            dc.Pop();
        }

        /// <summary>Ledwo widoczne pionowe smugi światła nad horyzontem.</summary>
        ImageSource Rays()
        {
            const int cw = 240, ch = 200;
            var pixels = new byte[cw * ch * 4];
            for (var x = 0; x < cw; x++)
            {
                var t = x / (double)cw;
                var strength = .1 + .1 * Math.Sin(t * 31 + 1) * Math.Sin(t * 11) + .05 * Math.Sin(t * 67);
                for (var y = 0; y < ch; y++)
                {
                    var d = (Horizon + .06 - y / (double)ch) / .34;
                    var a = d < 0 ? 0 : Math.Max(0, Math.Min(1, d * 4)) * Math.Max(0, 1 - d) * Math.Max(0, strength);
                    var i = (y * cw + x) * 4;
                    double r = Dusk ? 200 - 90 * t : 110, g = Dusk ? 130 + 50 * t : 180;
                    pixels[i] = (byte)(245 * a); pixels[i + 1] = (byte)(g * a); pixels[i + 2] = (byte)(r * a); pixels[i + 3] = (byte)(255 * a);
                }
            }
            return System.Windows.Media.Imaging.BitmapSource.Create(cw, ch, 96, 96, PixelFormats.Pbgra32, null, pixels, cw * 4);
        }
    }

    /// <summary>Ośnieżone góry liczone z szumu: kolumna po kolumnie, od najbliższego planu, ze światłem z prawej.</summary>
    static class Mountains
    {
        static double Hash(int x, int y)
        {
            unchecked
            {
                var n = (uint)(x * 374761393 + y * 668265263);
                n = (n ^ (n >> 13)) * 1274126177;
                return ((n ^ (n >> 16)) & 0xFFFFFF) / (double)0xFFFFFF;
            }
        }

        static double Noise(double x, double y)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            double fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            var a = Hash(ix, iy) + (Hash(ix + 1, iy) - Hash(ix, iy)) * fx;
            var b = Hash(ix, iy + 1) + (Hash(ix + 1, iy + 1) - Hash(ix, iy + 1)) * fx;
            return a + (b - a) * fy;
        }

        /// <summary>Szum grzbietowy: ostre granie, łagodne doliny.</summary>
        static double Height(double x, double z)
        {
            double sum = 0, size = 1, weight = 1;
            double px = x * .42, pz = z * .42;
            for (var i = 0; i < 6; i++)
            {
                var n = 1 - Math.Abs(Noise(px, pz) * 2 - 1);
                n *= n;
                sum += n * size * weight;
                weight = Math.Min(1, n * 1.6);
                size *= .4;
                var t = px * 1.62 - pz * 1.18;
                pz = px * 1.18 + pz * 1.62 + 5.3;
                px = t + 1.7;
            }
            return sum;
        }

        /// <summary>Stożki szczytów porżnięte żlebami, a między nimi niskie wzgórza.</summary>
        static double Massif(double x, double z, double[][] peaks, double view)
        {
            var sum = .28 * Height(x * 1.5 + 9, z * 1.5);
            foreach (var p in peaks)
            {
                double dx = x - (p[0] - .5) * view * p[2], dz = z - p[2], d = Math.Sqrt(dx * dx + dz * dz), r = p[1] * 1.95;
                if (d >= r) continue;
                var angle = Math.Atan2(dz, dx) + .35 * Math.Sin(d * 2.1);
                var gully = Math.Abs(Noise(angle * 2.4 + p[1] * 40, d * .7) * 2 - 1) * .5 + Math.Abs(Noise(angle * 5.5 + 60, d * 1.7) * 2 - 1) * .32 + Math.Abs(Noise(angle * 12 + 20, d * 3.4) * 2 - 1) * .18;
                var fall = 1 - d / r;
                sum = Math.Max(sum, p[1] * Math.Pow(fall, 1.35) - gully * Math.Min(d * .7, .8) * fall + .2 * Height(x * 2.2, z * 2.2) * Math.Min(1, .25 + d));
            }
            return sum;
        }

        public static ImageSource Render(int w, int h, double offset, double[][]? peaks = null)
        {
            var pixels = new byte[w * h * 4];
            double unit = h * 1.05, horizon = h * .5, view = w / unit;
            var night = peaks != null;
            double Height(double x, double z) => night ? Massif(x - offset, z, peaks!, view) : Mountains.Height(x, z);
            System.Threading.Tasks.Parallel.For(0, w, x =>
            {
                var lowest = h;
                var dir = (x / (double)w - .5) * view;
                for (var z = 1.6; z < 15 && lowest > 0; z *= 1.003)
                {
                    var rise = Math.Min(1, Math.Max(0, (z - 1.4) / 6));
                    double wx = offset + dir * z, e = .012 * z;
                    var ground = Height(wx, z);
                    var y = (int)(horizon + (1.5 - ground * (night ? 1 : .35 + 1.45 * rise)) / z * unit);
                    if (y >= lowest) continue;
                    double dx = (Height(wx + e, z) - ground) / e, dz = (Height(wx, z + e) - ground) / e;
                    var light = Math.Max(0, (-dx * .75 - dz * .25 + .38) / Math.Sqrt(1 + dx * dx + dz * dz));
                    var snow = Math.Min(1, light * light * 1.5) * (.25 + .75 * rise);
                    var fog = Math.Min(1, Math.Max(0, (z - 6) / 12));
                    double r = 9 + 120 * snow, g = 13 + 135 * snow, b = 52 + 195 * snow;
                    if (night) { snow = Math.Min(1, .05 + Math.Pow(light, 1.4) * 1.7); r = 12 + 128 * snow; g = 17 + 146 * snow; b = 38 + 178 * snow; r += (72 - r) * fog; g += (92 - g) * fog; b += (140 - b) * fog; }
                    else { r += (62 - r) * fog; g += (58 - g) * fog; b += (165 - b) * fog; }
                    for (var row = Math.Max(0, y); row < lowest; row++)
                    {
                        var i = (row * w + x) * 4;
                        // Dół obrazu przechodzi w granat, żeby napisy i przyciski były czytelne.
                        var fade = Math.Min(1, Math.Max(0, (row / (double)h - .5) / .45));
                        if (night) fade = 0;
                        pixels[i] = (byte)Math.Min(255, b + (82 - b) * fade * .8);
                        pixels[i + 1] = (byte)Math.Min(255, g + (22 - g) * fade * .8);
                        pixels[i + 2] = (byte)Math.Min(255, r + (12 - r) * fade * .8);
                        pixels[i + 3] = 255;
                    }
                    lowest = Math.Max(0, y);
                }
            });
            var image = System.Windows.Media.Imaging.BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, pixels, w * 4);
            image.Freeze();
            return image;
        }
    }
}
