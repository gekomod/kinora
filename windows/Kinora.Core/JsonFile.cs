using System.Text.Json;

namespace Kinora.Core;

public static class JsonFile
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true, IgnoreReadOnlyProperties = false };

    /// <summary>Uszkodzony plik odkładamy jako .bad i zaczynamy od wartości domyślnej.</summary>
    public static T Load<T>(string path, Func<T> fallback) where T : class
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? fallback() : fallback(); }
        catch (JsonException)
        {
            try { File.Copy(path, path + ".bad", true); } catch (IOException) { }
            return fallback();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return fallback(); }
    }

    /// <summary>Zapis przez plik obok, żeby przerwanie nie zostawiło połowy danych.</summary>
    public static void Save<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, Options));
        File.Move(temp, path, true);
    }
}
