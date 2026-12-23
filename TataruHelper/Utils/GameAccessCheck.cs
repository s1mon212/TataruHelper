using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FFXIVTataruHelper.Utils
{
    /// <summary>
    /// Custom build: whether the game that is already running can be read
    /// without administrator rights, so Tataru need not ask for them.
    ///
    /// Asks for the same access Sharlayan asks for first: read memory and
    /// query information. Full access is refused even to a game that is not
    /// elevated, so asking for it here always failed. If this read access
    /// opens, Tataru can read the game and the administrator prompt is
    /// skipped. With no game running yet, or a game started as administrator,
    /// it asks as before.
    /// </summary>
    internal static class GameAccessCheck
    {
        // PROCESS_VM_READ | PROCESS_QUERY_INFORMATION, as Sharlayan's MemoryHandler.
        private const uint ProcessReadAccess = 0x0010 | 0x0400;

        private static readonly string[] GameProcessNames = { "ffxiv_dx11" };

        public static bool RunningGameIsOpenWithoutElevation()
        {
            try
            {
                foreach (var name in GameProcessNames)
                {
                    var processes = Process.GetProcessesByName(name);
                    try
                    {
                        foreach (var process in processes)
                        {
                            var handle = OpenProcess(ProcessReadAccess, false, process.Id);
                            if (handle != IntPtr.Zero)
                            {
                                CloseHandle(handle);
                                return true;
                            }
                        }
                    }
                    finally
                    {
                        foreach (var process in processes)
                        {
                            process.Dispose();
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Anything unexpected: ask for administrator, as before.
            }

            return false;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
