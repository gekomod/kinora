using System;
using System.Diagnostics;
using System.Threading;

namespace Kinora.Setup.Engine
{
    public static class RunningApps
    {
        /// <summary>Zamek widać tylko w sesji tego samego użytkownika, procesy we wszystkich.</summary>
        public static bool Any(string mutexName)
        {
            try { if (Mutex.TryOpenExisting(mutexName, out var mutex)) { mutex.Dispose(); return true; } }
            catch (UnauthorizedAccessException) { return true; }
            var processes = Process.GetProcessesByName("KINORA");
            foreach (var p in processes) p.Dispose();
            return processes.Length > 0;
        }
    }
}
