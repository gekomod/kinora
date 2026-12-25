using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace Kinora.Setup.Engine
{
    /// <summary>install.json: znak, że folder jest nasz, i lista plików do usunięcia.</summary>
    [DataContract]
    public class FileList
    {
        [DataMember(Name = "product")] public string Product = "KINORA";
        [DataMember(Name = "version")] public string Version = "";
        [DataMember(Name = "files")] public List<string> Files = new List<string>();

        public static FileList? Read(string dir)
        {
            try
            {
                using (var file = File.OpenRead(Path.Combine(dir, Installer.ListFile)))
                {
                    var list = new DataContractJsonSerializer(typeof(FileList)).ReadObject(file) as FileList;
                    if (list?.Product != "KINORA" || list.Files == null) return null;
                    list.Files = list.Files.Where(IsSafe).ToList();
                    return list;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is SerializationException) { return null; }
        }

        public void Write(string dir)
        {
            using (var file = File.Create(Path.Combine(dir, Installer.ListFile))) new DataContractJsonSerializer(typeof(FileList)).WriteObject(file, this);
        }

        /// <summary>Tylko zwykłe ścieżki względne, bez wychodzenia z folderu.</summary>
        public static bool IsSafe(string name) =>
            !string.IsNullOrWhiteSpace(name) && name.IndexOfAny(new[] { ':', '*', '?', '|', '<', '>', '"' }) < 0
            && name.Split('/', '\\').All(part => part != "" && part.Trim(' ', '.') != "" && part == part.TrimEnd(' ', '.'));
    }
}
