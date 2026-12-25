using System.IO;
using System.Runtime.InteropServices;

namespace Kinora.App.Player;

/// <summary>
/// libmpv nie wczyta się bez vulkan-1.dll, a plik ten instalują dopiero sterowniki karty graficznej.
/// Gdy go nie ma, wczytujemy dołączony; Windows użyje już wczytanej biblioteki o tej nazwie.
/// </summary>
static class Vulkan
{
    public static string? Find(string systemDir, string appDir) =>
        new[] { Path.Combine(systemDir, "vulkan-1.dll"), Path.Combine(appDir, "vulkan", "vulkan-1.dll") }.FirstOrDefault(File.Exists);

    public static void Load()
    {
        if (Find(Environment.SystemDirectory, AppContext.BaseDirectory) is { } file) NativeLibrary.TryLoad(file, out _);
    }
}
