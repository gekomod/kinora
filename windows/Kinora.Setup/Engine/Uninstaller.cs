using System;
using System.IO;
using System.Linq;

namespace Kinora.Setup.Engine
{
    public static class Uninstaller
    {
        /// <summary>Tylko to, co zapisuje aplikacja. Pobrane filmy mogą leżeć w tym samym folderze.</summary>
        static readonly string[] Settings = { "settings.json", "profiles.json", "downloads.json", "errors.log", "cache", "images", "shaders", "webview", "update" };

        /// <returns>false: nie wszystkie pliki udało się usunąć.</returns>
        public static bool Run(string dir, bool removeSettings, ISystem system)
        {
            var installed = system.InstalledDir;
            if (!RemoveFiles(dir)) return false;
            var clean = true;
            void Delete(string path)
            {
                try
                {
                    if (File.Exists(path)) File.Delete(path);
                    else if (Directory.Exists(path)) Directory.Delete(path, true);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { clean = false; }
            }
            // Wpis i skróty mogą już należeć do instalacji w innym folderze.
            if (installed == null || Same(installed, dir))
            {
                system.RemoveShortcut(Shortcut.Desktop);
                system.RemoveShortcut(Shortcut.StartMenu);
                system.Unregister();
            }
            if (removeSettings && Directory.Exists(system.SettingsDir))
            {
                foreach (var name in Settings) Delete(Path.Combine(system.SettingsDir, name));
                if (!Directory.EnumerateFileSystemEntries(system.SettingsDir).Any()) Delete(system.SettingsDir);
            }
            return clean;
        }

        internal static bool Same(string a, string b) => string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        /// <summary>Usuwa pliki z listy. Lista i Uninstall.exe zostają, dopóki jest coś do usunięcia, żeby dało się spróbować ponownie.</summary>
        internal static bool RemoveFiles(string dir)
        {
            if (!(FileList.Read(dir) is FileList list)) return true;
            const string self = "Uninstall.exe";
            // Wspólny czas na wszystkie pliki, żeby zajęty folder nie wstrzymał okna na minuty.
            var until = DateTime.UtcNow.AddSeconds(5);
            bool Delete(string name)
            {
                try { Installer.Retry(() => File.Delete(Path.Combine(dir, name.Replace('/', '\\'))), until); return true; }
                catch (DirectoryNotFoundException) { return true; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
            }
            var left = list.Files.Where(f => !f.Equals(self, StringComparison.OrdinalIgnoreCase)).Count(f => !Delete(f));
            Installer.RemoveEmpty(dir, list.Files);
            if (left > 0 || !Delete(self) || !Delete(Installer.ListFile)) return false;
            try { if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            return true;
        }
    }
}
