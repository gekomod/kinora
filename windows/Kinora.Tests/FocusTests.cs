using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Kinora.App;

namespace Kinora.Tests;

public class FocusTests
{
    /// <summary>Kafle, które nie mieszczą się w rzędzie, nie mogą dostać fokusu: strzałka ginęłaby poza ekranem.</summary>
    [Fact]
    public void Strzałki_w_rzędzie_omijają_kafle_których_nie_widać()
    {
        Exception? error = null;
        var thread = new Thread(() => { try { Check(); } catch (Exception e) { error = e; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(error);
    }

    static void Check()
    {
        var menu = new Button { Content = "Start", Width = 80, HorizontalAlignment = HorizontalAlignment.Left };
        var row = new FluidGrid { MinItemWidth = 200, Gap = 10, ItemHeight = 90, MaxRows = 1, Margin = new(100, 0, 0, 0) };
        var cards = Enumerable.Range(0, 7).Select(i => new Button { Content = i }).ToArray();
        foreach (var c in cards) row.Children.Add(c);
        using var source = new HwndSource(new HwndSourceParameters("test", 760, 100) { WindowStyle = 0 });
        var root = new Grid { Width = 760, Height = 100, Children = { menu, row } };
        source.RootVisual = root;
        root.UpdateLayout();
        Assert.Same(cards[1], cards[0].PredictFocus(FocusNavigationDirection.Right));
        Assert.Same(cards[1], cards[2].PredictFocus(FocusNavigationDirection.Left));
        Assert.Same(cards[0], cards[1].PredictFocus(FocusNavigationDirection.Left));
        Assert.Same(menu, cards[0].PredictFocus(FocusNavigationDirection.Left));
        Assert.DoesNotContain(cards[2].PredictFocus(FocusNavigationDirection.Right), cards.Skip(3));
    }
}
