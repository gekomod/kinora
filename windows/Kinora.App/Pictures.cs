using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Kinora.Core;

namespace Kinora.App;

/// <summary>Obrazki z serwera z pamięcią podręczną na dysku. Brak obrazka to nie błąd.</summary>
static class Pictures
{
    public static string CacheDir { get; set; } = "";
    static readonly ConcurrentDictionary<string, WeakReference<BitmapSource>> memory = new();
    static readonly SemaphoreSlim limit = new(6);
    static int pending;
    public static bool Busy => pending > 0;

    public static async Task<BitmapSource?> Load(string? source, int width)
    {
        if (source == null) return null;
        var key = width + "|" + source;
        if (memory.TryGetValue(key, out var weak) && weak.TryGetTarget(out var known)) return known;
        Interlocked.Increment(ref pending);
        await limit.WaitAsync();
        try
        {
            return await Task.Run(async () =>
            {
                var file = source;
                if (source.StartsWith("http"))
                {
                    file = Path.Combine(CacheDir, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(source)))[..32]);
                    if (!File.Exists(file))
                    {
                        using var response = await JellyfinClient.DefaultHttp.GetAsync(source);
                        if (!response.IsSuccessStatusCode) return null;
                        Directory.CreateDirectory(CacheDir);
                        var temp = file + "." + Guid.NewGuid().ToString("N")[..6];
                        await File.WriteAllBytesAsync(temp, await response.Content.ReadAsByteArrayAsync());
                        File.Move(temp, file, true);
                    }
                }
                try
                {
                    var image = new BitmapImage();
                    using var stream = File.OpenRead(file);
                    image.BeginInit();
                    (image.CacheOption, image.DecodePixelWidth, image.StreamSource) = (BitmapCacheOption.OnLoad, width, stream);
                    image.EndInit();
                    image.Freeze();
                    memory[key] = new((BitmapSource)image);
                    return (BitmapSource)image;
                }
                // Uszkodzony plik w pamięci podręcznej: następnym razem pobierzemy go od nowa.
                catch (Exception e) when (e is NotSupportedException or FileFormatException) { if (file != source) File.Delete(file); return null; }
            });
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or NotSupportedException) { return null; }
        finally { limit.Release(); Interlocked.Decrement(ref pending); }
    }

    /// <summary>Obrazek przycięty do zaokrąglonej ramki. Próbuje kolejnych adresów.</summary>
    public static Border Cover(double radius, int width, params string?[] sources)
    {
        var border = new Border { CornerRadius = new(radius), Background = Ui.Solid("#17133B") };
        async void Fill()
        {
            foreach (var s in sources)
            {
                if (await Load(s, width) is not { } image) continue;
                var brush = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
                RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
                border.Background = brush;
                brush.BeginAnimation(Brush.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
                return;
            }
        }
        Fill();
        return border;
    }

    /// <summary>Logo tytułu, a bez niego sam tytuł.</summary>
    public static ContentControl Logo(string? url, UIElement fallback, double maxWidth, double maxHeight, HorizontalAlignment align)
    {
        var host = new ContentControl { Content = url == null ? fallback : null, Focusable = false, HorizontalAlignment = align, HorizontalContentAlignment = align };
        async void Fill()
        {
            var image = await Load(url, 800);
            host.Content = image == null ? fallback : new Image { Source = image, MaxWidth = maxWidth, MaxHeight = maxHeight, Stretch = Stretch.Uniform, HorizontalAlignment = align };
        }
        if (url != null) Fill();
        return host;
    }

    public static UIElement Avatar(string? url, string name, double size)
    {
        var letter = Ui.Text(name == "" ? "?" : name[..1].ToUpper(), size * .44, FontWeights.Bold).Align(HorizontalAlignment.Center);
        var back = new Border { CornerRadius = new(size / 2), Background = new LinearGradientBrush(Ui.Hex("#5B7CFA"), Ui.Hex("#B02FFA"), 45), Child = letter };
        var picture = Cover(size / 2, (int)(size * 2), url);
        picture.Background = Brushes.Transparent;
        return Ui.Layers(back, picture, new Border { CornerRadius = new(size / 2), BorderBrush = Ui.Solid("#C77BFF"), BorderThickness = new(1.8), Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Ui.Hex("#A030FF"), BlurRadius = 9, ShadowDepth = 0 } }).Set(g => { (g.Width, g.Height) = (size, size); g.VerticalAlignment = VerticalAlignment.Center; });
    }

    /// <summary>Trzyma pamięć podręczną poniżej 400 MB.</summary>
    public static void Trim()
    {
        try
        {
            var files = new DirectoryInfo(CacheDir).GetFiles().OrderByDescending(f => f.LastWriteTimeUtc).ToList();
            long total = 0;
            foreach (var f in files) if ((total += f.Length) > 400_000_000) f.Delete();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
