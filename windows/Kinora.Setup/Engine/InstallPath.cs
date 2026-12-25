using System;
using System.IO;
using System.Linq;

namespace Kinora.Setup.Engine
{
    public enum PathError { None, Empty, NotFull, Drive, Invalid, Taken }

    public class PathResult
    {
        public string? Path;
        public PathError Error;
    }

    public static class InstallPath
    {
        const string Name = "KINORA";

        /// <summary>Folder, do którego naprawdę trafią pliki. Obcy folder z zawartością dostaje podfolder.</summary>
        public static PathResult Resolve(string chosen)
        {
            var path = chosen.Trim().Trim('"').Trim().Replace('/', '\\');
            if (path == "") return Fail(PathError.Empty);
            if (path.Length < 3 || !(path[0] >= 'A' && path[0] <= 'Z' || path[0] >= 'a' && path[0] <= 'z') || path[1] != ':' || path[2] != '\\') return Fail(PathError.NotFull);
            if (path.IndexOfAny(new[] { '|', '<', '>', '"', '*', '?' }) >= 0 || path.Any(c => c < ' ') || path.IndexOf(':', 2) >= 0) return Fail(PathError.Invalid);
            if (!Directory.Exists(path.Substring(0, 3))) return Fail(PathError.Drive);
            try
            {
                path = Path.GetFullPath(path);
                path = path.Length > 3 ? path.TrimEnd('\\') : Path.Combine(path, Name);
                if (File.Exists(path)) return Fail(PathError.Taken);
                if (Foreign(path)) path = Path.Combine(path, Name);
                if (File.Exists(path) || Foreign(path)) return Fail(PathError.Taken);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException) { return Fail(PathError.Invalid); }
            return new PathResult { Path = path };
        }

        static PathResult Fail(PathError error) => new PathResult { Error = error };
        static bool Foreign(string dir) => Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any() && FileList.Read(dir) == null;
    }
}
