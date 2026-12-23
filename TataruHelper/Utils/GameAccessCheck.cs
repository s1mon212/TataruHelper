using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FFXIVTataruHelper.Utils
{
    /// <summary>
    /// Custom build: whether the game that is already running can be read
    /// without administrator rights, so Tataru need not ask for them.
    ///
    /// A game started normally (by Steam or a launcher, not "as
    /// administrator") belongs to the same user at the same level, and Windows
    /// lets that user's other programs open it fully. Only then is the
    /// administrator prompt skipped. With no game running yet, or a game Tataru
    /// cannot open (one started as administrator), it asks as before.
    /// </summary>
    internal static class GameAccessCheck
    {
        private const uint ProcessAllAccess = 0x001FFFFF;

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
                            var handle = OpenProcess(ProcessAllAccess, false, process.Id);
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
