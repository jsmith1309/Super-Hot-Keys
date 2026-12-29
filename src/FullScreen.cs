using System;
using System.Collections.Generic;
using System.Text;

namespace SuperHotKey
{
    // Finds the monitors that show a game or a video full screen, also when you're working on the
    // other monitor. Call inside a DpiScope.
    internal static class FullScreen
    {
        // Monitor handle -> the program that's full screen there.
        public static Dictionary<IntPtr, string> Find(List<Display> all)
        {
            List<IntPtr> windows = new List<IntPtr>(); // front first
            Native.EnumWindows(delegate(IntPtr hwnd, IntPtr lParam) { windows.Add(hwnd); return true; }, IntPtr.Zero);
            return Find(all, windows);
        }

        internal static Dictionary<IntPtr, string> Find(List<Display> all, List<IntPtr> windows)
        {
            Dictionary<IntPtr, string> found = new Dictionary<IntPtr, string>();
            List<Display> undecided = new List<Display>(all);
            foreach (IntPtr hwnd in windows)
            {
                if (undecided.Count == 0) break;
                if (!Counts(hwnd)) continue;
                Native.RECT r;
                if (Native.DwmGetWindowRect(hwnd, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out r, 16) != 0) Native.GetWindowRect(hwnd, out r);
                for (int i = undecided.Count - 1; i >= 0; i--)
                {
                    Display d = undecided[i];
                    if (Covers(r, d.Bounds))
                    {
                        if (IsFullScreen(hwnd)) found[d.Handle] = ProcessNames.OfWindow(hwnd) ?? "?";
                        undecided.RemoveAt(i);
                    }
                    // A small window (a chat, a clock) can be in front of a video. A big one hides it.
                    else if (WindowTools.Overlap(r, d.Bounds) * 2 > (long)d.Width * d.Height) undecided.RemoveAt(i);
                }
            }
            return found;
        }

        public static bool Is(IntPtr hwnd, Display d)
        {
            Native.RECT r;
            if (Native.DwmGetWindowRect(hwnd, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out r, 16) != 0) Native.GetWindowRect(hwnd, out r);
            return Covers(r, d.Bounds) && IsFullScreen(hwnd);
        }

        // 2 pixels: rounding, for programs that Windows scales.
        internal static bool Covers(Native.RECT window, Native.RECT monitor)
        {
            return window.Left <= monitor.Left + 2 && window.Top <= monitor.Top + 2
                && window.Right >= monitor.Right - 2 && window.Bottom >= monitor.Bottom - 2;
        }

        // Not the desktop, our own dimming and break screens, or invisible helper and overlay windows.
        private static bool Counts(IntPtr hwnd)
        {
            if (!Native.IsWindowVisible(hwnd) || Native.IsIconic(hwnd) || Native.GetWindowTextLength(hwnd) == 0) return false;
            if ((Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE) & (Native.WS_EX_TOOLWINDOW | Native.WS_EX_TRANSPARENT)) != 0) return false;
            int cloaked;
            if (Native.DwmGetWindowAttribute(hwnd, Native.DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0) return false;
            uint pid;
            Native.GetWindowThreadProcessId(hwnd, out pid);
            return pid != OwnPid && !WindowTools.IsShellWindow(hwnd);
        }

        private static readonly uint OwnPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

        // For a window that covers its monitor.
        private static bool IsFullScreen(IntPtr hwnd)
        {
            // Browsers, players and games drop their title bar and border. (They can still count as maximised.)
            long style = Native.GetWindowLong(hwnd, Native.GWL_STYLE);
            if ((style & Native.WS_CAPTION) != Native.WS_CAPTION && (style & Native.WS_THICKFRAME) == 0) return true;
            // An ordinary maximised window, with the taskbar hidden or on another monitor.
            if (Native.IsZoomed(hwnd)) return false;
            // Store apps and some older games keep them.
            StringBuilder name = new StringBuilder(64);
            Native.GetClassName(hwnd, name, name.Capacity);
            if (name.ToString() == "ApplicationFrameWindow") return true;
            int state;
            return hwnd == Native.GetForegroundWindow() && Native.SHQueryUserNotificationState(out state) == 0
                && (state == Native.QUNS_BUSY || state == Native.QUNS_RUNNING_D3D_FULL_SCREEN);
        }
    }
}
