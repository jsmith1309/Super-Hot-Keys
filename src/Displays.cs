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

        public DpiScope() : this(Native.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2)
        {
        }

        public DpiScope(IntPtr context)
        {
            previous = Native.SetThreadDpiAwarenessContext(context);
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
        public int Number;           // 1, 2, ... from left to right (kept while another one is turned off)
        public string DeviceName;    // \\.\DISPLAY1: what Windows calls the output
        public string DevicePath;    // \\?\DISPLAY#ABC0000#...: the monitor itself
        public float Scale = 1;      // this monitor's own scaling: 1.5 at 150%
        public string Model;         // the model name from the monitor's EDID (internal; never shown)

        // "Monitor 1", "Monitor 2", ... numbered left to right. Settings are kept under this name,
        // so a replacement monitor in the same place takes over the old one's settings.
        public string Name { get { return "Monitor " + Number; } }

        // The monitor itself, whatever its number: for anything remembered about it while running.
        public string Id { get { return DevicePath ?? DeviceName; } }
        public string Label { get { return Name; } }

        public int Width { get { return Bounds.Right - Bounds.Left; } }
        public int Height { get { return Bounds.Bottom - Bounds.Top; } }
    }

    // One of the graphics card's outputs (\\.\DISPLAY1), on or not.
    internal sealed class DisplayOutput
    {
        public string DeviceName;
        public bool Attached;        // part of the desktop
        public bool Primary;
        // Device paths of the monitors it's showing on: one, or more when they show the same picture.
        public List<string> Active = new List<string>();
        // Every monitor it could show on. Windows lists a monitor that's switched off under every
        // free output, and under outputs that are busy with another monitor too.
        public List<string> Monitors = new List<string>();

        // The monitor on this output, or null if there is none.
        public string Monitor
        {
            get { return Active.Count > 0 ? Active[0] : Monitors.Count > 0 ? Monitors[0] : null; }
        }
    }

    internal static class Displays
    {
        public static List<DisplayOutput> Outputs()
        {
            List<DisplayOutput> list = new List<DisplayOutput>();
            for (uint i = 0; i < 64; i++)
            {
                Native.DISPLAY_DEVICE ad = new Native.DISPLAY_DEVICE();
                ad.cb = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
                if (!Native.EnumDisplayDevices(null, i, ref ad, 0)) break;
                DisplayOutput o = new DisplayOutput();
                o.DeviceName = ad.DeviceName;
                o.Attached = (ad.StateFlags & Native.DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0;
                o.Primary = (ad.StateFlags & Native.DISPLAY_DEVICE_PRIMARY_DEVICE) != 0;
                ReadMonitors(o);
                list.Add(o);
            }
            return list;
        }

        private static void ReadMonitors(DisplayOutput o)
        {
            for (uint i = 0; i < 64; i++)
            {
                Native.DISPLAY_DEVICE md = new Native.DISPLAY_DEVICE();
                md.cb = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
                if (!Native.EnumDisplayDevices(o.DeviceName, i, ref md, Native.EDD_GET_DEVICE_INTERFACE_NAME)) break;
                if (string.IsNullOrEmpty(md.DeviceID)) continue;
                o.Monitors.Add(md.DeviceID);
                if ((md.StateFlags & Native.DISPLAY_DEVICE_ACTIVE) != 0) o.Active.Add(md.DeviceID);
            }
        }

        // The monitors that are plugged in but switched off in Windows: device path -> an output
        // that can show it. Each monitor once, each output used once.
        internal static Dictionary<string, string> SwitchedOff(List<DisplayOutput> outputs)
        {
            HashSet<string> on = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DisplayOutput o in outputs)
            {
                if (o.Attached) on.UnionWith(o.Active);
            }
            Dictionary<string, string> off = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DisplayOutput o in outputs)
            {
                if (o.Attached) continue;
                foreach (string id in o.Monitors)
                {
                    if (on.Contains(id) || off.ContainsKey(id)) continue;
                    off[id] = o.DeviceName;
                    break;
                }
            }
            return off;
        }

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
                    uint dx, dy;
                    if (Native.GetDpiForMonitor(hMon, 0, out dx, out dy) == 0 && dx > 0) m.Scale = dx / 96f;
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
            List<string> ids = new List<string>();
            foreach (Display d in list) ids.Add(d.Id);
            int[] numbers = Numbers(ids, RememberedLayouts.FullLayout(ids));
            for (int i = 0; i < list.Count; i++) list[i].Number = numbers[i];
            return list;
        }

        // 1, 2, ... from left to right. With a monitor turned off from the tray, the others keep the
        // numbers they have in the full layout: Monitor 2 must not become "Monitor 1" and take over
        // its brightness and wallpaper. full: every monitor's place then, or null if none is off.
        internal static int[] Numbers(List<string> leftToRight, Dictionary<string, System.Drawing.Point> full)
        {
            List<string> order = new List<string>();
            if (full != null)
            {
                order.AddRange(full.Keys);
                order.Sort(delegate(string a, string b)
                {
                    int c = full[a].X.CompareTo(full[b].X);
                    return c != 0 ? c : full[a].Y.CompareTo(full[b].Y);
                });
            }
            int[] numbers = new int[leftToRight.Count];
            HashSet<int> used = new HashSet<int>();
            for (int i = 0; i < numbers.Length; i++)
            {
                string id = leftToRight[i];
                numbers[i] = 1 + order.FindIndex(delegate(string x) { return string.Equals(x, id, StringComparison.OrdinalIgnoreCase); });
                used.Add(numbers[i]);
            }
            for (int i = 0, next = 1; i < numbers.Length; i++)
            {
                if (numbers[i] > 0) continue; // 0 = not in that layout: the first free number
                while (used.Contains(next)) next++;
                numbers[i] = next++;
            }
            return numbers;
        }

        private static readonly Dictionary<string, string> modelCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Fills in DevicePath and Model. The model name comes from the EDID data the monitor
        // gives Windows (kept in the registry, readable without admin rights).
        private static void Identify(Display m)
        {
            DisplayOutput o = new DisplayOutput();
            o.DeviceName = m.DeviceName;
            ReadMonitors(o);
            m.DevicePath = o.Monitor;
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
            string[] parts = devicePath.Split('#');
            model = parts.Length >= 3 ? EdidName(EdidOf(devicePath)) ?? parts[1] : null;
            lock (modelCache) modelCache[devicePath] = model;
            return model;
        }

        // What the monitor told Windows about itself, or null.
        private static byte[] EdidOf(string devicePath)
        {
            // \\?\DISPLAY#ABC0000#5&2a1bd8c&0&UID4353#{guid}
            string[] parts = (devicePath ?? "").Split('#');
            if (parts.Length < 3) return null;
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Enum\DISPLAY\" + parts[1] + @"\" + parts[2] + @"\Device Parameters"))
                {
                    return k == null ? null : k.GetValue("EDID") as byte[];
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        // The picture's size in millimetres, for the monitor's usual way up; 0 if it doesn't say.
        public static void SizeOf(string devicePath, out int width, out int height)
        {
            EdidSize(EdidOf(devicePath), out width, out height);
        }

        internal static void EdidSize(byte[] edid, out int width, out int height)
        {
            width = height = 0;
            if (edid == null || edid.Length < 128) return;
            int cmWide = edid[21] * 10, cmTall = edid[22] * 10;
            if (cmWide == 0 || cmTall == 0) return;     // a projector, or only a ratio
            // The first timing has it in millimetres, but some monitors have nonsense there.
            width = edid[66] | (edid[68] >> 4) << 8;
            height = edid[67] | (edid[68] & 15) << 8;
            if (Math.Abs(width - cmWide) <= 15 && Math.Abs(height - cmTall) <= 15) return;
            width = cmWide;
            height = cmTall;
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
