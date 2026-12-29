using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SuperHotKey
{
    // Part of a monitor that a window can be put in: "half 1", "third 3", "centre"...
    // A wide monitor is divided left to right and an upright one top to bottom, so the same
    // shortcut suits both.
    internal sealed class SnapSlot
    {
        public const string Expected = "expected half 1-2, third 1-3, two_thirds 1-2, quarter 1-4, centre, full, back, "
            + "or LEFT TOP WIDTH HEIGHT in percent of the screen (e.g. 10 0 80 100)";

        private string shape;
        private int part;        // from 0
        private double[] percent; // left, top, width, height, for a place of your own
        private double[] exact;  // left, top, right, bottom as fractions, for a saved layout

        public string Text;      // as in keys.ini; null for a saved layout

        public bool Full { get { return shape == "full"; } }

        // The same place again: to the pixel, or in proportion if the usable area has changed since.
        public static SnapSlot Exact(Native.RECT at, int width, int height)
        {
            SnapSlot s = new SnapSlot();
            s.exact = new[] { (double)at.Left / width, (double)at.Top / height, (double)at.Right / width, (double)at.Bottom / height };
            return s;
        }

        // Null if the text isn't a slot.
        public static SnapSlot Parse(string text)
        {
            SnapSlot s = Read(text);
            if (s != null) s.Text = string.Join(" ", text.ToLowerInvariant().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
            return s;
        }

        private static SnapSlot Read(string text)
        {
            string[] words = text.ToLowerInvariant().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            double[] numbers = new double[words.Length];
            bool[] isNumber = new bool[words.Length];
            for (int i = 0; i < words.Length; i++)
                isNumber[i] = double.TryParse(words[i], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out numbers[i]);

            SnapSlot s = new SnapSlot();
            if (words.Length == 4 && Array.TrueForAll(isNumber, delegate(bool b) { return b; }))
            {
                double left = numbers[0], top = numbers[1], width = numbers[2], height = numbers[3], most = 100.001;
                if (width < 5 || height < 5 || width > 100 || height > 100 || left + width > most || top + height > most) return null;
                s.percent = numbers;
                return s;
            }
            if (words.Length == 1 && (words[0] == "centre" || words[0] == "center" || words[0] == "full"))
            {
                s.shape = words[0] == "full" ? "full" : "centre";
                return s;
            }
            if (words.Length != 2 || !isNumber[1] || numbers[1] != Math.Floor(numbers[1])) return null;
            int parts = words[0] == "half" || words[0] == "two_thirds" ? 2 : words[0] == "third" ? 3 : words[0] == "quarter" ? 4 : 0;
            if (numbers[1] < 1 || numbers[1] > parts) return null;
            s.shape = words[0];
            s.part = (int)numbers[1] - 1;
            return s;
        }

        // The words for where a window is: a named slot if it's (nearly) in one, else in percent.
        internal static string Describe(Native.RECT frame, Native.RECT work)
        {
            foreach (string text in new[] { "half 1", "half 2", "third 1", "third 2", "third 3", "two_thirds 1", "two_thirds 2", "quarter 1", "quarter 2", "quarter 3", "quarter 4", "centre" })
            {
                Native.RECT r = Parse(text).In(work);
                if (Math.Abs(r.Left - frame.Left) <= 16 && Math.Abs(r.Top - frame.Top) <= 16 && Math.Abs(r.Right - frame.Right) <= 16 && Math.Abs(r.Bottom - frame.Bottom) <= 16) return text;
            }
            string left, top, width, height;
            Percent(frame.Left - work.Left, frame.Right - work.Left, work.Right - work.Left, out left, out width);
            Percent(frame.Top - work.Top, frame.Bottom - work.Top, work.Bottom - work.Top, out top, out height);
            return left + " " + top + " " + width + " " + height;
        }

        // To a tenth of a percent. The part that sticks out of the monitor is left out.
        private static void Percent(int from, int to, int whole, out string start, out string size)
        {
            int a = (int)Math.Round(1000.0 * Math.Max(0, from) / whole), b = (int)Math.Round(1000.0 * Math.Min(whole, to) / whole);
            a = Math.Min(a, 950);
            b = Math.Max(b, a + 50);
            start = (a / 10.0).ToString(CultureInfo.InvariantCulture);
            size = ((b - a) / 10.0).ToString(CultureInfo.InvariantCulture);
        }

        // Where it is on a monitor, given the monitor's area without the taskbar.
        public Native.RECT In(Native.RECT work)
        {
            if (exact != null) return Area(work, exact[0], exact[1], exact[2], exact[3]);
            if (percent != null)
                return Area(work, percent[0] / 100.0, percent[1] / 100.0, (percent[0] + percent[2]) / 100.0, (percent[1] + percent[3]) / 100.0);

            bool upright = work.Bottom - work.Top > work.Right - work.Left;
            double from = 0, to = 1;
            switch (shape)
            {
                case "half": from = part / 2.0; to = (part + 1) / 2.0; break;
                case "third": from = part / 3.0; to = (part + 1) / 3.0; break;
                case "two_thirds": from = part / 3.0; to = (part + 2) / 3.0; break;
                case "centre": from = 0.2; to = 0.8; break;
                case "quarter":
                    // Corners on a wide monitor. On an upright one they'd be too narrow: four strips.
                    if (!upright) return Area(work, part % 2 / 2.0, part / 2 / 2.0, (part % 2 + 1) / 2.0, (part / 2 + 1) / 2.0);
                    from = part / 4.0; to = (part + 1) / 4.0;
                    break;
            }
            return upright ? Area(work, 0, from, 1, to) : Area(work, from, 0, to, 1);
        }

        // Rounded edge by edge, so neighbouring slots meet exactly.
        private static Native.RECT Area(Native.RECT work, double left, double top, double right, double bottom)
        {
            Native.RECT r = new Native.RECT();
            r.Left = work.Left + (int)Math.Round((work.Right - work.Left) * left);
            r.Right = work.Left + (int)Math.Round((work.Right - work.Left) * right);
            r.Top = work.Top + (int)Math.Round((work.Bottom - work.Top) * top);
            r.Bottom = work.Top + (int)Math.Round((work.Bottom - work.Top) * bottom);
            return r;
        }
    }

    // Puts windows in slots, and back. UI thread.
    internal static class Snapper
    {
        private sealed class Snapped
        {
            public uint Pid;                // window handles are reused
            public SnapSlot Slot;
            public Native.RECT Placed;      // where it ended up
            public bool PlacedMaximized;
            public Native.RECT Before;      // where it was before it was snapped
            public IntPtr BeforeMonitor;
            public bool WasMaximized;
        }

        private static readonly Dictionary<IntPtr, Snapped> snapped = new Dictionary<IntPtr, Snapped>();

        // slot: null puts the active window back where it was.
        public static void SnapActive(SnapSlot slot)
        {
            IntPtr hwnd = Native.GetForegroundWindow();
            if (hwnd == IntPtr.Zero || WindowTools.IsShellWindow(hwnd) || IsStartOrSearch(hwnd)) return;
            if (Native.IsHungAppWindow(hwnd)) { TrayApp.Notify("That program isn't responding"); return; }
            using (new DpiScope())
            {
                List<Display> all = Displays.All();
                bool ok;
                if (slot != null) ok = Put(hwnd, slot, Displays.OfWindow(all, hwnd));
                else if (Find(hwnd) == null) { TrayApp.Notify("This window hasn't been snapped"); return; }
                else ok = Back(hwnd, all);
                if (!ok) TrayApp.Notify("Windows doesn't let this window be moved");
            }
        }

        // A snapped window that goes to another monitor takes the same slot there. False if it isn't in
        // a slot (any more); a maximised one is left to the caller too. Call inside a DpiScope.
        public static bool MoveTo(IntPtr hwnd, Display dst)
        {
            Snapped s = Find(hwnd);
            return s != null && s.Slot.Text != null && !Native.IsZoomed(hwnd) && StillThere(hwnd, s) && !Native.IsHungAppWindow(hwnd) && Put(hwnd, s.Slot, dst);
        }

        // The slot it was last put in; null = none.
        internal static SnapSlot SlotOf(IntPtr hwnd)
        {
            Snapped s = Find(hwnd);
            return s == null ? null : s.Slot;
        }

        // Call inside a DpiScope.
        internal static bool IsIn(IntPtr hwnd, SnapSlot slot, Display mon)
        {
            if (MonitorOf(hwnd) != mon.Handle) return false;
            if (Native.IsZoomed(hwnd)) return slot.Full;
            Snapped s = Find(hwnd);
            return s != null && s.Slot == slot && StillThere(hwnd, s);
        }

        // Call inside a DpiScope.
        internal static bool Put(IntPtr hwnd, SnapSlot slot, Display mon)
        {
            ForgetClosed();
            long style = Native.GetWindowLong(hwnd, Native.GWL_STYLE);
            bool maximized = Native.IsZoomed(hwnd);
            bool maximize = slot.Full && (style & Native.WS_MAXIMIZEBOX) != 0;
            bool elsewhere = MonitorOf(hwnd) != mon.Handle;
            if (maximize && maximized && !elsewhere) return true;

            // Snapped twice in a row: "back" still goes to where it was before the first time.
            Snapped s = Find(hwnd);
            bool again = s != null && StillThere(hwnd, s);

            if (maximized) Native.ShowWindow(hwnd, Native.SW_RESTORE);
            if (!again)
            {
                s = new Snapped();
                Native.GetWindowThreadProcessId(hwnd, out s.Pid);
                s.BeforeMonitor = MonitorOf(hwnd);
                s.Before = new WindowSpace(hwnd, s.BeforeMonitor).Window();
                s.WasMaximized = maximized;
            }

            // Windows maximises a window on the monitor it's on: first to the middle of the other one.
            Native.RECT place = maximize ? SnapSlot.Parse("centre").In(mon.Work) : slot.In(mon.Work);
            if ((!maximize || elsewhere) && !Place(hwnd, place, mon, (style & Native.WS_THICKFRAME) != 0))
            {
                if (maximized) Native.ShowWindow(hwnd, Native.SW_MAXIMIZE);
                return false;
            }
            if (maximize) Native.ShowWindow(hwnd, Native.SW_MAXIMIZE);
            s.Slot = slot;
            s.PlacedMaximized = maximize;
            s.Placed = new WindowSpace(hwnd, MonitorOf(hwnd)).Window();
            snapped[hwnd] = s;
            return true;
        }

        internal static bool Back(IntPtr hwnd, List<Display> all)
        {
            Snapped s = Find(hwnd);
            if (s == null) return false;
            if (Native.IsZoomed(hwnd)) Native.ShowWindow(hwnd, Native.SW_RESTORE);

            Native.RECT r = s.Before;
            Display mon = all.Find(delegate(Display d) { return d.Handle == s.BeforeMonitor && WindowTools.Overlap(r, d.Work) > 0; });
            if (mon == null)
            {
                // That monitor is off now, or somewhere else: the middle of the one it's on.
                mon = Displays.OfWindow(all, hwnd);
                int width = r.Right - r.Left, height = r.Bottom - r.Top;
                r.Left = Math.Max(mon.Work.Left, (mon.Work.Left + mon.Work.Right - width) / 2);
                r.Top = Math.Max(mon.Work.Top, (mon.Work.Top + mon.Work.Bottom - height) / 2);
                r.Right = r.Left + width;
                r.Bottom = r.Top + height;
            }
            // Twice: on a monitor with other scaling, many apps resize themselves after the first.
            WindowSpace space = new WindowSpace(hwnd, mon.Handle);
            if (!space.Move(r, true)) return false;
            space.Move(r, true);
            if (s.WasMaximized) Native.ShowWindow(hwnd, Native.SW_MAXIMIZE);
            snapped.Remove(hwnd);
            return true;
        }

        private static bool Place(IntPtr hwnd, Native.RECT slot, Display mon, bool resizable)
        {
            Native.RECT work = mon.Work, window, frame;
            WindowSpace target = new WindowSpace(hwnd, mon.Handle);
            // Windows 10 and 11 draw the frame a few pixels inside the window; that border depends on the
            // monitor's scaling, so on another monitor the first try can be slightly off.
            for (int i = 0; i < 3; i++)
            {
                Measure(hwnd, out window, out frame);
                Native.RECT want = slot;
                if (!resizable)
                {
                    int w = frame.Right - frame.Left, h = frame.Bottom - frame.Top;
                    want.Left = Within(slot.Left + (slot.Right - slot.Left - w) / 2, w, work.Left, work.Right);
                    want.Top = Within(slot.Top + (slot.Bottom - slot.Top - h) / 2, h, work.Top, work.Bottom);
                    want.Right = want.Left + w;
                    want.Bottom = want.Top + h;
                }
                if (frame.Equals(want)) return true;
                want.Left -= frame.Left - window.Left;
                want.Top -= frame.Top - window.Top;
                want.Right += window.Right - frame.Right;
                want.Bottom += window.Bottom - frame.Bottom;
                if (!target.Move(want, resizable)) return false;
            }

            // Some apps have a smallest size that's bigger than the slot: keep all of it on this monitor.
            Measure(hwnd, out window, out frame);
            int dx = Within(frame.Left, frame.Right - frame.Left, work.Left, work.Right) - frame.Left;
            int dy = Within(frame.Top, frame.Bottom - frame.Top, work.Top, work.Bottom) - frame.Top;
            if (dx != 0 || dy != 0)
            {
                window.Left += dx;
                window.Top += dy;
                target.Move(window, false);
            }
            return true;
        }

        private static IntPtr MonitorOf(IntPtr hwnd)
        {
            return Native.MonitorFromWindow(hwnd, Native.MONITOR_DEFAULTTONEAREST);
        }

        // Windows gives a program that leaves scaling to it other coordinates than the real pixels, on
        // each monitor in its own way, and converts them corner by corner. So when a window sticks out
        // over the next monitor, as the invisible border of a snapped one does, it comes out far too big.
        // This converts everything from one monitor, in the window's own coordinates.
        private sealed class WindowSpace
        {
            private readonly IntPtr hwnd, context;
            private readonly Native.RECT real, own; // the monitor in pixels, and as the window sees it

            public WindowSpace(IntPtr hwnd, IntPtr monitor)
            {
                this.hwnd = hwnd;
                context = Native.GetWindowDpiAwarenessContext(hwnd);
                real = MonitorRect(monitor);
                using (new DpiScope(context)) own = MonitorRect(monitor);
            }

            public Native.RECT Window()
            {
                Native.RECT r;
                using (new DpiScope(context)) Native.GetWindowRect(hwnd, out r);
                return Convert(r, own, real);
            }

            public bool Move(Native.RECT to, bool resize)
            {
                Native.RECT r = Convert(to, real, own);
                uint flags = Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | (resize ? 0 : Native.SWP_NOSIZE);
                using (new DpiScope(context))
                    return Native.SetWindowPos(hwnd, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, flags);
            }

            private static Native.RECT MonitorRect(IntPtr monitor)
            {
                Native.MONITORINFO info = new Native.MONITORINFO();
                info.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MONITORINFO));
                Native.GetMonitorInfo(monitor, ref info);
                return info.rcMonitor;
            }

            private static Native.RECT Convert(Native.RECT r, Native.RECT from, Native.RECT to)
            {
                if (from.Equals(to) || from.Right <= from.Left) return r;
                double scale = (double)(to.Right - to.Left) / (from.Right - from.Left);
                r.Left = to.Left + (int)Math.Round((r.Left - from.Left) * scale);
                r.Right = to.Left + (int)Math.Round((r.Right - from.Left) * scale);
                r.Top = to.Top + (int)Math.Round((r.Top - from.Top) * scale);
                r.Bottom = to.Top + (int)Math.Round((r.Bottom - from.Top) * scale);
                return r;
            }
        }

        // The part of the window you can see. Call inside a DpiScope.
        internal static Native.RECT FrameOf(IntPtr hwnd)
        {
            Native.RECT window, frame;
            Measure(hwnd, out window, out frame);
            return frame;
        }

        // The window, and the part of it you can see (without the invisible resize border).
        private static void Measure(IntPtr hwnd, out Native.RECT window, out Native.RECT frame)
        {
            window = new WindowSpace(hwnd, MonitorOf(hwnd)).Window();
            if (Native.DwmGetWindowRect(hwnd, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out frame, 16) != 0) frame = window;
        }

        private static int Within(int start, int size, int min, int max)
        {
            return Math.Max(min, Math.Min(start, max - size));
        }

        private static Snapped Find(IntPtr hwnd)
        {
            Snapped s;
            uint pid;
            Native.GetWindowThreadProcessId(hwnd, out pid);
            return snapped.TryGetValue(hwnd, out s) && s.Pid == pid ? s : null;
        }

        // Not moved or resized since. Some apps adjust their size a little themselves (a terminal, to
        // whole characters).
        private static bool StillThere(IntPtr hwnd, Snapped s)
        {
            bool maximized = Native.IsZoomed(hwnd);
            if (maximized || s.PlacedMaximized) return maximized && s.PlacedMaximized;
            Native.RECT r = new WindowSpace(hwnd, MonitorOf(hwnd)).Window();
            return Math.Abs(r.Left - s.Placed.Left) <= 24 && Math.Abs(r.Top - s.Placed.Top) <= 24
                && Math.Abs(r.Right - s.Placed.Right) <= 24 && Math.Abs(r.Bottom - s.Placed.Bottom) <= 24;
        }

        private static void ForgetClosed()
        {
            foreach (IntPtr w in new List<IntPtr>(snapped.Keys))
            {
                if (!Native.IsWindow(w)) snapped.Remove(w);
            }
        }

        private static bool IsStartOrSearch(IntPtr hwnd)
        {
            StringBuilder sb = new StringBuilder(64);
            Native.GetClassName(hwnd, sb, sb.Capacity);
            return sb.ToString() == "Windows.UI.Core.CoreWindow";
        }
    }
}
