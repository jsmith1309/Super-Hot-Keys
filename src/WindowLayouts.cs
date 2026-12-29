using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace SuperHotKey
{
    // One window in a saved layout.
    internal sealed class LayoutWindow
    {
        public string App;           // process name
        public int Monitor;
        public bool Maximized, Minimized;
        public bool Active;          // it was in front
        public Native.RECT At;       // the part you can see, from the corner of the monitor's usable area
        public int Width, Height;    // that area's size then
        public string Slot;          // "half 1" if it was snapped, else null
        public string Title;         // a fingerprint: the title itself can be private
        public long Handle;          // the window itself, for as long as it's open
        public uint Pid;
        public bool Fixed;           // it can't be resized
        public string Start, Arguments; // how to start its app, null = unknown
    }

    // Saves where the open windows are, and puts them back. Apps that aren't open are only started when
    // you ask a second time (LayoutOpener). Kept in window-layouts.ini next to the exe. UI thread.
    internal static class WindowLayouts
    {
        // Replaced in tests.
        internal static Func<List<IntPtr>> OpenWindows = WindowTools.NormalWindows;
        internal static Action<IntPtr> Activate = WindowTools.Activate;

        internal static string PathName
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "window-layouts.ini"); }
        }

        // ================= save =================

        public static void Save(string name)
        {
            List<LayoutWindow> windows = Look();
            if (windows.Count == 0) { TrayApp.Notify("No open windows to save"); return; }
            foreach (LayoutWindow w in windows)
            {
                AppStart s = AppStart.Of(w.Pid);
                if (s == null) continue;
                w.Start = s.File;
                w.Arguments = s.Arguments;
            }
            try
            {
                Dictionary<string, List<LayoutWindow>> all = Load();
                all[name] = windows;
                // First beside it, so a failed save doesn't cost the other layouts.
                string temp = PathName + ".new";
                File.WriteAllText(temp, Format(all), new UTF8Encoding(false));
                if (File.Exists(PathName)) File.Replace(temp, PathName, null);
                else File.Move(temp, PathName);
            }
            catch (Exception e)
            {
                Log.Write("Can't save window-layouts.ini: " + e.Message);
                TrayApp.Notify("Layout not saved. " + e.Message);
                return;
            }
            TrayApp.Notify(string.Format("Layout {0} saved: {1}", name, Count(windows.Count)));
        }

        // The open windows as they are now, front first.
        internal static List<LayoutWindow> Look()
        {
            List<LayoutWindow> result = new List<LayoutWindow>();
            IntPtr front = Native.GetForegroundWindow();
            uint own = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            using (new DpiScope())
            {
                List<Display> all = Displays.All();
                foreach (IntPtr hwnd in OpenWindows())
                {
                    LayoutWindow w = new LayoutWindow();
                    Native.GetWindowThreadProcessId(hwnd, out w.Pid);
                    w.App = ProcessNames.Of(w.Pid);
                    if (w.App == null || w.Pid == own) continue;
                    Display mon = Displays.OfWindow(all, hwnd);
                    w.Minimized = Native.IsIconic(hwnd);
                    // A game or a video that's full screen now: that isn't a place for its window.
                    if (!w.Minimized && FullScreen.Is(hwnd, mon)) continue;
                    w.Monitor = mon.Number;
                    w.Handle = hwnd.ToInt64();
                    w.Title = Fingerprint(WindowTools.TitleOf(hwnd));
                    w.Active = hwnd == front;
                    w.Fixed = (Native.GetWindowLong(hwnd, Native.GWL_STYLE) & Native.WS_THICKFRAME) == 0;
                    w.Maximized = !w.Minimized && Native.IsZoomed(hwnd);
                    if (!w.Minimized && !w.Maximized)
                    {
                        w.At = Snapper.FrameOf(hwnd);
                        w.At.Left -= mon.Work.Left;
                        w.At.Right -= mon.Work.Left;
                        w.At.Top -= mon.Work.Top;
                        w.At.Bottom -= mon.Work.Top;
                        w.Width = mon.Work.Right - mon.Work.Left;
                        w.Height = mon.Work.Bottom - mon.Work.Top;
                        SnapSlot slot = Snapper.SlotOf(hwnd);
                        if (slot != null && slot.Text != null && Snapper.IsIn(hwnd, slot, mon)) w.Slot = slot.Text;
                    }
                    result.Add(w);
                }
            }
            return result;
        }

        // ================= put back =================

        private const int AskedMs = 30000;
        private static string asked;    // the layout whose missing apps the last message offered to open
        private static int askedAt;

        // keys: the shortcut that was pressed. openNow: open the missing apps without asking.
        public static void Restore(string name, string keys, string saveKeys, bool openNow = false)
        {
            bool open = openNow || asked == name && unchecked(Environment.TickCount - askedAt) < AskedMs;
            asked = null;
            List<LayoutWindow> saved;
            try
            {
                if (!Load().TryGetValue(name, out saved))
                {
                    TrayApp.Notify(string.Format("Layout {0} is empty{1}", name, saveKeys == null ? "" : ". To save one: " + saveKeys));
                    return;
                }
            }
            catch (Exception e)
            {
                Log.Write("Can't read window-layouts.ini: " + e.Message);
                TrayApp.Notify("Can't read the layouts. " + e.Message);
                return;
            }
            List<string> missing;
            string result = PutBack(saved, out missing);
            // Also those that only show a splash screen so far.
            List<string> starting = new List<string>();
            foreach (LayoutWindow w in saved)
            {
                if (LayoutOpener.IsStarting(w.App) || LayoutOpener.IsOpening(w.App, name)) Add(starting, w.App);
            }
            missing.RemoveAll(starting.Contains);
            List<string> known = missing.FindAll(delegate(string app) { return saved.Exists(delegate(LayoutWindow w) { return w.App == app && w.Start != null; }); });
            missing.RemoveAll(known.Contains);
            if (starting.Count > 0) result += ". Still opening: " + string.Join(", ", starting.ToArray());
            if (known.Count > 0 && open) result += ". Opening " + string.Join(", ", known.ToArray());
            else if (known.Count > 0) result += string.Format(". Not open: {0}. Press {1} again to open {2}", string.Join(", ", known.ToArray()), keys, known.Count == 1 ? "it" : "them");
            if (missing.Count > 0) result += string.Format(". Not open: {0} (to have {1} opened too, save the layout again)", string.Join(", ", missing.ToArray()), missing.Count == 1 ? "it" : "them");
            Log.Write(string.Format("layout {0}: {1}", name, result));
            TrayApp.Notify(string.Format("Layout {0}: {1}", name, result));
            LayoutOpener.Open(name, saved, open ? known : new List<string>(), starting);
            if (known.Count > 0 && !open)
            {
                asked = name;
                askedAt = Environment.TickCount;
            }
        }

        // Returns what happened. missing: the apps without any window. The windows in saved get the handles of
        // the open windows they are (0 = none).
        internal static string PutBack(List<LayoutWindow> saved, out List<string> missing)
        {
            List<LayoutWindow> open = Look();
            int[] match = Match(saved, open);
            int placed = 0;
            List<string> refused = new List<string>(), off = new List<string>();
            IntPtr front = IntPtr.Zero;
            List<IntPtr> stack = new List<IntPtr>(); // front first
            using (new DpiScope())
            {
                List<Display> all = Displays.All();
                for (int i = 0; i < saved.Count; i++)
                {
                    LayoutWindow w = saved[i];
                    w.Handle = match[i] < 0 ? 0 : open[match[i]].Handle;
                    if (match[i] < 0) continue;
                    w.Pid = open[match[i]].Pid;
                    IntPtr hwnd = new IntPtr(open[match[i]].Handle);
                    Display mon = all.Find(delegate(Display d) { return d.Number == w.Monitor; });
                    if (mon == null) { Add(off, "Monitor " + w.Monitor); continue; }
                    // Moving a window waits for its program.
                    if (!WindowTools.Answers(hwnd, 200) || !Put(hwnd, w, mon)) { Add(refused, w.App); continue; }
                    placed++;
                    // Those that stay on top of all others have an order of their own.
                    if (w.Minimized || OnTop(hwnd)) continue;
                    stack.Add(hwnd);
                    if (w.Active) front = hwnd;
                }
            }
            if (stack.Count > 0)
            {
                // Windows doesn't let us raise a window above the one in use. So first bring the front one
                // to the front, then put each of the others right behind the one before it.
                if (front == IntPtr.Zero) front = stack[0];
                Activate(front);
                Behind(front, stack);
            }

            // Also open: a full screen video, and windows on another desktop.
            missing = new List<string>();
            List<string> here = OpenWindows().ConvertAll(new Converter<IntPtr, string>(ProcessNames.OfWindow)), elsewhere = null, away = new List<string>();
            foreach (LayoutWindow w in saved)
            {
                if (w.Handle != 0 || here.Contains(w.App)) continue;
                if (elsewhere == null) elsewhere = VirtualDesktops.AppsElsewhere();
                Add(elsewhere.Contains(w.App) ? away : missing, w.App);
            }
            StringBuilder sb = new StringBuilder(placed == 0 ? "no windows moved" : Count(placed) + " in place");
            if (away.Count > 0) sb.Append(". On another desktop: " + string.Join(", ", away.ToArray()));
            if (off.Count > 0) sb.Append(". Off: " + string.Join(", ", off.ToArray()));
            if (refused.Count > 0) sb.Append(". Couldn't move: " + string.Join(", ", refused.ToArray()));
            return sb.ToString();
        }

        private static void Behind(IntPtr front, List<IntPtr> windows)
        {
            IntPtr above = front;
            foreach (IntPtr hwnd in windows)
            {
                if (hwnd != front && Native.SetWindowPos(hwnd, above, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE)) above = hwnd;
            }
        }

        // The order again, after apps were opened. keepFront: you're working, so your window stays in front.
        internal static void StackAgain(List<LayoutWindow> saved, bool keepFront)
        {
            List<IntPtr> stack = new List<IntPtr>();
            IntPtr front = IntPtr.Zero;
            foreach (LayoutWindow w in saved)
            {
                IntPtr hwnd = new IntPtr(w.Handle);
                if (w.Handle == 0 || !WindowTools.IsNormalWindow(hwnd) || Native.IsIconic(hwnd) || OnTop(hwnd)) continue;
                stack.Add(hwnd);
                if (w.Active) front = hwnd;
            }
            if (stack.Count == 0) return;
            if (front == IntPtr.Zero) front = stack[0];
            if (!keepFront) Activate(front);
            else
            {
                IntPtr now = Native.GetForegroundWindow();
                front = now != IntPtr.Zero && WindowTools.IsNormalWindow(now) && !OnTop(now) ? now : stack[0];
            }
            Behind(front, stack);
        }

        private static bool OnTop(IntPtr hwnd)
        {
            return (Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE) & Native.WS_EX_TOPMOST) != 0;
        }

        internal static bool Put(IntPtr hwnd, LayoutWindow w, Display mon)
        {
            if (w.Minimized)
            {
                if (!Native.IsIconic(hwnd)) Native.ShowWindow(hwnd, Native.SW_SHOWMINNOACTIVE);
                return Native.IsIconic(hwnd);
            }
            if (Native.IsIconic(hwnd)) Native.ShowWindow(hwnd, Native.SW_SHOWNOACTIVATE);
            SnapSlot slot = w.Maximized ? SnapSlot.Parse("full") : w.Slot != null ? SnapSlot.Parse(w.Slot) : null;
            if (slot == null) slot = SnapSlot.Exact(w.At, w.Width, w.Height);
            bool there = w.Maximized ? Snapper.IsIn(hwnd, slot, mon) : !Native.IsZoomed(hwnd) && Snapper.FrameOf(hwnd).Equals(slot.In(mon.Work));
            return (there || Snapper.Put(hwnd, slot, mon)) && !Native.IsIconic(hwnd);
        }

        // For each saved window the open one it is (-1 = none): the very same window, else one of that app
        // with the same title, else the app's next one. An open window is used once.
        internal static int[] Match(List<LayoutWindow> saved, List<LayoutWindow> open)
        {
            int[] result = new int[saved.Count];
            bool[] used = new bool[open.Count];
            for (int i = 0; i < result.Length; i++) result[i] = -1;
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < result.Length; i++)
                {
                    LayoutWindow s = saved[i];
                    for (int j = 0; j < used.Length && result[i] < 0; j++)
                    {
                        LayoutWindow o = open[j];
                        if (used[j] || o.App != s.App) continue;
                        if (pass == 0 ? o.Handle != s.Handle || o.Pid != s.Pid : pass == 1 && o.Title != s.Title) continue;
                        result[i] = j;
                        used[j] = true;
                    }
                }
            }
            return result;
        }

        private static void Add(List<string> list, string name)
        {
            if (!list.Contains(name)) list.Add(name);
        }

        private static string Count(int n)
        {
            return n + (n == 1 ? " window" : " windows");
        }

        // ================= the file =================

        private static Dictionary<string, List<LayoutWindow>> Load()
        {
            return Parse(File.Exists(PathName) ? File.ReadAllText(PathName, Encoding.UTF8) : "");
        }

        internal static string Format(Dictionary<string, List<LayoutWindow>> all)
        {
            StringBuilder sb = new StringBuilder("; Window layouts saved by SuperHotKey, front window first. Titles are kept as fingerprints only.\r\n");
            foreach (KeyValuePair<string, List<LayoutWindow>> l in all)
            {
                sb.Append("\r\n[" + l.Key + "]\r\n");
                foreach (LayoutWindow w in l.Value)
                {
                    sb.Append(string.Format(CultureInfo.InvariantCulture, "{0} = monitor {1}; title {2}; window {3} {4}", w.App, w.Monitor, w.Title, w.Handle, w.Pid));
                    if (w.Maximized) sb.Append("; maximised");
                    else if (w.Minimized) sb.Append("; minimised");
                    else sb.Append(string.Format(CultureInfo.InvariantCulture, "; at {0} {1} {2} {3} of {4} {5}", w.At.Left, w.At.Top, w.At.Right, w.At.Bottom, w.Width, w.Height));
                    if (w.Slot != null) sb.Append("; slot " + w.Slot);
                    if (w.Active) sb.Append("; active");
                    if (w.Fixed) sb.Append("; fixed");
                    if (w.Start != null) sb.Append("; start " + Escape(w.Start));
                    if (w.Start != null && w.Arguments != null) sb.Append("; with " + Escape(w.Arguments));
                    sb.Append("\r\n");
                }
            }
            return sb.ToString();
        }

        // Lines that don't make sense are left out.
        internal static Dictionary<string, List<LayoutWindow>> Parse(string text)
        {
            Dictionary<string, List<LayoutWindow>> all = new Dictionary<string, List<LayoutWindow>>(StringComparer.OrdinalIgnoreCase);
            List<LayoutWindow> current = null;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';') continue;
                if (line[0] == '[' && line.EndsWith("]"))
                {
                    current = new List<LayoutWindow>();
                    all[line.Substring(1, line.Length - 2)] = current;
                    continue;
                }
                int eq = line.IndexOf(" = ", StringComparison.Ordinal);
                LayoutWindow w = eq > 0 ? ParseWindow(line.Substring(eq + 3)) : null;
                if (current == null || w == null) continue;
                w.App = line.Substring(0, eq);
                current.Add(w);
            }
            return all;
        }

        private static LayoutWindow ParseWindow(string text)
        {
            LayoutWindow w = new LayoutWindow();
            bool place = false;
            foreach (string part in text.Split(';'))
            {
                string[] p = part.Trim().Split(' ');
                string rest = part.Trim().Substring(p[0].Length).Trim();
                int[] n = new int[7];
                switch (p[0])
                {
                    case "monitor": if (p.Length != 2 || !int.TryParse(p[1], out w.Monitor)) return null; break;
                    case "title": if (p.Length == 2) w.Title = p[1]; break;
                    case "window": if (p.Length != 3 || !long.TryParse(p[1], out w.Handle) || !uint.TryParse(p[2], out w.Pid)) return null; break;
                    case "maximised": w.Maximized = place = true; break;
                    case "minimised": w.Minimized = place = true; break;
                    case "active": w.Active = true; break;
                    case "fixed": w.Fixed = true; break;
                    case "start": if (rest.Length > 0) w.Start = Unescape(rest); break;
                    case "with": if (rest.Length > 0) w.Arguments = Unescape(rest); break;
                    case "slot": w.Slot = string.Join(" ", p, 1, p.Length - 1); break;
                    case "at":
                        if (p.Length != 8 || p[5] != "of") return null;
                        for (int i = 1; i < 8; i++)
                        {
                            if (i != 5 && !int.TryParse(p[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[i - 1])) return null;
                        }
                        w.At.Left = n[0];
                        w.At.Top = n[1];
                        w.At.Right = n[2];
                        w.At.Bottom = n[3];
                        w.Width = n[5];
                        w.Height = n[6];
                        if (w.Width < 1 || w.Height < 1 || w.At.Right <= w.At.Left || w.At.Bottom <= w.At.Top) return null;
                        place = true;
                        break;
                }
            }
            return place && w.Monitor > 0 ? w : null;
        }

        // The parts of a line are separated by semicolons.
        private static string Escape(string s)
        {
            return s.Replace("%", "%25").Replace(";", "%3B");
        }

        private static string Unescape(string s)
        {
            return s.Replace("%3B", ";").Replace("%25", "%");
        }

        internal static string Fingerprint(string title)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(title)), 0, 6).Replace("-", "").ToLowerInvariant();
        }
    }
}
