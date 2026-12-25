using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Kinora.Setup.Engine
{
    public class InstallOptions
    {
        public string Dir = "";
        public string Version = "";
        /// <summary>null: zostaw skróty tak, jak są (aktualizacja).</summary>
        public bool? DesktopShortcut, StartShortcut;
    }

    /// <summary>To, co instalator zmienia poza swoim folderem.</summary>
    public interface ISystem
    {
        long FreeSpace(string dir);
        void Register(string dir, string version, long size);
        void Unregister();
        /// <summary>Folder zarejestrowanej instalacji, jeśli nadal w nim jest.</summary>
        string? InstalledDir { get; }
        bool HasShortcut(Shortcut kind);
        void AddShortcut(Shortcut kind, string dir);
        void RemoveShortcut(Shortcut kind);
        /// <summary>Folder z ustawieniami użytkownika.</summary>
        string SettingsDir { get; }
    }

    public enum Shortcut { Desktop, StartMenu }
    public class NoSpaceException : IOException { public NoSpaceException() : base("Za mało miejsca") { } }

    /// <summary>
    /// Pliki najpierw trafiają do folderu obok celu, potem następuje podmiana.
    /// Każdy krok zapisuje, jak go cofnąć, więc błąd i anulowanie przywracają poprzedni stan.
    /// </summary>
    public static class Installer
    {
        public const string ListFile = "install.json";

        public static void Run(InstallOptions options, Payload payload, ISystem system, IProgress<double>? progress, CancellationToken cancel, Action<string>? copying = null)
        {
            var dir = options.Dir;
            // Zapas na katalogi i zaokrąglenie do klastrów.
            if (system.FreeSpace(dir) < payload.Size + 20_000_000) throw new NoSpaceException();
            var id = Guid.NewGuid().ToString("N");
            string fresh = dir + ".new-" + id, backup = dir + ".old-" + id;
            var undo = new Stack<Action>();
            var done = false;
            // Poprzednia instalacja w innym folderze: usuwamy ją dopiero po udanej nowej.
            var moved = system.InstalledDir is string old && !Uninstaller.Same(old, dir) ? old : null;
            try
            {
                CreateDirectories(Path.GetDirectoryName(dir)!, undo);
                Directory.CreateDirectory(fresh);
                payload.Extract(fresh, p => progress?.Report(p * .9), cancel, copying);

                var before = FileList.Read(dir);
                var next = new FileList { Version = options.Version, Files = payload.Files };
                CreateDirectories(dir, undo);
                CreateDirectories(backup, undo);
                var listPath = Path.Combine(dir, ListFile);
                var oldList = File.Exists(listPath) ? File.ReadAllBytes(listPath) : null;
                undo.Push(() => { if (oldList != null) File.WriteAllBytes(listPath, oldList); else File.Delete(listPath); });
                // Lista wspólna dla obu wersji: po nagłym wyłączeniu komputera folder nadal jest nasz.
                new FileList { Version = options.Version, Files = next.Files.Union(before?.Files ?? new List<string>(), StringComparer.OrdinalIgnoreCase).ToList() }.Write(dir);

                foreach (var name in (before?.Files ?? new List<string>()).Union(next.Files, StringComparer.OrdinalIgnoreCase))
                {
                    cancel.ThrowIfCancellationRequested();
                    var file = Local(dir, name);
                    if (File.Exists(file)) Move(file, Local(backup, name), undo);
                }
                for (var i = 0; i < next.Files.Count; i++)
                {
                    cancel.ThrowIfCancellationRequested();
                    Move(Local(fresh, next.Files[i]), Local(dir, next.Files[i]), undo);
                    progress?.Report(.9 + .08 * (i + 1) / next.Files.Count);
                }

                foreach (var (kind, wanted) in new[] { (Shortcut.Desktop, options.DesktopShortcut), (Shortcut.StartMenu, options.StartShortcut) })
                {
                    if (wanted == null || !wanted.Value && !system.HasShortcut(kind)) continue;
                    var had = system.HasShortcut(kind);
                    undo.Push(() => { if (had) system.AddShortcut(kind, moved ?? dir); else system.RemoveShortcut(kind); });
                    if (wanted.Value) system.AddShortcut(kind, dir); else system.RemoveShortcut(kind);
                }
                next.Write(dir);
                // Wpis w systemie jest ostatni: gdy się nie uda, wszystko wraca.
                var (lastDir, last) = moved != null ? (moved, FileList.Read(moved)) : (dir, before);
                undo.Push(() => { if (last == null) system.Unregister(); else system.Register(lastDir, last.Version, last.Files.Sum(f => Math.Max(Length(Local(backup, f)), Length(Local(lastDir, f))))); });
                system.Register(dir, options.Version, payload.Size);
                undo.Clear();
                done = true;
                RemoveEmpty(dir, before?.Files ?? new List<string>());
                if (moved != null) Try(() => Uninstaller.RemoveFiles(moved));
                progress?.Report(1);
            }
            catch
            {
                // Jeden nieudany krok nie może zatrzymać pozostałych.
                while (undo.Count > 0) Try(undo.Pop());
                throw;
            }
            finally
            {
                Try(() => DeleteFolder(fresh));
                Try(() => { if (undo.Count == 0 && NothingLeft(backup, dir)) DeleteFolder(backup); });
                RemoveStale(dir, id, done);
            }
        }

        static string Local(string dir, string name) => Path.Combine(dir, name.Replace('/', '\\'));
        static long Length(string file) => File.Exists(file) ? new FileInfo(file).Length : 0;

        static void Try(Action action)
        {
            try { action(); }
            catch (Exception) { }
        }

        /// <summary>Kopia, której nie udało się w całości przywrócić, zostaje na dysku.</summary>
        static bool NothingLeft(string backup, string dir) => Directory.Exists(backup)
            && Directory.GetFiles(backup, "*", SearchOption.AllDirectories).All(f => File.Exists(dir + f.Substring(backup.Length)) || FileList.Read(dir) is FileList now && !now.Files.Contains(f.Substring(backup.Length + 1).Replace('\\', '/')));

        static void CreateDirectories(string dir, Stack<Action> undo)
        {
            if (Directory.Exists(dir)) return;
            var parent = Path.GetDirectoryName(dir);
            if (parent != null) CreateDirectories(parent, undo);
            Directory.CreateDirectory(dir);
            undo.Push(() => { if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); });
        }

        static void Move(string from, string to, Stack<Action> undo)
        {
            CreateDirectories(Path.GetDirectoryName(to)!, undo);
            Retry(() => File.Move(from, to), DateTime.UtcNow.AddSeconds(2));
            undo.Push(() => Retry(() => File.Move(to, from), DateTime.UtcNow.AddSeconds(2)));
        }

        /// <summary>Antywirus potrafi na chwilę przytrzymać plik, więc próbujemy do podanej chwili.</summary>
        internal static void Retry(Action action, DateTime until)
        {
            while (true)
            {
                try { action(); return; }
                catch (Exception e) when (DateTime.UtcNow < until && !(e is DirectoryNotFoundException) && (e is IOException || e is UnauthorizedAccessException)) { Thread.Sleep(200); }
            }
        }

        static void DeleteFolder(string dir) => Retry(() => { if (Directory.Exists(dir)) Directory.Delete(dir, true); }, DateTime.UtcNow.AddSeconds(10));

        /// <summary>Usuwa puste foldery, w których były nasze pliki.</summary>
        internal static void RemoveEmpty(string root, IEnumerable<string> files)
        {
            var dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in files)
                for (var d = Path.GetDirectoryName(Local(root, file)); d != null && d.Length > root.Length; d = Path.GetDirectoryName(d)) dirs.Add(d);
            foreach (var d in dirs.OrderByDescending(d => d.Length))
                Try(() => { if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); });
        }

        /// <summary>Resztki po instalacji przerwanej wyłączeniem komputera.</summary>
        static void RemoveStale(string dir, string id, bool done)
        {
            var parent = Path.GetDirectoryName(dir)!;
            if (!Directory.Exists(parent)) return;
            Try(() =>
            {
                foreach (var d in Directory.GetDirectories(parent, Path.GetFileName(dir) + ".*"))
                    if (!d.EndsWith(id) && Regex.IsMatch(d, done ? @"\.(new|old)-[0-9a-f]{32}$" : @"\.new-[0-9a-f]{32}$")) Try(() => Directory.Delete(d, true));
            });
        }
    }
}
