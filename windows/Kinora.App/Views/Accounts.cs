using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Kinora.Core;
using Kinora.Shared;

namespace Kinora.App.Views;

/// <summary>„Kto ogląda?”</summary>
class ProfilesView : ContentControl, ILayer
{
    static MainWindow Shell => MainWindow.Shell;
    bool managing;
    public ProfilesView() { Focusable = false; Build(); }
    public bool Key(KeyEventArgs e) => false;

    void Build()
    {
        var tiles = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        Button Tile(UIElement picture, string name, Action click)
        {
            var b = Ui.Button("Button", Ui.Column(14, picture, Ui.Text(name, 20).Align(HorizontalAlignment.Center)), click, 212, 22, name);
            b.Width = 176;
            return b.Margin(8, 8, 8, 8);
        }
        foreach (var p in Shell.Store.All())
        {
            var badge = managing ? "trash" : p.Pin != null ? "lock" : null;
            var avatar = Ui.Layers(((FrameworkElement)Pictures.Avatar(Shell.Store.Client(p).Avatar(p.UserId, p.ImageTag), p.UserName, 132)).Align(HorizontalAlignment.Center),
                badge == null ? null : new Border { Width = 38, Height = 38, CornerRadius = new(19), Background = Ui.Res("Violet"), Child = Icons.Make(badge, 19), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 24, 0) });
            tiles.Children.Add(Tile(avatar, p.UserName, () =>
            {
                if (!managing) Unlock(p, () => _ = Shell.Enter(p));
                // Usunięcie profilu to też wyjście z zapomnianego PIN-u: wymaga ponownego hasła.
                else Shell.Ask(S.T("profileremove", p.UserName), S.T("remove"), () => { Shell.Store.Remove(p); if (Shell.Store.All().Count == 0) Shell.ShowProfiles(); else Build(); });
            }));
        }
        if (!managing) tiles.Children.Add(Tile(new Border { Width = 132, Height = 132, CornerRadius = new(66), BorderBrush = Ui.Solid("#6E6699"), BorderThickness = new(2), Background = Ui.Solid("#8014122E"), Child = Icons.Make("plus", 48) }, S.T("add"), () => Shell.Under(new LoginView(null))));
        Content = Ui.Layers(LoginView.Scenery(), Ui.Scroll(Ui.Column(30, new LogoMark { Height = 64, HorizontalAlignment = HorizontalAlignment.Center }, Ui.Text(S.T("who"), 44, FontWeights.Bold).Align(HorizontalAlignment.Center), tiles,
            Ui.Pill("Ghost", null, S.T(managing ? "done" : "manage"), () => { managing = !managing; Build(); }, 44).Align(HorizontalAlignment.Center)).Margin(40, 30, 40, 30).Set(c => c.VerticalAlignment = VerticalAlignment.Center)));
    }

    static void Unlock(Profile p, Action open)
    {
        if (p.Pin == null) { open(); return; }
        Shell.ShowModal(new PinBox(S.T("pinenter", p.UserName), pin =>
        {
            if (!p.PinMatches(pin)) return S.T("pinwrong");
            Shell.CloseModal();
            open();
            return null;
        }, () => Shell.Ask(S.T("profileremove", p.UserName), S.T("remove"), () => { Shell.Store.Remove(p); Shell.ShowProfiles(); })));
    }
}

/// <summary>Cztery kropki i klawiatura; działa też z klawiatury komputera.</summary>
class PinBox : Border
{
    readonly Func<string, string?> done;
    readonly StackPanel dots = Ui.Row(0);
    readonly TextBlock title, error = Ui.Text("", 15.5, null, Ui.Solid("#FF8BA0"));
    string entered = "";
    DateTime blockedUntil;
    int failures;

    /// <param name="done">Zwraca treść błędu albo null, gdy PIN przyjęty.</param>
    public PinBox(string text, Func<string, string?> done, Action? forgot = null)
    {
        this.done = done;
        title = Ui.Text(text, 22, FontWeights.SemiBold);
        (Background, BorderBrush, BorderThickness, CornerRadius, Padding) = (Ui.Solid("#F5110F2B"), Ui.Solid("#8A4FD8"), new(1.4), new(22), new(34, 28, 34, 24));
        (HorizontalAlignment, VerticalAlignment, Focusable, FocusVisualStyle) = (HorizontalAlignment.Center, VerticalAlignment.Center, true, null);
        var pad = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Width = 246 };
        foreach (var k in "123456789 0<") pad.Children.Add(k == ' ' ? new Border() : Ui.Button("Ghost", k == '<' ? Icons.Make("left", 22) : Ui.Text(k.ToString(), 24), () => Press(k), 66, 33, k == '<' ? S.T("back") : k.ToString()).Set(b => { b.Width = 66; b.Margin = new(8); }));
        var link = forgot == null ? null : Ui.Button("Button", Ui.Text(S.T("pinforgot"), 15, null, Ui.Res("Muted")), forgot, 34, 8, S.T("pinforgot"));
        Child = Ui.Column(16, title.Align(HorizontalAlignment.Center), dots.Align(HorizontalAlignment.Center), error.Align(HorizontalAlignment.Center).Set(t => t.Height = 22), pad, link, Ui.Button("Button", Ui.Text(S.T("cancel"), 16), MainWindow.Shell.CloseModal, 38, 8, S.T("cancel")));
        PreviewKeyDown += (_, e) =>
        {
            var k = e.Key;
            if (k is >= Key.D0 and <= Key.D9) Press((char)('0' + (k - Key.D0)));
            else if (k is >= Key.NumPad0 and <= Key.NumPad9) Press((char)('0' + (k - Key.NumPad0)));
            else if (k == Key.Back) Press('<');
            else return;
            e.Handled = true;
        };
        Show();
    }

    public void Restart(string text) { title.Text = text; entered = ""; Show(); }

    void Press(char k)
    {
        if (DateTime.UtcNow < blockedUntil) return;
        if (k == '<') entered = entered == "" ? "" : entered[..^1];
        else if (entered.Length < 4) entered += k;
        error.Text = "";
        Show();
        if (entered.Length < 4) return;
        var pin = entered;
        entered = "";
        if (done(pin) is not { } problem) return;
        error.Text = problem;
        // Zgadywanie po kolei ma być uciążliwe.
        if (++failures >= 5) blockedUntil = DateTime.UtcNow.AddSeconds(15);
        Show();
    }

    void Show()
    {
        dots.Children.Clear();
        for (var i = 0; i < 4; i++) dots.Children.Add(new Border { Width = 18, Height = 18, CornerRadius = new(9), Margin = new(9, 0, 9, 0), BorderBrush = Ui.Solid("#C08BFF"), BorderThickness = new(1.6), Background = i < entered.Length ? Ui.Res("Bar") : Brushes.Transparent });
    }
}

/// <summary>Logowanie: adres serwera, potem hasło albo Quick Connect.</summary>
class LoginView : ContentControl, ILayer, IDisposable
{
    static MainWindow Shell => MainWindow.Shell;
    readonly ContentControl form = new() { Focusable = false };
    readonly TextBlock error = Ui.Wrap("", 15.5, Ui.Solid("#FF8BA0"));
    readonly TextBox server = new(), user = new();
    readonly PasswordBox password = new();
    readonly CheckBox remember = new() { IsChecked = true, FontSize = 15.5 };
    readonly DispatcherTimer poll = new() { Interval = TimeSpan.FromSeconds(3) };
    CancellationTokenSource cancel = new();
    string address = "";
    bool busy;

    public LoginView(Profile? expired)
    {
        Focusable = false;
        remember.Content = S.T("remember");
        var card = new Border { Width = 480, Padding = new(38, 34, 38, 30), CornerRadius = new(24), Background = Ui.Solid("#E00B0A24"), BorderBrush = new LinearGradientBrush(Ui.Hex("#5A4E96"), Ui.Hex("#B45CFF"), 90), BorderThickness = new(1.4), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Child = Ui.Column(0, new LogoMark { Height = 54, HorizontalAlignment = HorizontalAlignment.Center }, Ui.Spaced("KINORA", 25, 5, FontWeights.SemiBold).Margin(0, 9, 0, 22), form) };
        Content = Ui.Layers(Scenery(), Ui.Scroll(card.Margin(20, 20, 20, 20)));
        user.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) password.Focus(); };
        password.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) SignIn(); };
        server.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Connect(); };
        if (expired != null) { (address, server.Text, user.Text) = (expired.Server, expired.Server, expired.UserName); ShowLogin(); } else ShowServer();
    }

    public static UIElement Scenery() => Ui.Layers(new Aurora { Horizon = .74 }, new Border { Background = Ui.Solid("#60020318") });
    public bool Key(KeyEventArgs e) { if (e.Key != System.Windows.Input.Key.Escape || Shell.Store.All().Count == 0) return false; Shell.ShowProfiles(); return true; }
    public void Dispose() { poll.Stop(); cancel.Cancel(); }

    static void Free(FrameworkElement e) { if (e.Parent is Panel p) p.Children.Clear(); }

    void Show(string title, string hint, params UIElement?[] parts)
    {
        poll.Stop();
        error.Text = "";
        Free(error);
        form.Content = Ui.Column(14, [Ui.Text(title, 25, FontWeights.Bold).Align(HorizontalAlignment.Center), Ui.Wrap(hint, 15.5, Ui.Res("Muted")).Set(t => t.TextAlignment = TextAlignment.Center), .. parts, error]);
    }

    Button Wide(string text, Action click) => Ui.Pill("Primary", null, text, click).Set(b => b.Margin = new(0, 6, 0, 0));
    static UIElement Link(string text, Action click) => Ui.Button("Button", Ui.Text(text, 15.5, null, Ui.Solid("#D79BFF")), click, 36, 8, text);

    void ShowServer()
    {
        Free(server);
        Show(S.T("connect"), S.T("connecthint"), Ui.Field(server, S.T("server"), "server"), Wide(S.T("next"), Connect), Shell.Store.All().Count > 0 ? Link(S.T("back"), Shell.ShowProfiles) : null);
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => server.Focus());
    }

    async void Connect()
    {
        if (busy) return;
        busy = true;
        error.Text = "";
        cancel = new();
        try
        {
            Mouse.OverrideCursor = Cursors.Wait;
            var found = await JellyfinClient.FindServer(server.Text, Shell.Store.Device(""), cancel.Token);
            if (cancel.IsCancellationRequested) return;
            if (found == null) { error.Text = S.T("errserver"); return; }
            address = found;
            ShowLogin();
        }
        catch (OperationCanceledException) { }
        finally { Mouse.OverrideCursor = null; busy = false; }
    }

    void ShowLogin()
    {
        Free(user); Free(password); Free(remember);
        Show(S.T("login"), S.T("loginhint"), Ui.Field(user, S.T("username"), "user"), Ui.Field(password, S.T("password"), "lock"), remember.Margin(4, 14),
            address.StartsWith("http://") ? Ui.Wrap(S.T("insecure"), 13.5, Ui.Solid("#FFC98B")) : null, Wide(S.T("signin"), SignIn), Link(S.T("quick"), Quick), Link(S.T("back"), ShowServer), Ui.Wrap(S.T("noaccount"), 13.5, Ui.Res("Muted")).Set(t => t.TextAlignment = TextAlignment.Center));
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (user.Text == "") user.Focus(); else password.Focus(); });
    }

    JellyfinClient Client(string name) => new(address, Shell.Store.Device(name));

    void Finish(Profile p)
    {
        if (remember.IsChecked == true) p = Shell.Store.Save(p);
        _ = Shell.Enter(p);
    }

    async void SignIn()
    {
        if (busy || user.Text.Trim() == "") return;
        busy = true;
        error.Text = "";
        try { Finish(await Client(user.Text.Trim()).Login(user.Text.Trim(), password.Password)); }
        catch (HttpError e) { error.Text = S.T(e.Code is 400 or 401 or 403 ? "errauth" : "errnet"); }
        catch (Exception e) when (Session.IsNetwork(e)) { error.Text = S.T("errnet"); }
        finally { busy = false; }
    }

    async void Quick()
    {
        // Kod nie zna nazwy użytkownika, więc urządzenie dostaje własne id.
        var client = Client("quick-" + Guid.NewGuid().ToString("N")[..8]);
        QuickConnect code;
        try { code = await client.QuickConnectStart(); }
        catch (Exception e) when (Session.IsNetwork(e)) { error.Text = S.T(e is HttpError ? "quickoff" : "errnet"); return; }
        Show("Quick Connect", S.T("quickhint"), Ui.Spaced(code.Code, 44, 10, FontWeights.Bold), Link(S.T("back"), ShowLogin));
        poll.Stop();
        var current = poll.Tag = new object();
        async void Tick(object? s, EventArgs e)
        {
            if (poll.Tag != current) { poll.Tick -= Tick; return; }
            try { if (await client.QuickConnectPoll(code.Secret) is { } p && poll.Tag == current && poll.IsEnabled) { poll.Stop(); poll.Tag = null; Finish(p); } }
            catch (HttpError) { if (poll.Tag == current && poll.IsEnabled) { poll.Stop(); ShowLogin(); error.Text = S.T("errnet"); } }
            catch (Exception x) when (Session.IsNetwork(x)) { }
        }
        poll.Tick += Tick;
        poll.Start();
    }
}
