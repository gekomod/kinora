using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Kinora.Setup.Engine;
using Microsoft.Win32;

namespace Kinora.Setup
{
    /// <summary>Rejestr, skróty i dyski prawdziwego systemu.</summary>
    class WindowsSystem : ISystem
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\KINORA";

        public string SettingsDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KINORA");

        public static string? InstalledDir
        {
            get
            {
                using (var key = Registry.LocalMachine.OpenSubKey(Key))
                    return key?.GetValue("InstallLocation") is string dir && FileList.Read(dir) != null ? dir : null;
            }
        }

        /// <summary>Aplikacja trzyma nazwany zamek przez cały czas działania.</summary>
        public static bool AppRunning
        {
            get
            {
                try { if (!Mutex.TryOpenExisting("KINORA.App", out var mutex)) return false; mutex.Dispose(); return true; }
                catch (UnauthorizedAccessException) { return true; }
            }
        }

        public long FreeSpace(string dir) => new DriveInfo(Path.GetPathRoot(dir)).AvailableFreeSpace;

        public void Register(string dir, string version, long size)
        {
            using (var key = Registry.LocalMachine.CreateSubKey(Key))
            {
                var uninstall = "\"" + Path.Combine(dir, "Uninstall.exe") + "\"";
                key.SetValue("DisplayName", "KINORA");
                key.SetValue("DisplayVersion", version);
                key.SetValue("Publisher", "KINORA");
                key.SetValue("DisplayIcon", Path.Combine(dir, "KINORA.exe"));
                key.SetValue("InstallLocation", dir);
                key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
                key.SetValue("UninstallString", uninstall);
                key.SetValue("QuietUninstallString", uninstall + " /silent");
                key.SetValue("EstimatedSize", (int)(size / 1024), RegistryValueKind.DWord);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        public void Unregister() => Registry.LocalMachine.DeleteSubKeyTree(Key, false);

        static string LinkFile(Shortcut kind) => Path.Combine(Environment.GetFolderPath(kind == Shortcut.Desktop ? Environment.SpecialFolder.CommonDesktopDirectory : Environment.SpecialFolder.CommonPrograms), "KINORA.lnk");
        public bool HasShortcut(Shortcut kind) => File.Exists(LinkFile(kind));
        public void RemoveShortcut(Shortcut kind) => File.Delete(LinkFile(kind));

        public void AddShortcut(Shortcut kind, string dir)
        {
            var link = (IShellLink)new ShellLink();
            try
            {
                link.SetPath(Path.Combine(dir, "KINORA.exe"));
                link.SetWorkingDirectory(dir);
                link.SetDescription("KINORA – Premium Cinema");
                ((IPersistFile)link).Save(LinkFile(kind), true);
            }
            finally { Marshal.ReleaseComObject(link); }
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }

        // Kolejność metod musi zgadzać się z definicją COM.
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLink
        {
            void GetPath(IntPtr file, int max, IntPtr data, uint flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription(IntPtr text, int max);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory(IntPtr dir, int max);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
            void GetArguments(IntPtr args, int max);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int show);
            void SetShowCmd(int show);
            void GetIconLocation(IntPtr path, int max, out int icon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int icon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr window, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("0000010b-0000-0000-C000-000000000046")]
        interface IPersistFile
        {
            void GetClassID(out Guid id);
            [PreserveSig] int IsDirty();
            void Load([MarshalAs(UnmanagedType.LPWStr)] string file, uint mode);
            void Save([MarshalAs(UnmanagedType.LPWStr)] string file, [MarshalAs(UnmanagedType.Bool)] bool remember);
        }
    }
}
