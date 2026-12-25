using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;

namespace Kinora.Setup.Engine
{
    /// <summary>Pliki aplikacji spakowane w instalatorze.</summary>
    public sealed class Payload : IDisposable
    {
        readonly ZipArchive zip;
        public Payload(Stream stream) => zip = new ZipArchive(stream, ZipArchiveMode.Read);
        public void Dispose() => zip.Dispose();

        IEnumerable<ZipArchiveEntry> Entries => zip.Entries.Where(e => !e.FullName.EndsWith("/") && !e.FullName.EndsWith("\\"));
        public long Size => Entries.Sum(e => e.Length);
        public List<string> Files => Entries.Select(e => e.FullName.Replace('\\', '/')).ToList();

        public void Extract(string dir, Action<double> progress, CancellationToken cancel, Action<string>? copying = null)
        {
            var bad = Files.FirstOrDefault(f => !FileList.IsSafe(f));
            if (bad != null) throw new InvalidDataException("Niedozwolona ścieżka w pakiecie");
            long done = 0, all = Math.Max(1, Size);
            var buffer = new byte[256 * 1024];
            foreach (var entry in Entries)
            {
                var file = Path.Combine(dir, entry.FullName.Replace('/', '\\'));
                copying?.Invoke(entry.FullName.Replace((char)92, (char)47));
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                using (var from = entry.Open())
                using (var to = new FileStream(file, FileMode.CreateNew))
                {
                    int read;
                    while ((read = from.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        cancel.ThrowIfCancellationRequested();
                        to.Write(buffer, 0, read);
                        progress((done += read) / (double)all);
                    }
                }
            }
            cancel.ThrowIfCancellationRequested();
        }
    }
}
