using System;
using System.Runtime.InteropServices;

namespace FFXIVTataruHelper.WinUtils
{
    /// <summary>
    /// Custom build: fits the game's borderless window to its screen when it
    /// starts out shifted or oversized.
    ///
    /// With XivAlexander loaded, the game in "borderless windowed" mode can
    /// come up full-screen sized but placed where a smaller, centred window
    /// would be (seen 23 Dec 2026: 1920x1080 at 304,128), or at the size of a
    /// framed 1920x1080 window (seen 24 Dec 2026: 1936x1100 at -8,-31), with
    /// FFXIV.cfg already saying 0,0 1920x1080. Only a window with no title bar
    /// or frame, within a framed window's border of its screen's size, that is
    /// not exactly the screen, is touched: it is set to the screen's corner and
    /// size. A normal window, a borderless window already in place, or a
    /// borderless window of a clearly different size is left alone.
    /// </summary>
    internal static class GameWindowSnap
    {
        private const int GwlStyle = -16;
        private const long WsCaption = 0x00C00000L;
        private const long WsThickFrame = 0x00040000L;
        private const uint MonitorDefaultToNearest = 2;
                private const uint SwpNoZOrder = 0x0004;
        private const uint SwpNoActivate = 0x0010;
        private const uint SwpFrameChanged = 0x0020;

        /// <summary>Most a framed window's border adds to the screen's size.</summary>
        private const int FrameAllowance = 64;

        private static DateTime _lastCheck = DateTime.MinValue;

        /// <summary>
        /// Checks the game window at most once a second and moves it into
        /// place when it is the shifted borderless window. Never throws.
        /// </summary>
        public static void FixIfShifted(IntPtr window)
        {
            var now = DateTime.UtcNow;
            if (window == IntPtr.Zero || now - _lastCheck < TimeSpan.FromSeconds(1))
            {
                return;
            }

            _lastCheck = now;
            try
            {
                if (IsIconic(window) || !GetWindowRect(window, out var rect))
                {
                    return;
                }

                var monitor = MonitorFromWindow(window, MonitorDefaultToNearest);
                var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
                if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info))
                {
                    return;
                }

                var style = GetWindowLongPtr(window, GwlStyle).ToInt64();
                if (!NeedsMove(style, rect, info.Monitor))
                {
                    return;
                }

                SetWindowPos(window, IntPtr.Zero, info.Monitor.Left, info.Monitor.Top,
                    info.Monitor.Right - info.Monitor.Left, info.Monitor.Bottom - info.Monitor.Top,
                    SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
            }
            catch (Exception)
            {
                // A window that went away or that Tataru may not touch: leave it.
            }
        }

        /// <summary>
        /// True for a window with no title bar or frame, at its screen's size or
        /// up to a framed window's border larger, that is not exactly its screen.
        /// </summary>
        internal static bool NeedsMove(long style, Rect window, Rect screen)
        {
            var borderless = (style & WsCaption) != WsCaption && (style & WsThickFrame) == 0;
            var width = window.Right - window.Left;
            var height = window.Bottom - window.Top;
            var screenWidth = screen.Right - screen.Left;
            var screenHeight = screen.Bottom - screen.Top;
            var nearScreenSize = width >= screenWidth && width <= screenWidth + FrameAllowance &&
                                 height >= screenHeight && height <= screenHeight + FrameAllowance;
            var exact = window.Left == screen.Left && window.Top == screen.Top &&
                        width == screenWidth && height == screenHeight;
            return borderless && nearScreenSize && !exact;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public Rect(int left, int top, int right, int bottom)
            {
                Left = left;
                Top = top;
                Right = right;
                Bottom = bottom;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public Rect Monitor;
            public Rect Work;
            public uint Flags;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    }
}
