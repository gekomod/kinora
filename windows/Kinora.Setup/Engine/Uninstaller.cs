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
            var list = FileList.Read(dir);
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
            if (list != null)
            {
                foreach (var name in list.Files) Delete(Path.Combine(dir, name.Replace('/', '\\')));
                Installer.RemoveEmpty(dir, list.Files);
                // Gdy coś zostało, lista jest potrzebna do ponownej próby.
                if (!clean) return false;
                Delete(Path.Combine(dir, Installer.ListFile));
                if (!Directory.EnumerateFileSystemEntries(dir).Any()) Delete(dir);
            }
            system.RemoveShortcut(Shortcut.Desktop);
            system.RemoveShortcut(Shortcut.StartMenu);
            system.Unregister();
            if (removeSettings && Directory.Exists(system.SettingsDir))
            {
                foreach (var name in Settings) Delete(Path.Combine(system.SettingsDir, name));
                if (!Directory.EnumerateFileSystemEntries(system.SettingsDir).Any()) Delete(system.SettingsDir);
            }
            return clean;
        }
    }
}
