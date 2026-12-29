using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace SuperHotKey
{
    // How to start the program a window belongs to. Without what it had open: no documents, no web addresses.
    internal sealed class AppStart
    {
        public string File, Arguments;

        // Programs that run another program: that one is their only argument that matters.
        private static readonly string[] hosts = { "electron", "java", "javaw", "python", "pythonw", "node" };
        private const string Kept = "--(?:profile-directory|user-data-dir|app-id|app)=";
        private static readonly Regex kept = new Regex("\"" + Kept + "[^\"]*\"|(?<=\\s)" + Kept + "(?:\"[^\"]*\"|\\S+)", RegexOptions.CultureInvariant);

        // Null if it can't be started this way.
        public static AppStart Of(uint pid)
        {
            IntPtr h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                AppStart s = new AppStart();
                uint n = 512;
                StringBuilder sb = new StringBuilder((int)n);
                if (Native.GetApplicationUserModelId(h, ref n, sb) == 0) { s.File = "shell:AppsFolder\\" + sb; return s; } // from the Store
                int size = 1024;
                sb = new StringBuilder(size);
                if (!Native.QueryFullProcessImageName(h, 0, sb, ref size)) return null;
                s.File = sb.ToString();
                string app = Path.GetFileNameWithoutExtension(s.File).ToLowerInvariant();
                if (app == "applicationframehost") return null; // only the frame around a Store app
                return Keep(app, CommandLine(h) ?? "", out s.Arguments) ? s : null;
            }
            finally
            {
                Native.CloseHandle(h);
            }
        }

        // The arguments worth keeping of a command line (null = none). False: it makes no sense without the others.
        internal static bool Keep(string app, string commandLine, out string arguments)
        {
            arguments = null;
            string rest = Regex.Replace(commandLine, "^\\s*(?:\"[^\"]*\"|\\S+)", "");
            if (Array.IndexOf(hosts, app) >= 0)
            {
                Match m = Regex.Match(rest, "^\\s*(\"[A-Za-z]:\\\\[^\"]*\"|[A-Za-z]:\\\\\\S*)\\s*$");
                if (m.Success) arguments = m.Groups[1].Value;
                return m.Success;
            }
            List<string> found = new List<string>();
            foreach (Match m in kept.Matches(rest)) found.Add(m.Value);
            if (found.Count > 0) arguments = string.Join(" ", found.ToArray());
            return true;
        }

        private static string CommandLine(IntPtr process)
        {
            int need;
            IntPtr buffer = Marshal.AllocHGlobal(70000);
            try
            {
                if (Native.NtQueryInformationProcess(process, Native.ProcessCommandLineInformation, buffer, 70000, out need) != 0) return null;
                return Marshal.PtrToStringUni(Marshal.ReadIntPtr(buffer, IntPtr.Size), (ushort)Marshal.ReadInt16(buffer) / 2);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }

    // Starts the apps of a layout that aren't open, each of them once, and puts their windows in their
    // places as they appear. UI thread.
    internal static class LayoutOpener
    {
        private sealed class App
        {
            public string Name;
            public List<LayoutWindow> Saved;
            public bool Started, Done;
            public int StartedAt, FirstAt;
            public readonly List<Seen> Windows = new List<Seen>(); // in the order they appeared
        }

        private sealed class Seen
        {
            public IntPtr Window;
            public LayoutWindow Place;
            public int Since, PlacedAt, Tries;
            public bool Settled;
        }

        // Replaced or shortened in tests.
        internal static Func<string, string, bool> Start = WindowTools.Start;
        internal static int GiveUp = 60000;     // ms for an app to show a window
        internal static int More = 10000;       // ms after its first window for the others
        private const int Settle = 2000, TryAgain = 200, Between = 400, FixedAge = 1000;

        private static string layout;
        private static List<LayoutWindow> whole;
        private static List<App> apps;                  // null = not opening anything
        private static readonly Dictionary<string, int> startedAt = new Dictionary<string, int>();
        private static readonly List<string> failed = new List<string>();
        private static int began, lastStart;
        private static bool busy;
        private static System.Windows.Forms.Timer timer;

        internal static bool Opening
        {
            get { return apps != null; }
        }

        // The layout decides where this app's windows go, not an app rule.
        public static bool Expects(string app)
        {
            return apps != null && apps.Exists(delegate(App a) { return a.Name == app && !a.Done; });
        }

        // This layout is already seeing to this app.
        public static bool IsOpening(string app, string name)
        {
            return layout == name && Expects(app);
        }

        // Started a moment ago and no window yet: don't start it again.
        public static bool IsStarting(string app)
        {
            int at;
            return startedAt.TryGetValue(app, out at) && unchecked(Environment.TickCount - at) < GiveUp;
        }

        // saved: the whole layout, after PutBack. names: the apps to start. starting: those that another
        // layout has just started. More apps for the layout that's being opened join the others.
        public static void Open(string name, List<LayoutWindow> saved, List<string> names, List<string> starting)
        {
            if (apps != null && layout == name)
            {
                foreach (string n in names) apps.Add(Make(n));
                return;
            }
            Stop();
            if (names.Count + starting.Count == 0) return;
            layout = name;
            whole = saved;
            apps = new List<App>();
            foreach (string n in names) apps.Add(Make(n));
            foreach (string n in starting)
            {
                App a = Make(n);
                a.Started = true;
                a.StartedAt = startedAt[n];
                apps.Add(a);
            }
            apps.Reverse(); // the front one last, so it ends up in front
            began = Environment.TickCount;
            lastStart = unchecked(began - Between);
            timer = new System.Windows.Forms.Timer();
            timer.Interval = 100;
            timer.Tick += delegate { Tick(); };
            timer.Start();
        }

        private static App Make(string name)
        {
            App a = new App();
            a.Name = name;
            a.Saved = whole.FindAll(delegate(LayoutWindow w) { return w.App == name; });
            return a;
        }

        public static void Stop()
        {
            if (timer != null) timer.Dispose();
            timer = null;
            apps = null;
            whole = null;
            failed.Clear();
        }

        private static void Tick()
        {
            if (busy || apps == null) return; // starting a program can let the next tick in
            busy = true;
            try
            {
                List<App> now = apps;
                App next = now.Find(delegate(App a) { return !a.Started; });
                if (next != null && unchecked(Environment.TickCount - lastStart) >= Between) StartOne(next);
                if (apps != now) return; // stopped meanwhile
                using (new DpiScope())
                {
                    List<Display> all = Displays.All();
                    List<IntPtr> open = WindowLayouts.OpenWindows();
                    foreach (App a in now)
                    {
                        if (a.Started && !a.Done) Step(a, open, all);
                    }
                }
                if (now.TrueForAll(delegate(App a) { return a.Done; })) Finish();
            }
            finally
            {
                busy = false;
            }
        }

        private static void StartOne(App a)
        {
            a.Started = true;
            LayoutWindow w = a.Saved.Find(delegate(LayoutWindow x) { return x.Start != null; });
            bool there = w.Start.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || File.Exists(w.Start);
            Log.Write(string.Format("layout {0}: {1} {2}", layout, there ? "starting" : "program not found:", a.Name));
            startedAt[a.Name] = Environment.TickCount;
            if (!there || !Start(w.Start, w.Arguments))
            {
                startedAt.Remove(a.Name);
                failed.Add(a.Name + (there ? "" : " (program not found: save the layout again)"));
                a.Done = true;
            }
            a.StartedAt = lastStart = Environment.TickCount;
        }

        // One step for an app that has been started.
        private static void Step(App a, List<IntPtr> open, List<Display> all)
        {
            int now = Environment.TickCount;
            a.Windows.RemoveAll(delegate(Seen s) { return !Native.IsWindow(s.Window); });
            foreach (IntPtr hwnd in open)
            {
                if (a.Windows.Exists(delegate(Seen s) { return s.Window == hwnd; }) || ProcessNames.OfWindow(hwnd) != a.Name) continue;
                Seen n = new Seen();
                n.Window = hwnd;
                n.Since = now;
                a.Windows.Add(n);
            }

            // Which window goes where can still change while they're new: titles often come later.
            List<LayoutWindow> free = a.Saved.FindAll(delegate(LayoutWindow w) { return !a.Windows.Exists(delegate(Seen s) { return s.Settled && s.Place == w; }); });
            bool anyFixed = a.Saved.Exists(delegate(LayoutWindow w) { return w.Fixed; });
            List<Seen> ready = a.Windows.FindAll(delegate(Seen s) { return !s.Settled && IsReady(s, anyFixed, now); });
            List<LayoutWindow> looks = ready.ConvertAll(delegate(Seen s)
            {
                LayoutWindow w = new LayoutWindow();
                w.App = a.Name;
                w.Title = WindowLayouts.Fingerprint(WindowTools.TitleOf(s.Window));
                w.Handle = s.Window.ToInt64();
                return w;
            });
            int[] match = WindowLayouts.Match(free, looks);
            for (int i = 0; i < match.Length; i++)
            {
                if (match[i] >= 0) Place(ready[match[i]], free[i], all, now);
            }

            if (ready.Count > 0 && a.FirstAt == 0) { a.FirstAt = Math.Max(1, now); startedAt.Remove(a.Name); }
            int settled = a.Windows.FindAll(delegate(Seen s) { return s.Settled; }).Count;
            bool moving = a.Windows.Exists(delegate(Seen s) { return !s.Settled && s.Tries > 0; });
            if (settled == a.Saved.Count || a.FirstAt != 0 && !moving && unchecked(now - a.FirstAt) > More) a.Done = true;
            else if (a.FirstAt == 0 && unchecked(now - a.StartedAt) > GiveUp)
            {
                failed.Add(a.Name + " (no window yet)");
                a.Done = true;
            }
        }

        // A splash screen can't be resized. It only counts if the layout has a window like that.
        private static bool IsReady(Seen s, bool anyFixed, int now)
        {
            return WindowTools.IsNormalWindow(s.Window)
                && ((Native.GetWindowLong(s.Window, Native.GWL_STYLE) & Native.WS_THICKFRAME) != 0 || anyFixed && unchecked(now - s.Since) > FixedAge);
        }

        // Many apps go to their last position a moment after they appear, so it's checked for a while.
        private static void Place(Seen s, LayoutWindow w, List<Display> all, int now)
        {
            if (s.Place != w) { s.Place = w; s.Tries = 0; }
            Display mon = all.Find(delegate(Display d) { return d.Number == w.Monitor; });
            if (mon == null || s.Tries > 0 && (unchecked(now - s.PlacedAt) > Settle || AppRules.ButtonDown() || !w.Minimized && Native.IsIconic(s.Window)))
            {
                s.Settled = true;
                w.Handle = s.Window.ToInt64();
                return;
            }
            if (s.Tries > 0 && unchecked(now - s.PlacedAt) < TryAgain * s.Tries || !WindowTools.Answers(s.Window, 20)) return;
            IntPtr front = Native.GetForegroundWindow();
            WindowLayouts.Put(s.Window, w, mon);
            // Maximising also activates. If you're busy in another window, stay there.
            if (front != IntPtr.Zero && front != s.Window && Native.GetForegroundWindow() == s.Window) Native.SetForegroundWindow(front);
            if (s.Tries++ == 0) s.PlacedAt = now;
        }

        private static void Finish()
        {
            List<string> opened = new List<string>();
            foreach (App a in apps)
            {
                if (a.FirstAt != 0 && !opened.Contains(a.Name)) opened.Insert(0, a.Name);
            }
            string text = opened.Count > 0 ? "opened " + string.Join(", ", opened.ToArray()) : "";
            if (failed.Count > 0) text += (text.Length > 0 ? ". " : "") + "Didn't open: " + string.Join(", ", failed.ToArray());
            Log.Write(string.Format("layout {0}: {1}", layout, text));
            List<LayoutWindow> all = whole;
            Native.LASTINPUTINFO last = new Native.LASTINPUTINFO();
            last.cbSize = (uint)Marshal.SizeOf(typeof(Native.LASTINPUTINFO));
            Native.GetLastInputInfo(ref last);
            bool used = unchecked((int)last.dwTime - began) > 1500; // you went on working
            string name = layout;
            Stop();
            if (opened.Count > 0) WindowLayouts.StackAgain(all, used);
            TrayApp.Notify(string.Format("Layout {0}: {1}", name, text));
        }
    }

    // Windows' own virtual desktops (Win+Tab).
    internal static class VirtualDesktops
    {
        [ComImport, Guid("A5CD92FF-29BE-454C-8D04-D82879FB3F1B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IVirtualDesktopManager
        {
            [PreserveSig]
            int IsWindowOnCurrentVirtualDesktop(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] out bool onCurrent);
        }

        // Apps with a window on a desktop that isn't showing.
        public static List<string> AppsElsewhere()
        {
            List<string> result = new List<string>();
            object manager = null;
            try
            {
                manager = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("AA509086-5CA9-4C25-8F95-589D3C07B48A")));
                IVirtualDesktopManager m = (IVirtualDesktopManager)manager;
                Native.EnumWindows(delegate(IntPtr hwnd, IntPtr lParam)
                {
                    int cloaked;
                    bool here;
                    if (!Native.IsWindowVisible(hwnd) || Native.GetWindowTextLength(hwnd) == 0 || Native.GetWindow(hwnd, Native.GW_OWNER) != IntPtr.Zero) return true;
                    if (Native.DwmGetWindowAttribute(hwnd, Native.DWMWA_CLOAKED, out cloaked, 4) != 0 || cloaked == 0) return true;
                    if (m.IsWindowOnCurrentVirtualDesktop(hwnd, out here) != 0 || here) return true;
                    string app = ProcessNames.OfWindow(hwnd);
                    if (app != null && !result.Contains(app)) result.Add(app);
                    return true;
                }, IntPtr.Zero);
            }
            catch (Exception e)
            {
                Log.Write("Can't look at the other desktops: " + e.Message);
            }
            finally
            {
                if (manager != null) Marshal.ReleaseComObject(manager);
            }
            return result;
        }
    }
}
