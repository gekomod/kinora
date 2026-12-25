namespace Kinora.Core;

/// <summary>Kiedy włączyć wygaszacz. Czas w milisekundach od startu systemu.</summary>
public class SaverClock(long now)
{
    long busyUntil = now;

    /// <summary>Po zamknięciu wygaszacza liczymy od nowa.</summary>
    public void Touch(long now) => busyUntil = now;

    /// <summary>
    /// <paramref name="idle"/> to czas od ostatniego ruchu myszy lub klawisza. W czasie odtwarzania (<paramref name="busy"/>)
    /// nigdy, a po pauzie albo końcu filmu pełne <paramref name="delay"/> liczy się od tej chwili.
    /// </summary>
    public bool Due(long now, long idle, bool busy, long delay)
    {
        if (busy) { busyUntil = now; return false; }
        return Math.Min(idle, now - busyUntil) >= delay;
    }
}
