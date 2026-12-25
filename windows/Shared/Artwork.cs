using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Kinora.Shared
{
    /// <summary>Litera K z makiety, rysowana wektorowo. Proporcje 1,68:1.</summary>
    public class LogoMark : FrameworkElement
    {
        static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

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
            var left = Down("#F46AF6", "#C04BFF", "#A02EFF", "#CC49FF");
            var right = Down("#EE66F6", "#BF4DFF", "#9A3BFF", "#C94BFF");
            dc.DrawGeometry(left, Round(left), Shape(s, .265, .02, .465, .02, .215, .98, .015, .98));
            dc.DrawGeometry(right, Round(right), Shape(s, .74, .02, .985, .02, .622, .51, .865, .98, .597, .98, .463, .676, .33, .75, .39, .48));
            dc.DrawGeometry(Down("#8A3CFF", "#8433FF", "#B445FF"), null, Shape(s, .06, .82, .37, .47, .345, .56, .24, .94, .02, .97));
            dc.DrawGeometry(Down("#8B45FF", "#7C31FF"), null, Shape(s, .4, .47, .625, .505, .463, .676, .33, .75));
        }

        protected override Size MeasureOverride(Size available)
        {
            var h = double.IsInfinity(available.Height) ? available.Width / 1.68 : available.Height;
            return new Size(h * 1.68, h);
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

        public static ImageSource Render(int w, int h, double offset)
        {
            var pixels = new byte[w * h * 4];
            double unit = h * 1.05, horizon = h * .5, view = w / unit;
            System.Threading.Tasks.Parallel.For(0, w, x =>
            {
                var lowest = h;
                var dir = (x / (double)w - .5) * view;
                for (var z = 1.6; z < 15 && lowest > 0; z *= 1.003)
                {
                    var rise = Math.Min(1, Math.Max(0, (z - 1.4) / 6));
                    double wx = offset + dir * z, e = .012 * z;
                    var ground = Height(wx, z);
                    var y = (int)(horizon + (1.5 - ground * (.35 + 1.45 * rise)) / z * unit);
                    if (y >= lowest) continue;
                    double dx = (Height(wx + e, z) - ground) / e, dz = (Height(wx, z + e) - ground) / e;
                    var light = Math.Max(0, (-dx * .75 - dz * .25 + .38) / Math.Sqrt(1 + dx * dx + dz * dz));
                    var snow = Math.Min(1, light * light * 1.5) * (.25 + .75 * rise);
                    var fog = Math.Min(1, Math.Max(0, (z - 6) / 12));
                    double r = 9 + 120 * snow, g = 13 + 135 * snow, b = 52 + 195 * snow;
                    r += (62 - r) * fog; g += (58 - g) * fog; b += (165 - b) * fog;
                    for (var row = Math.Max(0, y); row < lowest; row++)
                    {
                        var i = (row * w + x) * 4;
                        // Dół obrazu przechodzi w granat, żeby napisy i przyciski były czytelne.
                        var fade = Math.Min(1, Math.Max(0, (row / (double)h - .5) / .45));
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
