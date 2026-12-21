using System;
using System.Collections.Generic;
using System.Text;

namespace SuperHotKey
{
    // While it exists, the current thread works in physical pixels on every monitor, whatever
    // each monitor's scaling. (SuperHotKey itself is "system DPI aware": without this, positions
    // on your 100% Monitor 2 would be scaled to suit the 150% Monitor 1.)
    //   using (new DpiScope()) { ... }
    internal sealed class DpiScope : IDisposable
    {
        private readonly IntPtr previous;

        public DpiScope()
        {
            previous = Native.SetThreadDpiAwarenessContext(Native.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        }

        public void Dispose()
        {
            if (previous != IntPtr.Zero) Native.SetThreadDpiAwarenessContext(previous);
        }
    }

    internal sealed class Display
    {
        public IntPtr Handle;
        public Native.RECT Bounds;   // whole screen, physical pixels
        public Native.RECT Work;     // without the taskbar
        public bool Primary;
        public int Number;           // 1, 2, ... from left to right

        public int Width { get { return Bounds.Right - Bounds.Left; } }
        public int Height { get { return Bounds.Bottom - Bounds.Top; } }
    }

    internal static class Displays
    {
        // All monitors, left to right (then top to bottom). Call inside a DpiScope.
        public static List<Display> All()
        {
            List<Display> list = new List<Display>();
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr hMon, IntPtr hdc, ref Native.RECT r, IntPtr data)
            {
                Native.MONITORINFO mi = new Native.MONITORINFO();
                mi.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MONITORINFO));
                if (Native.GetMonitorInfo(hMon, ref mi))
                {
                    Display m = new Display();
                    m.Handle = hMon;
                    m.Bounds = mi.rcMonitor;
                    m.Work = mi.rcWork;
                    m.Primary = (mi.dwFlags & 1) != 0;
                    list.Add(m);
                }
                return true;
            }, IntPtr.Zero);
            list.Sort(delegate(Display a, Display b)
            {
                int c = a.Bounds.Left.CompareTo(b.Bounds.Left);
                return c != 0 ? c : a.Bounds.Top.CompareTo(b.Bounds.Top);
            });
            for (int i = 0; i < list.Count; i++) list[i].Number = i + 1;
            return list;
        }

        public static Display Find(List<Display> all, IntPtr handle)
        {
            foreach (Display m in all)
            {
                if (m.Handle == handle) return m;
            }
            return all.Count > 0 ? all[0] : null;
        }

        // The monitor after this one (wrapping round): with two monitors, simply "the other one".
        public static Display Next(List<Display> all, Display m)
        {
            int i = all.IndexOf(m);
            return all[(i + 1) % all.Count];
        }

        public static Display AtCursor(List<Display> all)
        {
            Native.POINT p;
            Native.GetCursorPos(out p);
            return Find(all, Native.MonitorFromPoint(p, Native.MONITOR_DEFAULTTONEAREST));
        }

        public static Display OfWindow(List<Display> all, IntPtr hwnd)
        {
            if (Native.IsIconic(hwnd))
            {
                // A minimised window belongs to the monitor it will come back on.
                Native.WINDOWPLACEMENT wp = new Native.WINDOWPLACEMENT();
                wp.length = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.WINDOWPLACEMENT));
                if (Native.GetWindowPlacement(hwnd, ref wp))
                    return Find(all, Native.MonitorFromRect(ref wp.rcNormalPosition, Native.MONITOR_DEFAULTTONEAREST));
            }
            return Find(all, Native.MonitorFromWindow(hwnd, Native.MONITOR_DEFAULTTONEAREST));
        }
    }

    internal static class ProcessNames
    {
        // "chrome" for chrome.exe; lower case; null if the process can't be looked at.
        // Fast (no process list), so it's safe to call from the keyboard hook.
        public static string Of(uint pid)
        {
            IntPtr h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                StringBuilder sb = new StringBuilder(1024);
                int size = sb.Capacity;
                if (!Native.QueryFullProcessImageName(h, 0, sb, ref size)) return null;
                return System.IO.Path.GetFileNameWithoutExtension(sb.ToString()).ToLowerInvariant();
            }
            finally
            {
                Native.CloseHandle(h);
            }
        }

        public static string OfWindow(IntPtr hwnd)
        {
            uint pid;
            Native.GetWindowThreadProcessId(hwnd, out pid);
            return Of(pid);
        }
    }
}
