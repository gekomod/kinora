using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Kinora.Core;

namespace Kinora.App.Views;

class SettingsPage : Page
{
    static AppSettings Settings => Shell.Settings;
    readonly StackPanel list = new() { MaxWidth = 860, HorizontalAlignment = HorizontalAlignment.Left };

    readonly StackPanel sections = new();
    bool toHome;

    /// <param name="home">Od razu przewija do edycji strony głównej.</param>
    public SettingsPage(bool home = false)
    {
        toHome = home;
        Content = Ui.Scroll(Ui.Column(22, Heading(S.T("settings")), list).Set(p => p.Margin = Inset));
    }

    public override void Shown()
    {
        Build();
        if (toHome) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () => sections.BringIntoView(new Rect(0, -90, 1, 700)));
        toHome = false;
    }

    static void Save(Action change) { change(); Settings.Save(); }

    void Group(string icon, string title, params FrameworkElement?[] rows)
    {
        var column = Ui.Column(0, Ui.Row(14, Icons.Make(icon, 25, Ui.Solid("#D79BFF"), 1.7), Ui.Text(title, 19, FontWeights.SemiBold)).Margin(0, 0, 0, 8));
        foreach (var r in rows.OfType<FrameworkElement>()) column.Children.Add(r.Set(x => { x.MinHeight = 48; x.Margin = new(39, 3, 0, 3); }));
        list.Children.Add(Ui.Tile(column.Margin(22, 18, 22, 16)).Margin(0, 0, 0, 14));
    }

    static FrameworkElement Line(string text, UIElement control, string? hint = null) => Ui.Between(Ui.Column(2, Ui.Text(text, 16.5), hint == null ? null : Ui.Text(hint, 14, null, Ui.Res("Muted"))).Set(c => c.VerticalAlignment = VerticalAlignment.Center), ((FrameworkElement)control).Set(c => c.VerticalAlignment = VerticalAlignment.Center));
    static FrameworkElement Check(string text, bool value, Action<bool> changed)
    {
        var box = new CheckBox { Content = Ui.Text(text, 16.5), IsChecked = value, VerticalAlignment = VerticalAlignment.Center };
        box.Click += (_, _) => Save(() => changed(box.IsChecked == true));
        System.Windows.Automation.AutomationProperties.SetName(box, text);
        return box;
    }

    void Build()
    {
        list.Children.Clear();
        var profile = Session.Profile;
        var saved = Shell.Store.All().Any(p => p.Key == profile.Key);
        Group("user", S.T("profiles"), Line(profile.UserName, Ui.Pill("Ghost", null, S.T("switch"), Shell.ShowProfiles, 42), S.T("profileshint")),
            // Konto bez „zapamiętaj mnie” nie jest zapisane, więc nie ma czego blokować.
            saved ? Line(S.T("pin"), profile.Pin == null ? Ui.Pill("Ghost", "lock", S.T("pinset"), () => ChangePin(false), 42)
                : Ui.Row(10, Ui.Pill("Ghost", null, S.T("pinchange"), () => ChangePin(false), 42), Ui.Pill("Ghost", null, S.T("pinremove"), () => ChangePin(true), 42)), S.T("pinhint")) : null);

        Group("eye", S.T("appearance"), Line(S.T("color"), Colors(), S.T(Palette.All.Any(p => p.Id == Settings.Theme) ? Settings.Theme : "violet")));
        ShowSections();
        Group("home", S.T("homepage"), Ui.Wrap(S.T("homehint"), 14, Ui.Res("Muted")), sections);

        var languages = new (string, string)[] { ("pl", S.T("pl")), ("en", S.T("en")) };
        Group("playcircle", S.T("playback"), Line(S.T("audiolang"), Ui.Choice([("", S.T("langapp")), .. languages, ("file", S.T("langfile"))], Settings.Audio, v => Save(() => Settings.Audio = v))),
            Line(S.T("sublang"), Ui.Choice([("", S.T("langfile")), .. languages, ("no", S.T("off"))], Settings.Subtitles, v => Save(() => Settings.Subtitles = v))),
            Check(S.T("autoplay"), Settings.Autoplay, v => Settings.Autoplay = v), Check(S.T("fill"), Settings.Fill, v => Settings.Fill = v),
            Check(S.T("screensaver"), Settings.Screensaver, v => Settings.Screensaver = v));
        Group("download", S.T("downloads"), Line(S.T("downloaddir"), Ui.Pill("Ghost", "folder", S.T("change"), PickFolder, 42), Settings.DownloadDir));
        Group("globe", S.T("language"), Line(S.T("language"), Ui.Choice([("", S.T("system")), ("pl", "Polski"), ("en", "English")], Settings.Language, v => { Save(() => Settings.Language = v); Shell.Rebuild(); })));
        Group("info", S.T("about"), Line(S.T("version", App.Version), Shell.Update != null ? Ui.Pill("Primary", null, S.T("updatenow"), () => _ = Shell.InstallUpdate(), 42) : Ui.Pill("Ghost", null, S.T("checknow"), CheckNow, 42), S.T("license")),
            Check(S.T("checkupdates"), Settings.CheckUpdates, v => Settings.CheckUpdates = v),
            Line("github.com/gekomod/kinora", Ui.Pill("Ghost", null, "GitHub", () => Process.Start(new ProcessStartInfo("https://github.com/gekomod/kinora") { UseShellExecute = true }), 42)));
    }

    UIElement Colors()
    {
        var row = Ui.Row(0);
        foreach (var (id, _) in Palette.All)
        {
            var on = id == Settings.Theme;
            var circle = new System.Windows.Shapes.Ellipse { Width = 28, Height = 28, Fill = new System.Windows.Media.SolidColorBrush(Palette.Sample(id)) };
            var b = Ui.Button("Button", Ui.Layers(circle, on ? Icons.Make("check", 15, null, 3) : null), () => { Save(() => Settings.Theme = id); Shell.Rebuild(); }, 42, 21, S.T(id));
            (b.Width, b.ToolTip) = (42, S.T(id));
            if (on) System.Windows.Automation.AutomationProperties.SetItemStatus(b, "✓");
            row.Children.Add(b);
        }
        return row;
    }

    /// <summary>Widoczne sekcje w swojej kolejności, pod nimi ukryte.</summary>
    void ShowSections()
    {
        // Lista mogła zostać w poprzednim kafelku.
        (sections.Parent as Panel)?.Children.Remove(sections);
        FillSections();
    }

    void FillSections(string? focus = null)
    {
        var key = Session.Profile.Key;
        var shown = HomeLayout.Clean(Settings.Home.GetValueOrDefault(key));
        void Change(List<string> to, string id) { Save(() => Settings.Home[key] = to); FillSections(id); }
        sections.Children.Clear();
        foreach (var id in shown.Concat(HomeLayout.All.Except(shown)))
        {
            var name = S.T(id switch { HomeLayout.Hero => "homehero", "tiles" => "hometiles", "resume" => "continue", _ => id });
            var box = new CheckBox { Content = Ui.Text(name, 16.5), IsChecked = shown.Contains(id), VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(box, name);
            box.Click += (_, _) => Change(HomeLayout.Toggle(shown, id), id);
            Button Arrow(string icon, string text, int step)
            {
                var b = Ui.Button("Button", Icons.Make(icon, 15, null, 2.6), () => Change(HomeLayout.Move(shown, id, step), id), 38, 10, S.T(text) + ": " + name);
                (b.Width, b.ToolTip, b.IsEnabled) = (38, S.T(text), HomeLayout.CanMove(shown, id, step));
                return b;
            }
            sections.Children.Add(Ui.Between(box, id == HomeLayout.Hero || !shown.Contains(id) ? null : Ui.Row(4, Arrow("up", "moveup", -1), Arrow("down", "movedown", 1))).Set(r => r.Height = 44));
            // Po przebudowie klawiatura zostaje przy tej samej sekcji.
            if (id == focus) Dispatcher.BeginInvoke(() => box.Focus());
        }
        sections.Children.Add(Ui.Pill("Ghost", null, S.T("homereset"), () => { Save(() => Settings.Home.Remove(key)); FillSections(); }, 40).Set(b => { b.HorizontalAlignment = HorizontalAlignment.Left; b.IsEnabled = !shown.SequenceEqual(HomeLayout.Default); }).Margin(0, 10));
    }

    async void CheckNow()
    {
        try
        {
            await Shell.CheckUpdate();
            if (Shell.Update == null) Shell.Toast(S.T("uptodate"));
            if (Shell.Session != null) Build();
        }
        catch (Exception e) when (MainWindow.IsUpdateError(e)) { Shell.Toast(S.T("updatefail")); }
    }

    void PickFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = S.T("downloaddir"), InitialDirectory = System.IO.Directory.Exists(Settings.DownloadDir) ? Settings.DownloadDir : "" };
        if (dialog.ShowDialog(Shell) != true) return;
        Save(() => Settings.DownloadDir = dialog.FolderName);
        Build();
    }

    void ChangePin(bool remove)
    {
        var profile = Session.Profile;
        void Store(string? pin) { var p = profile.WithPin(pin); Shell.Store.Update(p); Session.Profile = p; Shell.CloseModal(); Build(); }
        var step = profile.Pin == null ? 1 : 0;
        string first = "";
        PinBox box = null!;
        box = new PinBox(S.T(step == 0 ? "pincurrent" : "pinnew"), pin =>
        {
            if (step == 0)
            {
                if (!profile.PinMatches(pin)) return S.T("pinwrong");
                if (remove) { Store(null); return null; }
                step = 1;
                box.Restart(S.T("pinnew"));
            }
            else if (step == 1) { (first, step) = (pin, 2); box.Restart(S.T("pinrepeat")); }
            else if (pin == first) Store(pin);
            else { step = 1; box.Restart(S.T("pinnew")); return S.T("pinwrong"); }
            return null;
        });
        Shell.ShowModal(box);
    }
}

static class BellView
{
    public static UIElement Build(List<Item> news, Action<Item> open, Action update)
    {
        var list = Ui.Column(12, Ui.Text(S.T("news"), 20, FontWeights.Bold));
        if (MainWindow.Shell.Update is { } u)
            list.Children.Add(Ui.Tile(Ui.Between(Ui.Text(S.T("updateready", u.Version), 16, FontWeights.SemiBold), Ui.Pill("Primary", null, S.T("updatenow"), update, 38)).Margin(14, 12, 12, 12)).Margin(0, 12));
        var api = MainWindow.Shell.Session!.Api;
        foreach (var i in news)
        {
            var b = Ui.Button("Button", Ui.Row(14, Pictures.Cover(8, 120, api.Poster(i)).Size(44, 64), Ui.Column(3, Ui.Text(i.Type == "Episode" ? i.SeriesName ?? i.Name : i.Name, 16, FontWeights.SemiBold), Ui.Text(i.Added?.ToLocalTime().ToString("d MMMM", new System.Globalization.CultureInfo(S.Language)) ?? "", 13.5, null, Ui.Res("Muted"))).Set(c => c.VerticalAlignment = VerticalAlignment.Center)), () => open(i), 76, 10, i.Name);
            (b.HorizontalContentAlignment, b.Padding) = (HorizontalAlignment.Left, new(8, 0, 8, 0));
            list.Children.Add(b);
        }
        if (news.Count == 0 && MainWindow.Shell.Update == null) list.Children.Add(Ui.Text(S.T("nonews"), 15.5, null, Ui.Res("Muted")).Margin(0, 10, 0, 6));
        return list;
    }
}
