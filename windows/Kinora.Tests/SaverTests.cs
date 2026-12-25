namespace Kinora.Tests;

public class SaverTests
{
    [Fact]
    public void Włącza_się_po_dwóch_minutach_bez_ruchu()
    {
        var clock = new SaverClock(0);
        Assert.False(clock.Due(119_000, 119_000, false, 120_000));
        Assert.True(clock.Due(120_000, 120_000, false, 120_000));
        Assert.False(clock.Due(500_000, 1_000, false, 120_000));
    }

    [Fact]
    public void W_czasie_filmu_nigdy_a_po_pauzie_od_zera()
    {
        var clock = new SaverClock(0);
        Assert.False(clock.Due(3_600_000, 3_600_000, true, 120_000));
        Assert.False(clock.Due(3_700_000, 3_700_000, false, 120_000));
        Assert.True(clock.Due(3_720_000, 3_720_000, false, 120_000));
    }

    [Fact]
    public void Po_zamknięciu_liczy_od_nowa()
    {
        var clock = new SaverClock(0);
        clock.Touch(200_000);
        Assert.False(clock.Due(201_000, 201_000, false, 120_000));
    }
}
