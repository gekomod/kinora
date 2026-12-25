namespace Kinora.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("kinora-test-").FullName;
    public string File(string name) => System.IO.Path.Combine(Path, name);
    public void Dispose() { try { Directory.Delete(Path, true); } catch (IOException) { } }
}

public static class Wait
{
    public static async Task Until(Func<bool> done, int seconds = 15)
    {
        for (var end = DateTime.UtcNow.AddSeconds(seconds); !done(); await Task.Delay(20))
            if (DateTime.UtcNow > end) throw new TimeoutException("Warunek nie zaszedł na czas");
    }
}
