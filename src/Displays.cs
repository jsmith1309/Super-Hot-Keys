using System;
using System.Collections.Generic;
using System.Text;

namespace SuperHotKey
{
    // While it exists, the current thread works in physical pixels on every monitor, whatever
    // each monitor's scaling. (SuperHotKey itself is "system DPI aware": without this, positions
    // on a 100% monitor would be scaled to suit a 150% one.)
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
        public string DeviceName;    // \\.\DISPLAY1: what Windows calls the output
        public string DevicePath;    // \\?\DISPLAY#ABC0000#...: the monitor itself
        public string Model;         // the model name from the monitor's EDID (internal; never shown)

        // "Monitor 1", "Monitor 2", ... numbered left to right. Settings are kept under this name,
        // so a replacement monitor in the same place takes over the old one's settings.
        public string Name { get { return "Monitor " + Number; } }
        public string Label { get { return Name; } }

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
                Native.MONITORINFOEX mi = new Native.MONITORINFOEX();
                mi.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MONITORINFOEX));
                if (Native.GetMonitorInfoEx(hMon, ref mi))
                {
                    Display m = new Display();
                    m.Handle = hMon;
                    m.Bounds = mi.rcMonitor;
                    m.Work = mi.rcWork;
                    m.Primary = (mi.dwFlags & 1) != 0;
                    m.DeviceName = mi.szDevice;
                    Identify(m);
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

        private static readonly Dictionary<string, string> modelCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Fills in DevicePath and Model. The model name comes from the EDID data the monitor
        // gives Windows (kept in the registry, readable without admin rights).
        private static void Identify(Display m)
        {
            Native.DISPLAY_DEVICE dd = new Native.DISPLAY_DEVICE();
            dd.cb = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
            if (Native.EnumDisplayDevices(m.DeviceName, 0, ref dd, Native.EDD_GET_DEVICE_INTERFACE_NAME))
                m.DevicePath = dd.DeviceID;
            m.Model = ModelOf(m.DevicePath);
            if (string.IsNullOrEmpty(m.Model)) m.Model = m.DeviceName.Replace("\\\\.\\", "");
        }

        public static string ModelOf(string devicePath)
        {
            if (string.IsNullOrEmpty(devicePath)) return null;
            string model;
            lock (modelCache)
            {
                if (modelCache.TryGetValue(devicePath, out model)) return model;
            }
            model = null;
            // \\?\DISPLAY#ABC0000#5&2a1bd8c&0&UID4353#{guid}
            string[] parts = devicePath.Split('#');
            if (parts.Length >= 3)
            {
                try
                {
                    using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                        @"SYSTEM\CurrentControlSet\Enum\DISPLAY\" + parts[1] + @"\" + parts[2] + @"\Device Parameters"))
                    {
                        byte[] edid = k == null ? null : k.GetValue("EDID") as byte[];
                        model = EdidName(edid) ?? parts[1];
                    }
                }
                catch (Exception)
                {
                    model = parts[1];
                }
            }
            lock (modelCache) modelCache[devicePath] = model;
            return model;
        }

        // The "monitor name" descriptor (tag 0xFC) of an EDID block, or null.
        public static string EdidName(byte[] edid)
        {
            if (edid == null || edid.Length < 128) return null;
            for (int o = 54; o <= 108; o += 18)
            {
                if (edid[o] == 0 && edid[o + 1] == 0 && edid[o + 3] == 0xFC)
                {
                    string s = Encoding.ASCII.GetString(edid, o + 5, 13);
                    int nl = s.IndexOf('\n');
                    if (nl >= 0) s = s.Substring(0, nl);
                    s = s.Trim();
                    return s.Length > 0 ? s : null;
                }
            }
            return null;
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
