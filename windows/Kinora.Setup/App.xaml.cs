using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Kinora.Setup.Engine;

namespace Kinora.Setup
{
    /// <summary>
    /// /update – aktualizacja bez pytań, /uninstall – odinstalowanie, /silent – bez okien, /dir=ścieżka – folder.
    /// Kod wyjścia: 0 dobrze, 1 błąd, 2 KINORA działa, 3 drugi instalator działa.
    /// </summary>
    public partial class App : Application
    {
        public static string Version => Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        public static Stream? PayloadStream => Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip");
        static Mutex? single;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            bool Has(string name) => e.Args.Contains(name, StringComparer.OrdinalIgnoreCase);
            string? Value(string name) => e.Args.FirstOrDefault(a => a.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))?.Substring(name.Length + 1).Trim('"');
            bool silent = Has("/silent"), hasPayload;
            using (var stream = PayloadStream) hasPayload = stream != null;
            var remove = Has("/uninstall") || !hasPayload;
#if DEBUG
            if (Value("/shot") is string shots) { SetupWindow.Shots(shots); Shutdown(); return; }
#endif
            var dir = Value("/dir");
            if (remove && dir == null)
            {
                Shutdown(RunFromTemp(silent) ? 0 : 1);
                return;
            }
            single = new Mutex(true, "KINORA.Setup", out var first);
            if (!first) { Shutdown(3); return; }

            if (silent) { Silent(remove, dir); return; }
            var window = new SetupWindow(remove, Has("/update"), dir);
            MainWindow = window;
            window.Closed += (_, __) => Shutdown(window.ExitCode);
            window.Show();
        }

        async void Silent(bool remove, string? dir)
        {
            var code = await Task.Run(() =>
            {
                for (var i = 0; WindowsSystem.AppRunning; i++) { if (i == 60) return 2; Thread.Sleep(500); }
                try
                {
                    var system = new WindowsSystem();
                    if (remove) return Uninstaller.Run(dir!, false, system) ? 0 : 1;
                    var installed = WindowsSystem.InstalledDir;
                    var target = InstallPath.Resolve(dir ?? installed ?? DefaultDir);
                    if (target.Path == null) return 1;
                    bool? shortcuts = installed == target.Path ? (bool?)null : true;
                    using (var payload = new Payload(PayloadStream!))
                        Installer.Run(new InstallOptions { Dir = target.Path, Version = Version, DesktopShortcut = shortcuts, StartShortcut = shortcuts }, payload, system, null, CancellationToken.None);
                    return 0;
                }
                catch (Exception e) { Console.Error.WriteLine(e.GetType().Name); return 1; }
            });
            if (remove) RemoveTempCopy();
            Shutdown(code);
        }

        public static string DefaultDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "KINORA");
        static string Self => Assembly.GetExecutingAssembly().Location;

        /// <summary>Program nie usunie własnego pliku, więc odinstalowanie działa z kopii w folderze tymczasowym.</summary>
        static bool RunFromTemp(bool silent)
        {
            var dir = Path.GetDirectoryName(Self)!;
            if (FileList.Read(dir) == null) dir = WindowsSystem.InstalledDir ?? "";
            if (dir == "") { if (!silent) MessageBox.Show(Texts.NotInstalled, "KINORA"); return false; }
            var temp = Path.Combine(Path.GetTempPath(), "KINORA-uninstall-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            var copy = Path.Combine(temp, "Uninstall.exe");
            File.Copy(Path.Combine(dir, "Uninstall.exe") is string own && File.Exists(own) ? own : Self, copy);
            Process.Start(new ProcessStartInfo(copy, "/uninstall /dir=\"" + dir + "\"" + (silent ? " /silent" : "")) { UseShellExecute = false, WorkingDirectory = temp });
            return true;
        }

        public static void RemoveTempCopy()
        {
            var temp = Path.GetDirectoryName(Self)!;
            if (!Path.GetFileName(temp).StartsWith("KINORA-uninstall-", StringComparison.Ordinal)) return;
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c for /l %i in (1,1,10) do if exist \"" + temp + "\" (ping -n 2 127.0.0.1 >nul & rd /s /q \"" + temp + "\")") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory });
        }

        /// <summary>Przez Eksplorator, żeby KINORA nie dostała uprawnień administratora.</summary>
        public static void Launch(string dir) =>
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + Path.Combine(dir, "KINORA.exe") + "\"") { UseShellExecute = false });
    }
}
