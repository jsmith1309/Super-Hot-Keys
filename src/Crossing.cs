using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace SuperHotKey
{
    // The monitors as they stand on the desk, in millimetres, and where the pointer goes when it leaves
    // one on the left or right. No Windows calls: tested by itself.
    internal sealed class PointerMap
    {
        internal struct Screen
        {
            public string Name;
            public Native.RECT At;      // pixels
            public double PerMm;        // pixels per millimetre
            public double Top;          // millimetres; 0 = the middle of a monitor whose level is 0, down is more
            public double Tall { get { return (At.Bottom - At.Top) / PerMm; } }
        }

        internal readonly Screen[] Screens;
        private int current;            // the one the pointer was on last. Hook thread only
        private int left;               // the one Cross said it leaves

        public PointerMap(Screen[] screens)
        {
            Screens = screens;
        }

        // widthMm, heightMm: as the monitor reports them, so for its usual way up; 0 = unknown.
        // level: how much higher its middle is than Monitor 1's.
        internal static Screen Make(string name, Native.RECT at, double widthMm, double heightMm, float scale, double level)
        {
            Screen s = new Screen();
            s.Name = name;
            s.At = at;
            int w = at.Right - at.Left, h = at.Bottom - at.Top;
            // Standing upright?
            if (w > h != widthMm > heightMm) { double x = widthMm; widthMm = heightMm; heightMm = x; }
            // Not known (some projectors and TVs): what its scaling suggests.
            s.PerMm = heightMm > 0 ? h / heightMm : 96 * scale / 25.4;
            s.Top = -level - s.Tall / 2;
            return s;
        }

        // Is there anything to do: does a monitor stand beside another one?
        public bool Useful
        {
            get
            {
                foreach (Screen a in Screens)
                    foreach (Screen b in Screens)
                        if (a.At.Right == b.At.Left) return true;
                return false;
            }
        }

        internal static bool Inside(Native.RECT r, int x, int y)
        {
            return x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom;
        }

        // By far the most movements end here.
        public bool SameScreen(int x, int y)
        {
            return Inside(Screens[current].At, x, y);
        }

        // The pointer is at fromX, fromY and about to go to x, y (which can be outside all monitors).
        // True: it leaves its monitor for one beside it, and should go to toX, toY.
        public bool Cross(int fromX, int fromY, int x, int y, out int toX, out int toY)
        {
            toX = x;
            toY = y;
            int a = -1;
            for (int i = 0; i < Screens.Length && a < 0; i++) if (Inside(Screens[i].At, fromX, fromY)) a = i;
            if (a < 0) return false;
            current = a;
            Native.RECT r = Screens[a].At;
            bool right = x >= r.Right;
            if (!right && x >= r.Left) return false;    // stays, or leaves above or below: as Windows does it

            // Where it meets the edge.
            double part = right ? (double)(r.Right - 1 - fromX) / (x - fromX) : (double)(fromX - r.Left) / (fromX - x);
            double edgeY = fromY + (y - fromY) * part, rest = (y - fromY) * (1 - part);
            if (edgeY < r.Top || edgeY > r.Bottom - 1)
            {
                // It reaches the top or bottom first. With a monitor there, that's where it goes.
                foreach (Screen s in Screens)
                    if ((edgeY < r.Top ? s.At.Bottom == r.Top : s.At.Top == r.Bottom) && s.At.Left < r.Right && s.At.Right > r.Left) return false;
                edgeY = Math.Max(r.Top, Math.Min(r.Bottom - 1, edgeY));
                rest = 0;
            }

            // The monitor on that side at this height, else the nearest one.
            double mm = Screens[a].Top + (edgeY - r.Top) / Screens[a].PerMm;
            int b = -1;
            double best = 0;
            for (int i = 0; i < Screens.Length; i++)
            {
                if (right ? Screens[i].At.Left != r.Right : Screens[i].At.Right != r.Left) continue;
                double off = Math.Max(0, Math.Max(Screens[i].Top - mm, mm - Screens[i].Top - Screens[i].Tall));
                if (b >= 0 && off >= best) continue;
                b = i;
                best = off;
            }
            if (b < 0) return false;

            Native.RECT t = Screens[b].At;
            int beyond = Math.Min(right ? x - r.Right : r.Left - 1 - x, t.Right - t.Left - 1);
            toX = right ? t.Left + beyond : t.Right - 1 - beyond;
            toY = (int)Math.Round(t.Top + (mm - Screens[b].Top) * Screens[b].PerMm + rest);
            toY = Math.Max(t.Top, Math.Min(t.Bottom - 1, toY));
            left = a;
            current = b;
            return true;
        }

        // After Cross: it doesn't leave yet, but stops at the edge. It can still move along it.
        public void Stop(int x, int y, out int toX, out int toY)
        {
            current = left;
            Native.RECT r = Screens[left].At;
            toX = Math.Max(r.Left, Math.Min(r.Right - 1, x));
            toY = Math.Max(r.Top, Math.Min(r.Bottom - 1, y));
        }

        // After Cross: how far beyond the edge the movement went. Negative on the left.
        public int Beyond(int x)
        {
            Native.RECT r = Screens[left].At;
            return x >= r.Right ? x - r.Right + 1 : x - r.Left;
        }

        // For the line-up tool: the pixel on monitor b level with pixel y on monitor a.
        internal int LevelWith(int a, int y, int b)
        {
            double mm = Screens[a].Top + (y - Screens[a].At.Top) / Screens[a].PerMm;
            int to = (int)Math.Round(Screens[b].At.Top + (mm - Screens[b].Top) * Screens[b].PerMm);
            return Math.Max(Screens[b].At.Top, Math.Min(Screens[b].At.Bottom - 1, to));
        }

        // And back: monitor b's level if its pixel yb is level with pixel ya on monitor a.
        internal double LevelOf(int a, int ya, int b, int yb)
        {
            double mm = Screens[a].Top + (ya - Screens[a].At.Top) / Screens[a].PerMm;
            return Math.Round((yb - Screens[b].At.Top) / Screens[b].PerMm - mm - Screens[b].Tall / 2, 1);
        }

        public override string ToString()
        {
            List<string> list = new List<string>();
            foreach (Screen s in Screens)
                list.Add(string.Format(CultureInfo.InvariantCulture, "{0} {1:0} x {2:0} mm, level {3:0.#}", s.Name, (s.At.Right - s.At.Left) / s.PerMm, s.Tall, -s.Top - s.Tall / 2 + 0.0));
            return string.Join("; ", list.ToArray());
        }
    }

    // The edge between two monitors holds the pointer until it's pushed this many pixels further.
    internal sealed class StickyEdge
    {
        private const int ForgetMs = 400;       // a pause in pushing starts again

        public readonly int Pixels;
        private int pushed, last;

        public StickyEdge(int pixels)
        {
            Pixels = pixels;
        }

        // beyond: as from PointerMap.Beyond. True: let it cross.
        public bool Push(int beyond, int now)
        {
            if (unchecked(now - last) > ForgetMs || beyond > 0 != pushed > 0) pushed = 0;
            last = now;
            pushed += beyond;
            if (Math.Abs(pushed) < Pixels) return false;
            pushed = 0;
            return true;
        }
    }

    internal enum HookNews { None, Lost, Back }

    // Windows stops calling a hook that was too slow, and doesn't say so. What shows it: the pointer moves,
    // but the hook isn't called. No Windows calls: tested by itself.
    internal sealed class HookWatch
    {
        private const int Needed = 3;           // programs can move the pointer too, without the hook being called
        private const int FirstWaitMs = 10000, LongestWaitMs = 600000;   // between two tries

        private bool started, tried, waiting;
        private int calls, x, y, misses, triedAt, waitMs;

        // About once a second. hookCalls: how often the hook was called so far. Lost: connect it again.
        public HookNews Look(int hookCalls, int atX, int atY, int now, Func<bool> outOfReach)
        {
            bool called = !started || hookCalls != calls, moved = atX != x || atY != y;
            started = true;
            calls = hookCalls;
            x = atX;
            y = atY;
            if (called)
            {
                misses = 0;
                if (!waiting) return HookNews.None;
                waiting = false;
                return HookNews.Back;
            }
            if (!moved || outOfReach()) return HookNews.None;
            misses++;
            int since = unchecked(now - triedAt);
            if (misses < Needed || (tried && since < waitMs)) return HookNews.None;
            bool longAgo = !waiting && since > LongestWaitMs;       // and it has worked since
            waitMs = tried && !longAgo ? Math.Min(LongestWaitMs, waitMs * 2) : FirstWaitMs;
            misses = 0;
            tried = waiting = true;
            triedAt = now;
            return HookNews.Lost;
        }
    }

    // Smooth crossing: the pointer enters the monitor beside it level with where it left, and can cross
    // along the whole edge. Sticky edge: it stops there first. Each works without the other. The mouse hook
    // also measures the way for the daily stats. It runs on a thread of its own that does nothing else:
    // every movement of the mouse waits for it. Apply, DisplaysChanged and Stop: UI thread.
    internal static class Crossing
    {
        internal static bool TakeInjected;      // for tests, which can't move the real mouse

        private static volatile PointerMap map;             // null = no crossing
        private static volatile PointerMeter meter;         // null = no daily stats
        private static volatile StickyEdge sticky;          // null = off
        private static volatile bool smooth;
        private static Config config;
        private static string logged;
        private static Thread thread;
        private static uint threadId;
        private static bool hooked;
        private static volatile int calls;                  // of the hook, for HookWatch
        private static HookWatch watch;
        private static Native.LowLevelKeyboardProc proc;    // kept here so that the GC doesn't free it
        private static readonly int ExtraAt = IntPtr.Size == 8 ? 24 : 20;   // dwExtraInfo in MSLLHOOKSTRUCT

        public static void Apply(Config c)
        {
            config = c;
            DisplaysChanged();
        }

        public static void DisplaysChanged()
        {
            if (config == null) return;
            bool crossing = config.SmoothCrossing || config.StickyEdge > 0;
            PointerMap m = crossing || config.CountStats ? Look(config) : null;
            meter = m != null && config.CountStats ? new PointerMeter(m.Screens) : null;
            if (m != null && (!crossing || !m.Useful)) m = null;
            string now = m == null ? null : string.Format("smooth crossing {0}, sticky edge {1}: {2}", config.SmoothCrossing ? "on" : "off", config.StickyEdge > 0 ? config.StickyEdge + " px" : "off", m);
            if (now != null && now != logged) Log.Write(now);
            logged = now;
            if (m == null && meter == null) { Stop(); return; }
            smooth = config.SmoothCrossing;
            sticky = config.StickyEdge > 0 ? new StickyEdge(config.StickyEdge) : null;
            map = m;
            if (thread == null) Start();
        }

        internal static PointerMap Look(Config c)
        {
            List<PointerMap.Screen> screens = new List<PointerMap.Screen>();
            using (new DpiScope())
            {
                foreach (Display d in Displays.All())
                {
                    double level;
                    c.PointerLevels.TryGetValue(d.Name, out level);
                    int w, h;
                    Displays.SizeOf(d.DevicePath, out w, out h);
                    screens.Add(PointerMap.Make(d.Name, d.Bounds, w, h, d.Scale, level));
                }
            }
            return screens.Count == 0 ? null : new PointerMap(screens.ToArray());
        }

        private static void Start()
        {
            ManualResetEvent ready = new ManualResetEvent(false);
            thread = new Thread(delegate()
            {
                threadId = Native.GetCurrentThreadId();
                proc = Callback;
                IntPtr hook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, proc, Native.GetModuleHandle(null), 0);
                hooked = hook != IntPtr.Zero;
                if (!hooked) Log.Write("pointer crossing: no mouse hook, error " + Marshal.GetLastWin32Error());
                Native.MSG msg;
                Native.PeekMessage(out msg, IntPtr.Zero, 0, 0, 0);  // makes the message queue, for Stop
                ready.Set();
                if (!hooked) return;
                while (Native.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
                {
                    if (msg.message != Native.WM_APP) continue;
                    Native.UnhookWindowsHookEx(hook);       // in case it's still there
                    hook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, proc, Native.GetModuleHandle(null), 0);
                    if (hook == IntPtr.Zero) Log.Write("mouse: couldn't connect again, error " + Marshal.GetLastWin32Error());
                }
                Native.UnhookWindowsHookEx(hook);
            });
            thread.Name = "Mouse hook";
            thread.IsBackground = true;
            thread.Priority = ThreadPriority.Highest;
            thread.Start();
            ready.WaitOne();
            watch = new HookWatch();
            if (!hooked) thread = null;     // the next reload tries again
        }

        // Once a second: is the hook still called?
        public static void Check()
        {
            Native.POINT p;
            if (thread == null) return;
            int now = calls;
            if (!Native.GetCursorPos(out p)) return;
            HookNews news = watch.Look(now, p.X, p.Y, Environment.TickCount, OutOfReach.Mouse);
            if (news == HookNews.Back) Log.Write("mouse: connected again");
            if (news != HookNews.Lost) return;
            Log.Write("mouse: it moves, but Windows no longer tells us. Connecting again");
            Native.PostThreadMessage(threadId, Native.WM_APP, IntPtr.Zero, IntPtr.Zero);
        }

        public static void Stop()
        {
            map = null;
            meter = null;
            if (thread == null) return;
            Native.PostThreadMessage(threadId, Native.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            thread.Join(2000);
            thread = null;
        }

        // Reads only the numbers it needs: making an object for each movement would keep the GC busy.
        internal static IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            calls++;
            PointerMap m = map;
            PointerMeter way = meter;
            if (nCode >= 0 && (m != null || way != null) && wParam.ToInt64() == Native.WM_MOUSEMOVE)
            {
                int x = Marshal.ReadInt32(lParam), y = Marshal.ReadInt32(lParam, 4);
                bool leaves = m != null && !m.SameScreen(x, y);
                if (way != null || leaves)
                {
                    int flags = Marshal.ReadInt32(lParam, 12);
                    long extra = Marshal.ReadIntPtr(lParam, ExtraAt).ToInt64();
                    Native.POINT from = new Native.POINT();
                    bool count = way != null && ByMouse(flags, extra) && PointerAt(out from);
                    bool moved = leaves && Leaves(m, x, y, flags, extra);
                    if (count)
                    {
                        Native.POINT to = new Native.POINT();
                        if (!moved) DailyStats.Moved(way.Step(from.X, from.Y, x, y));
                        else if (PointerAt(out to)) DailyStats.Moved(way.Step(from.X, from.Y, to.X, to.Y));
                    }
                    if (moved) return new IntPtr(1);
                }
            }
            return Native.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
        }

        // Programs (remote control, automation), pens and touch say exactly where the pointer goes.
        private static bool ByMouse(int flags, long extra)
        {
            return ((flags & Native.LLMHF_INJECTED) == 0 || TakeInjected) && (extra & 0xFFFFFF00) != 0xFF515700;
        }

        // In real pixels, as a DpiScope would give, but without making an object.
        private static bool PointerAt(out Native.POINT p)
        {
            IntPtr was = Native.SetThreadDpiAwarenessContext(Native.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
            bool ok = Native.GetCursorPos(out p);
            Native.SetThreadDpiAwarenessContext(was);
            return ok;
        }

        private static bool Leaves(PointerMap m, int x, int y, int flags, long extra)
        {
            if (!ByMouse(flags, extra)) return false;
            // x and y are real pixels, but Windows calls the hook as if this thread knew nothing about
            // scaling, whatever it was set to: without this, the positions below would be scaled.
            using (new DpiScope())
            {
                Native.POINT from;
                int toX, toY;
                if (!Native.GetCursorPos(out from) || !m.Cross(from.X, from.Y, x, y, out toX, out toY)) return false;
                // Held on its monitor, by Caps+X or a game.
                Native.RECT clip;
                if (Native.GetClipCursor(out clip) && (toX < clip.Left || toX >= clip.Right || toY < clip.Top || toY >= clip.Bottom)) return false;
                StickyEdge edge = sticky;
                bool cross = edge == null || Input.IsDown(VK.Ctrl) || edge.Push(m.Beyond(x), Environment.TickCount);
                if (cross && !smooth) return false;
                if (!cross) m.Stop(x, y, out toX, out toY);
                return Native.SetCursorPos(toX, toY);
            }
        }
    }
}
