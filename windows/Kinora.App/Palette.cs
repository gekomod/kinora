using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using Kinora.Shared;

namespace Kinora.App;

/// <summary>Kolor aplikacji. Cały wygląd jest zapisany w fiolecie, a inne kolory są z niego przeliczane.</summary>
static class Palette
{
    const double Violet = 277;
    /// <summary>Nazwa i odcień (0–360).</summary>
    public static readonly (string Id, double Hue)[] All = [("violet", Violet), ("blue", 215), ("teal", 182), ("green", 150), ("orange", 22), ("red", 352), ("pink", 325)];
    static double hue = Violet;

    public static void Use(string id)
    {
        hue = HueOf(id);
        LogoMark.Tint = Map;
        using var stream = typeof(Palette).Assembly.GetManifestResourceStream("theme.xaml")!;
        var xaml = Regex.Replace(new StreamReader(stream).ReadToEnd(), "#(?:[0-9A-Fa-f]{8}|[0-9A-Fa-f]{6})(?=\")", m => Map((Color)ColorConverter.ConvertFromString(m.Value)).ToString());
        Application.Current.Resources.MergedDictionaries[0] = (ResourceDictionary)XamlReader.Parse(xaml);
    }

    static double HueOf(string id) => All.FirstOrDefault(p => p.Id == id, All[0]).Hue;
    public static Color Map(Color c) => Map(c, hue);
    /// <summary>Próbka do ustawień: przycisk w danym kolorze.</summary>
    public static Color Sample(string id) => Map(Color.FromRgb(0xA0, 0x3C, 0xF6), HueOf(id));

    /// <summary>Zmienia odcień fioletów i granatów, a jasność zostawia, więc napisy są tak samo czytelne. Żółcie i czerwienie bez zmian.</summary>
    public static Color Map(Color c, double target)
    {
        if (target == Violet) return c;
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
        if (d == 0) return c;
        var h = 60 * (max == r ? ((g - b) / d + 6) % 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4);
        if (h is < 222 or > 320) return c;
        var s = d / (1 - Math.Abs(max + min - 1));
        h = (target + (h - Violet) * .3 + 360) % 360;
        var light = Luminance(c);
        double low = 0, high = 1;
        for (var i = 0; i < 20; i++) { var l = (low + high) / 2; if (Luminance(FromHsl(h, s, l)) < light) low = l; else high = l; }
        var o = FromHsl(h, s, high);
        return Color.FromArgb(c.A, Byte(o.R), Byte(o.G), Byte(o.B));
    }

    static byte Byte(double v) => (byte)Math.Round(Math.Clamp(v, 0, 1) * 255);

    static (double R, double G, double B) FromHsl(double h, double s, double l)
    {
        double F(double n) { var k = (n + h / 30) % 12; return l - s * Math.Min(l, 1 - l) * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)); }
        return (F(0), F(8), F(4));
    }

    public static double Luminance(Color c) => Luminance((c.R / 255.0, c.G / 255.0, c.B / 255.0));
    static double Luminance((double R, double G, double B) c)
    {
        static double Linear(double v) => v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4);
        return .2126 * Linear(c.R) + .7152 * Linear(c.G) + .0722 * Linear(c.B);
    }
}
