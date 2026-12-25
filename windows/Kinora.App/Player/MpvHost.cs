using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Kinora.App.Player;

/// <summary>Zwykłe okno potomne, w którym rysuje mpv.</summary>
class MpvHost : HwndHost
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint CreateWindowEx(int ex, string type, string name, int style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint data);
    [DllImport("user32.dll")] static extern bool DestroyWindow(nint window);
    [DllImport("gdi32.dll")] static extern nint GetStockObject(int index);
    [DllImport("user32.dll")] static extern int FillRect(nint dc, ref Rect rect, nint brush);
    [DllImport("user32.dll")] static extern bool GetClientRect(nint window, out Rect rect);
    [DllImport("user32.dll")] static extern nint GetDC(nint window);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint window, nint dc);
    [DllImport("user32.dll")] static extern bool ValidateRect(nint window, nint rect);
    struct Rect { public int L, T, R, B; }

    public event Action<nint>? Ready;

    protected override HandleRef BuildWindowCore(HandleRef parent)
    {
        const int child = 0x40000000, visible = 0x10000000, clip = 0x02000000;
        var window = CreateWindowEx(0, "static", "", child | visible | clip, 0, 0, 1, 1, parent.Handle, 0, 0, 0);
        Dispatcher.BeginInvoke(() => Ready?.Invoke(window));
        return new(this, window);
    }

    protected override void DestroyWindowCore(HandleRef window) => DestroyWindow(window.Handle);

    protected override nint WndProc(nint window, int message, nint w, nint l, ref bool handled)
    {
        // Czarne tło, zanim mpv pokaże pierwszą klatkę i po jego zamknięciu; zwykłe okno "static" malowałoby na biało.
        if ((message is 0x14 or 0x0F) && GetClientRect(window, out var rect))
        {
            var dc = message == 0x14 ? w : GetDC(window);
            FillRect(dc, ref rect, GetStockObject(4));
            if (message == 0x0F) { ReleaseDC(window, dc); ValidateRect(window, 0); }
            handled = true;
            return message == 0x14 ? 1 : 0;
        }
        return base.WndProc(window, message, w, l, ref handled);
    }
}
