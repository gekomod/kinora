using System.IO.Compression;
using Kinora.Setup.Engine;

namespace Kinora.Tests;

public sealed class SetupTests : IDisposable
{
    readonly TempDir temp = new();
    readonly FakeSystem system;
    string Target => temp.File("KINORA");
    public SetupTests() => system = new(temp.File("ustawienia"));
    public void Dispose() => temp.Dispose();

    class FakeSystem(string settings) : ISystem
    {
        public long Free = long.MaxValue;
        public string? Registered;
        public string? FailOn;
        public HashSet<Shortcut> Shortcuts = [];
        public string SettingsDir => settings;
        public string? ShortcutDir;
        public string? InstalledDir => Registered?.Split('|')[0];
        public long FreeSpace(string dir) => Free;
        public void Register(string dir, string version, long size) { if (FailOn == "rejestr") throw new UnauthorizedAccessException(); if (FailOn == "rejestr-raz") { FailOn = null; Registered = dir; throw new UnauthorizedAccessException(); } Registered = dir + "|" + version + "|" + (size > 0); }
        public void Unregister() => Registered = null;
        public bool HasShortcut(Shortcut kind) => Shortcuts.Contains(kind);
        public void AddShortcut(Shortcut kind, string dir) { if (FailOn == kind.ToString()) throw new IOException(); Shortcuts.Add(kind); ShortcutDir = dir; }
        public void RemoveShortcut(Shortcut kind) => Shortcuts.Remove(kind);
    }

    static Payload Zip(params (string Name, string Text)[] files)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            foreach (var (name, text) in files) { using var w = new StreamWriter(zip.CreateEntry(name).Open()); w.Write(text); }
        stream.Position = 0;
        return new Payload(stream);
    }

    static Payload V1 => Zip(("Uninstall.exe", "u"), ("KINORA.exe", "jeden"), ("stary.dll", "stary"), ("jezyki/pl.dll", "pl"));
    static Payload V2 => Zip(("KINORA.exe", "dwa"), ("nowy.dll", "nowy"));

    void Install(Payload payload, string version = "0.1.1", bool? shortcuts = true, IProgress<double>? progress = null, CancellationToken cancel = default, string? dir = null)
    {
        using (payload) Installer.Run(new InstallOptions { Dir = dir ?? Target, Version = version, DesktopShortcut = shortcuts, StartShortcut = shortcuts }, payload, system, progress, cancel);
    }

    string Read(string name) => File.ReadAllText(Path.Combine(Target, name));
    /// <summary>Obok celu nie może zostać żaden folder roboczy.</summary>
    void NoLeftovers() => Assert.DoesNotContain(Directory.GetFileSystemEntries(temp.Path), e => Path.GetFileName(e) is not ("KINORA" or "ustawienia"));

    [Fact]
    public void Nowa_instalacja()
    {
        var steps = new List<double>();
        Install(V1, progress: new Now(steps.Add));
        Assert.Equal("jeden", Read("KINORA.exe"));
        Assert.Equal("pl", Read("jezyki/pl.dll"));
        Assert.Equal(Target + "|0.1.1|True", system.Registered);
        Assert.Equal(2, system.Shortcuts.Count);
        Assert.Equal(1, steps[^1]);
        Assert.Equal(steps.Order(), steps);
        NoLeftovers();
    }

    [Fact]
    public void Widać_nazwę_kopiowanego_pliku()
    {
        var names = new List<string>();
        using (var payload = V1) Installer.Run(new InstallOptions { Dir = Target, Version = "0.1.1" }, payload, system, null, default, names.Add);
        Assert.Equal(["Uninstall.exe", "KINORA.exe", "stary.dll", "jezyki/pl.dll"], names);
    }

    class Now(Action<double> report) : IProgress<double> { public void Report(double v) => report(v); }

    [Fact]
    public void Skróty_tylko_na_życzenie() { Install(V1, shortcuts: false); Assert.Empty(system.Shortcuts); }

    [Fact]
    public void Aktualizacja_usuwa_stare_pliki_a_zostawia_obce_i_skróty()
    {
        Install(V1);
        system.Shortcuts.Remove(Shortcut.Desktop);
        File.WriteAllText(Path.Combine(Target, "moje.txt"), "moje");
        Install(V2, "0.1.2", shortcuts: null);
        Assert.Equal("dwa", Read("KINORA.exe"));
        Assert.False(File.Exists(Path.Combine(Target, "stary.dll")));
        Assert.False(Directory.Exists(Path.Combine(Target, "jezyki")));
        Assert.Equal("moje", Read("moje.txt"));
        Assert.Equal([Shortcut.StartMenu], system.Shortcuts);
        Assert.EndsWith("0.1.2|True", system.Registered);
        NoLeftovers();
    }

    [Theory]
    [InlineData("rejestr")]
    [InlineData("StartMenu")]
    public void Błąd_w_nowej_instalacji_nic_nie_zostawia(string step)
    {
        system.FailOn = step;
        Assert.ThrowsAny<Exception>(() => Install(V1));
        Assert.False(Directory.Exists(Target));
        Assert.Null(system.Registered);
        Assert.Empty(system.Shortcuts);
        NoLeftovers();
    }

    [Fact]
    public void Zajęty_plik_przywraca_starą_wersję()
    {
        Install(V1);
        using (File.Open(Path.Combine(Target, "stary.dll"), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.ThrowsAny<IOException>(() => Install(V2, "0.1.2", null));
        Assert.Equal("jeden", Read("KINORA.exe"));
        Assert.Equal("stary", Read("stary.dll"));
        Assert.False(File.Exists(Path.Combine(Target, "nowy.dll")));
        Assert.EndsWith("0.1.1|True", system.Registered);
        NoLeftovers();
        // Lista plików też wróciła: kolejna aktualizacja działa normalnie.
        Install(V2, "0.1.2", null);
        Assert.False(File.Exists(Path.Combine(Target, "stary.dll")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Plik_przytrzymany_przez_antywirus_nie_zostawia_folderu_roboczego(bool update)
    {
        Install(V1);
        FileStream? scanned = null;
        // Otwarcie bez zgody na usuwanie, puszczone po chwili: tak zachowuje się skaner.
        void Hold()
        {
            var folder = Directory.GetDirectories(temp.Path, update ? "KINORA.old-*" : "KINORA.new-*").Single();
            scanned = File.Open(Path.Combine(folder, "KINORA.exe"), FileMode.Open, FileAccess.Read, FileShare.Read);
            _ = Task.Delay(update ? 700 : 3500).ContinueWith(_ => scanned.Dispose());
        }
        var held = false;
        var progress = new Now(v => { if (!held && v >= (update ? .97 : .9)) { held = true; Hold(); } });
        if (update) Install(V2, "0.1.2", null, progress);
        else
            using (File.Open(Path.Combine(Target, "Uninstall.exe"), FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.ThrowsAny<IOException>(() => Install(V2, "0.1.2", null, progress));
        Assert.NotNull(scanned);
        scanned.Dispose();
        NoLeftovers();
    }

    [Fact]
    public void Anulowanie_przywraca_starą_wersję()
    {
        Install(V1);
        var cancel = new CancellationTokenSource();
        Assert.ThrowsAny<OperationCanceledException>(() => Install(V2, "0.1.2", null, new Now(v => { if (v > 0) cancel.Cancel(); }), cancel.Token));
        Assert.Equal("jeden", Read("KINORA.exe"));
        Assert.Equal("stary", Read("stary.dll"));
        NoLeftovers();
    }

    [Fact]
    public void Anulowanie_nowej_instalacji_nic_nie_zostawia()
    {
        Assert.ThrowsAny<OperationCanceledException>(() => Install(V1, cancel: new CancellationToken(true)));
        Assert.False(Directory.Exists(Target));
        NoLeftovers();
    }

    [Fact]
    public void Za_mało_miejsca()
    {
        system.Free = 10;
        Assert.Throws<NoSpaceException>(() => Install(V1));
        Assert.False(Directory.Exists(Target));
    }

    [Theory]
    [InlineData("../zly.txt")]
    [InlineData("a/../../zly.txt")]
    [InlineData("C:/zly.txt")]
    [InlineData("/zly.txt")]
    [InlineData("KINORA.exe:strumien")]
    public void Pakiet_nie_wychodzi_poza_folder(string name)
    {
        Assert.Throws<InvalidDataException>(() => Install(Zip(("KINORA.exe", "x"), (name, "zły"))));
        Assert.False(File.Exists(temp.File("zly.txt")));
        Assert.False(Directory.Exists(Target));
        NoLeftovers();
    }

    [Fact]
    public void Odinstalowanie_usuwa_swoje_a_zostawia_obce()
    {
        Install(V1);
        File.WriteAllText(Path.Combine(Target, "jezyki", "moje.txt"), "moje");
        Directory.CreateDirectory(system.SettingsDir);
        File.WriteAllText(Path.Combine(system.SettingsDir, "settings.json"), "{}");
        Assert.True(Uninstaller.Run(Target, false, system));
        Assert.Equal([Path.Combine(Target, "jezyki", "moje.txt")], Directory.GetFiles(Target, "*", SearchOption.AllDirectories));
        Assert.Null(system.Registered);
        Assert.Empty(system.Shortcuts);
        Assert.True(File.Exists(Path.Combine(system.SettingsDir, "settings.json")));
    }

    [Fact]
    public void Odinstalowanie_czeka_na_plik_przytrzymany_przez_antywirus()
    {
        Install(V1);
        var scanned = File.Open(Path.Combine(Target, "KINORA.exe"), FileMode.Open, FileAccess.Read, FileShare.Read);
        _ = Task.Delay(700).ContinueWith(_ => scanned.Dispose());
        Assert.True(Uninstaller.Run(Target, false, system));
        Assert.False(Directory.Exists(Target));
    }

    [Fact]
    public void Niepełne_odinstalowanie_można_powtórzyć()
    {
        Install(V1);
        using (File.Open(Path.Combine(Target, "KINORA.exe"), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.False(Uninstaller.Run(Target, false, system));
        Assert.True(File.Exists(Path.Combine(Target, "Uninstall.exe")));
        Assert.NotNull(system.Registered);
        Assert.True(Uninstaller.Run(Target, false, system));
        Assert.False(Directory.Exists(Target));
        Assert.Null(system.Registered);
    }

    [Fact]
    public void Instalacja_w_innym_folderze_usuwa_poprzednią()
    {
        Install(V1);
        File.WriteAllText(Path.Combine(Target, "moje.txt"), "moje");
        var other = temp.File("Inny");
        Install(V2, "0.1.2", dir: other);
        Assert.Equal([Path.Combine(Target, "moje.txt")], Directory.GetFiles(Target, "*", SearchOption.AllDirectories));
        Assert.Equal("dwa", File.ReadAllText(Path.Combine(other, "KINORA.exe")));
        Assert.StartsWith(other + "|0.1.2", system.Registered);
        Assert.Equal(other, system.ShortcutDir);
    }

    [Fact]
    public void Nieudana_instalacja_w_innym_folderze_zostawia_poprzednią()
    {
        Install(V1);
        system.FailOn = "rejestr-raz";
        Assert.ThrowsAny<Exception>(() => Install(V2, "0.1.2", dir: temp.File("Inny")));
        Assert.Equal("jeden", Read("KINORA.exe"));
        Assert.StartsWith(Target + "|0.1.1", system.Registered);
        Assert.Equal(Target, system.ShortcutDir);
        Assert.Equal(2, system.Shortcuts.Count);
    }

    [Fact]
    public void Odinstalowanie_starej_kopii_nie_rusza_wpisu_nowej()
    {
        Install(V1);
        var old = temp.File("Stara");
        Directory.CreateDirectory(old);
        foreach (var f in new[] { "Uninstall.exe", "KINORA.exe", Installer.ListFile }) File.Copy(Path.Combine(Target, f), Path.Combine(old, f));
        Assert.True(Uninstaller.Run(old, false, system));
        Assert.False(Directory.Exists(old));
        Assert.StartsWith(Target, system.Registered);
        Assert.Equal(2, system.Shortcuts.Count);
    }

    [Fact]
    public void Działająca_KINORA_jest_widoczna_także_bez_zamka()
    {
        // Tak wygląda aplikacja zostawiona w sesji innego użytkownika.
        var fake = temp.File("KINORA.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), fake);
        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(fake, "-n 30 127.0.0.1") { CreateNoWindow = true })!;
        try { Assert.True(RunningApps.Any("Local\\nieistniejący-zamek")); }
        finally { process.Kill(); process.WaitForExit(); }
    }

    [Fact]
    public void Odinstalowanie_z_ustawieniami_nie_rusza_filmów()
    {
        Install(V1);
        Directory.CreateDirectory(Path.Combine(system.SettingsDir, "cache"));
        Directory.CreateDirectory(Path.Combine(system.SettingsDir, "Filmy"));
        File.WriteAllText(Path.Combine(system.SettingsDir, "cache", "a"), "");
        File.WriteAllText(Path.Combine(system.SettingsDir, "profiles.json"), "{}");
        File.WriteAllText(Path.Combine(system.SettingsDir, "Filmy", "film.mkv"), "film");
        Assert.True(Uninstaller.Run(Target, true, system));
        Assert.False(Directory.Exists(Target));
        Assert.Equal([Path.Combine(system.SettingsDir, "Filmy", "film.mkv")], Directory.GetFiles(system.SettingsDir, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Odinstalowanie_nie_ufa_ścieżkom_z_listy()
    {
        Install(V1);
        File.WriteAllText(temp.File("KINORA.txt"), "obcy");
        var list = Path.Combine(Target, Installer.ListFile);
        File.WriteAllText(list, File.ReadAllText(list).Replace("stary.dll", "..\\/KINORA.txt"));
        Uninstaller.Run(Target, false, system);
        Assert.True(File.Exists(temp.File("KINORA.txt")));
    }

    [Fact]
    public void Folder_bez_listy_nie_jest_odinstalowywany()
    {
        Directory.CreateDirectory(Target);
        File.WriteAllText(Path.Combine(Target, "a.txt"), "a");
        Uninstaller.Run(Target, false, system);
        Assert.True(File.Exists(Path.Combine(Target, "a.txt")));
    }

    [Fact]
    public void Wybór_folderu()
    {
        Assert.Equal(PathError.Empty, InstallPath.Resolve("  ").Error);
        Assert.Equal(PathError.NotFull, InstallPath.Resolve("KINORA").Error);
        Assert.Equal(PathError.NotFull, InstallPath.Resolve(@"C:KINORA").Error);
        Assert.Equal(PathError.NotFull, InstallPath.Resolve(@"\\serwer\udzial\KINORA").Error);
        Assert.Equal(PathError.Invalid, InstallPath.Resolve(@"C:\a|b").Error);
        Assert.Equal(PathError.Invalid, InstallPath.Resolve(@"C:\a:b").Error);
        Assert.Equal(PathError.Drive, InstallPath.Resolve(Enumerable.Range('A', 26).Select(c => (char)c + @":\").First(d => !Directory.Exists(d) && !DriveInfo.GetDrives().Any(x => x.Name == d)) + "KINORA").Error);
        var root = Path.GetPathRoot(temp.Path)!;
        Assert.Equal(root + "KINORA", InstallPath.Resolve(root).Path, true);

        Assert.Equal(Target, InstallPath.Resolve(Target).Path);
        Assert.Equal(Target, InstallPath.Resolve(" \"" + Target + "\\\" ").Path);
        Directory.CreateDirectory(Target);
        Assert.Equal(Target, InstallPath.Resolve(Target).Path);
        // Obcy folder z plikami dostaje podfolder, własny zostaje.
        File.WriteAllText(Path.Combine(Target, "obcy.txt"), "");
        Assert.Equal(Path.Combine(Target, "KINORA"), InstallPath.Resolve(Target).Path);
        File.WriteAllText(Path.Combine(Target, "KINORA"), "plik zamiast folderu");
        Assert.Equal(PathError.Taken, InstallPath.Resolve(Target).Error);
        File.Delete(Path.Combine(Target, "KINORA"));
        File.Delete(Path.Combine(Target, "obcy.txt"));
        Install(V1);
        Assert.Equal(Target, InstallPath.Resolve(Target).Path);
    }
}
