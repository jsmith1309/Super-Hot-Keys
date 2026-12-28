using System;
using System.Collections.Generic;
using System.Globalization;

namespace SuperHotKey
{
    // Where an app's windows open: "brave = monitor 1 half 1" in [app_rules].
    internal sealed class AppRule
    {
        public const string Expected = "expected a monitor, a snap position, or both: monitor 2,  half 1,  or monitor 2 half 1";

        public string App;      // process name, lower case, without .exe
        public int Monitor;     // 0 = whichever it opens on
        public SnapSlot Slot;   // null = as big as it opens
        public string Text;

        // Null if the text isn't a place.
        public static AppRule Parse(string app, string place)
        {
            string[] words = place.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            AppRule r = new AppRule();
            r.App = app.ToLowerInvariant();
            if (r.App.EndsWith(".exe")) r.App = r.App.Substring(0, r.App.Length - 4);
            r.Text = string.Join(" ", words).ToLowerInvariant();
            int used = 0;
            if (words.Length > 0 && words[0].Equals("monitor", StringComparison.OrdinalIgnoreCase))
            {
                if (words.Length < 2 || !int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out r.Monitor) || r.Monitor < 1) return null;
                used = 2;
            }
            if (words.Length == used) return used > 0 ? r : null;
            r.Slot = SnapSlot.Parse(string.Join(" ", words, used, words.Length - used));
            return r.Slot != null ? r : null;
        }
    }

    // Puts the windows of apps with a rule in their place when they open. Windows that are already
    // open stay where they are. UI thread.
    internal static class AppRules
    {
        private sealed class Opening
        {
            public IntPtr Window;
            public AppRule Rule;
            public int Shown;       // when it appeared
            public int Placed;      // when it was first put in its place
            public int Tries;
        }

        private const int GiveUp = 20000, Settle = 1500, TryAgain = 200, Reopened = 1000; // ms

        private static List<AppRule> rules = new List<AppRule>();
        private static IntPtr hook;
        private static readonly Native.WinEventProc onEvent = OnEvent; // Windows keeps calling it
        // Open windows of apps with a rule -> when it was hidden (0 = it isn't). Some apps hide their
        // window when you close it, and show the same one next time.
        private static readonly Dictionary<IntPtr, int> known = new Dictionary<IntPtr, int>();
        private static readonly List<Opening> opening = new List<Opening>();
        private static System.Windows.Forms.Timer timer;

        public static void Apply(Config c)
        {
            rules = c.AppRules;
            if (rules.Count == 0) { Stop(); return; }
            Native.EnumWindows(delegate(IntPtr hwnd, IntPtr lParam)
            {
                if (Native.IsWindowVisible(hwnd) && !known.ContainsKey(hwnd) && !IsOpening(hwnd) && RuleFor(hwnd) != null) known[hwnd] = 0;
                return true;
            }, IntPtr.Zero);
            if (hook != IntPtr.Zero) return;
            hook = Native.SetWinEventHook(Native.EVENT_OBJECT_DESTROY, Native.EVENT_OBJECT_HIDE, IntPtr.Zero, onEvent, 0, 0,
                Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS);
            if (hook == IntPtr.Zero) Log.Write("app rules: Windows doesn't report new windows, so the rules don't work");
        }

        public static void Stop()
        {
            if (hook != IntPtr.Zero) Native.UnhookWinEvent(hook);
            hook = IntPtr.Zero;
            if (timer != null) timer.Dispose();
            timer = null;
            known.Clear();
            opening.Clear();
        }

        // Every window and control in every program comes by here: nothing slow before RuleFor.
        private static void OnEvent(IntPtr hWinEventHook, uint what, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (idObject != 0 || idChild != 0 || hwnd == IntPtr.Zero) return;
            if (what == Native.EVENT_OBJECT_DESTROY) { known.Remove(hwnd); return; }
            int hidden;
            bool open = known.TryGetValue(hwnd, out hidden);
            int now = Math.Max(1, Environment.TickCount & int.MaxValue);
            if (what == Native.EVENT_OBJECT_HIDE)
            {
                if (open) known[hwnd] = now;
                return;
            }
            if (what != Native.EVENT_OBJECT_SHOW || (Native.GetWindowLong(hwnd, Native.GWL_STYLE) & Native.WS_CHILD) != 0) return;
            if (open)
            {
                known[hwnd] = 0;
                if (hidden == 0 || now - hidden < Reopened) return; // apps also hide a window for a moment
                known.Remove(hwnd);
            }
            if (IsOpening(hwnd)) return;
            AppRule rule = RuleFor(hwnd);
            if (rule == null) return;

            Opening o = new Opening();
            o.Window = hwnd;
            o.Rule = rule;
            o.Shown = Environment.TickCount;
            opening.Add(o);
            if (timer == null)
            {
                timer = new System.Windows.Forms.Timer();
                timer.Interval = 50;
                timer.Tick += delegate { Tick(); };
            }
            timer.Start();
        }

        private static bool IsOpening(IntPtr hwnd)
        {
            return opening.Exists(delegate(Opening o) { return o.Window == hwnd; });
        }

        private static AppRule RuleFor(IntPtr hwnd)
        {
            string app = ProcessNames.OfWindow(hwnd);
            return app == null ? null : rules.Find(delegate(AppRule r) { return r.App == app; });
        }

        private static void Tick()
        {
            using (new DpiScope())
            {
                foreach (Opening o in opening.ToArray())
                {
                    if (Done(o)) opening.Remove(o);
                }
            }
            if (opening.Count == 0 && timer != null) timer.Stop();
        }

        // One step for a window that's opening. True when there's nothing more to do.
        private static bool Done(Opening o)
        {
            if (!Native.IsWindow(o.Window)) return true;
            int now = Environment.TickCount;
            if (o.Tries == 0)
            {
                // A splash screen, a menu or a tooltip never gets ready.
                if (!IsReady(o.Window) || !Answers(o.Window)) return unchecked(now - o.Shown) > GiveUp;
                known[o.Window] = 0;
                if (Native.IsIconic(o.Window)) return true;
            }
            else
            {
                // Many apps go to their last position a moment after they appear. Not for long, and not
                // against you: after that it's your window.
                if (unchecked(now - o.Placed) > Settle || ButtonDown() || Native.IsIconic(o.Window)) return true;
                SnapSlot slot = Snapper.SlotOf(o.Window);
                if (slot != null && slot != o.Rule.Slot) return true;
                if (unchecked(now - o.Placed) < TryAgain * o.Tries || !Answers(o.Window)) return false;
            }

            List<Display> all = Displays.All();
            Display on = Displays.OfWindow(all, o.Window);
            Display to = o.Rule.Monitor == 0 ? on : all.Find(delegate(Display d) { return d.Number == o.Rule.Monitor; });
            if (to == null) return Report(o, "not placed, that monitor is off");
            if (o.Tries == 0)
            {
                string why = LeaveAlone(o, on);
                if (why != null) return Report(o, "left alone, " + why);
            }
            if (o.Rule.Slot != null ? Snapper.IsIn(o.Window, o.Rule.Slot, to) : on == to)
            {
                if (o.Tries > 0) return false; // it may still move
            }
            else if (!Put(o, on, to)) return Report(o, "Windows doesn't let this window be moved");
            else if (o.Tries == 0) Report(o, "placed");
            if (o.Tries++ == 0) o.Placed = now;
            return false;
        }

        private static bool Put(Opening o, Display on, Display to)
        {
            IntPtr front = Native.GetForegroundWindow();
            bool ok = true;
            if (o.Rule.Slot != null) ok = Snapper.Put(o.Window, o.Rule.Slot, to);
            else WindowTools.MoveToMonitor(o.Window, on, to, false);
            // Maximising also activates. If you're busy in another window, stay there.
            if (front != IntPtr.Zero && front != o.Window && Native.GetForegroundWindow() == o.Window) Native.SetForegroundWindow(front);
            return ok;
        }

        private static bool Report(Opening o, string what)
        {
            Log.Write(string.Format("app rule: {0} = {1}: {2}", o.Rule.App, o.Rule.Text, what));
            return true;
        }

        // The app's own window, not a dialog or a splash screen, and finished enough to be moved.
        private static bool IsReady(IntPtr hwnd)
        {
            return WindowTools.IsNormalWindow(hwnd) && (Native.GetWindowLong(hwnd, Native.GWL_STYLE) & Native.WS_THICKFRAME) != 0;
        }

        // Moving a window waits for its program, and one that's starting can be busy for seconds.
        private static bool Answers(IntPtr hwnd)
        {
            IntPtr result;
            return Native.SendMessageTimeout(hwnd, 0 /* WM_NULL */, IntPtr.Zero, IntPtr.Zero, Native.SMTO_ABORTIFHUNG, 20, out result) != IntPtr.Zero;
        }

        // Either button: they can be swapped.
        private static bool ButtonDown()
        {
            return Native.GetAsyncKeyState(1) < 0 || Native.GetAsyncKeyState(2) < 0;
        }

        // Of an app that's already open, some windows aren't "opening the app". Null = place it.
        private static string LeaveAlone(Opening o, Display on)
        {
            bool first = true;
            foreach (IntPtr w in known.Keys)
            {
                if (w != o.Window && WindowTools.IsNormalWindow(w) && ProcessNames.OfWindow(w) == o.Rule.App) { first = false; break; }
            }
            if (first) return null;
            if ((Native.GetWindowLong(o.Window, Native.GWL_EXSTYLE) & Native.WS_EX_TOPMOST) != 0) return "it's a window that stays on top";
            if (ButtonDown()) return "it's being dragged";
            Native.RECT r;
            Native.GetWindowRect(o.Window, out r);
            Native.POINT p;
            Native.GetCursorPos(out p);
            return WhyNot(r, p, on.Scale);
        }

        internal static string WhyNot(Native.RECT window, Native.POINT pointer, float scale)
        {
            if (window.Right - window.Left < 700 * scale) return "it's a small pop-up window";
            // A tab that was pulled out of a window is dropped with the pointer on its new tab strip.
            if (pointer.X >= window.Left && pointer.X < window.Right && pointer.Y >= window.Top && pointer.Y < window.Top + 48 * scale) return "it was dropped there";
            return null;
        }
    }
}
