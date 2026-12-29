using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace SuperHotKey
{
    // Windows sometimes stops keeping room for a taskbar that's in plain view, for example when the
    // monitors come on again and another program provides the taskbar. Maximised windows then cover it.
    // This notices that and gives the taskbar its room back. UI thread.
    internal static class TaskbarSpace
    {
        private const int LookMs = 3000;            // two looks in a row have to agree
        private const int Most = 5, PerMs = 600000; // more repairs than this in 10 minutes: something undoes them

        // Replaced in tests.
        internal static Func<List<Native.RECT>> Taskbars = FindTaskbars;

        private static System.Windows.Forms.Timer timer;
        private static string before;               // what was wrong at the last look
        private static readonly List<int> repairs = new List<int>();

        public static void Apply(Config c)
        {
            Stop();
            if (!c.TaskbarSpace) return;
            timer = new System.Windows.Forms.Timer();
            timer.Interval = LookMs;
            timer.Tick += delegate { Look(); };
            timer.Start();
        }

        public static void Stop()
        {
            if (timer != null) timer.Dispose();
            timer = null;
            before = null;
            repairs.Clear();
        }

        internal static void Look()
        {
            using (new DpiScope())
            {
                List<Native.RECT> bars = Taskbars();
                List<KeyValuePair<Display, Native.RECT>> wrong = new List<KeyValuePair<Display, Native.RECT>>();
                string now = "";
                if (bars.Count > 0)
                {
                    foreach (Display d in Displays.All())
                    {
                        foreach (Native.RECT bar in bars)
                        {
                            Native.RECT room;
                            if (!Missing(d.Bounds, d.Work, bar, out room)) continue;
                            wrong.Add(new KeyValuePair<Display, Native.RECT>(d, room));
                            now += string.Format("{0} {1},{2},{3},{4};", d.Name, room.Left, room.Top, room.Right, room.Bottom);
                        }
                    }
                }
                bool again = now.Length > 0 && now == before;
                before = now;
                if (!again) return;
                before = null;

                int time = Environment.TickCount;
                repairs.RemoveAll(delegate(int t) { return unchecked(time - t) > PerMs; });
                if (repairs.Count >= Most)
                {
                    Log.Write("taskbar: something keeps taking its room away, so it's left alone until the settings are reloaded");
                    if (timer != null) timer.Stop();
                    return;
                }
                repairs.Add(time);
                foreach (KeyValuePair<Display, Native.RECT> w in wrong) Repair(w.Key, w.Value);
            }
        }

        // True if the taskbar takes up one edge of this screen and Windows keeps no room for it at all.
        // room: the usable area as it should be.
        internal static bool Missing(Native.RECT screen, Native.RECT work, Native.RECT bar, out Native.RECT room)
        {
            room = work;
            int wide = bar.Right - bar.Left, tall = bar.Bottom - bar.Top;
            bool across = Near(bar.Left, screen.Left) && Near(bar.Right, screen.Right) && tall >= 16 && tall * 4 < screen.Bottom - screen.Top;
            bool down = Near(bar.Top, screen.Top) && Near(bar.Bottom, screen.Bottom) && wide >= 16 && wide * 4 < screen.Right - screen.Left;
            if (across && Near(bar.Bottom, screen.Bottom) && work.Bottom == screen.Bottom) room.Bottom = bar.Top;
            else if (across && Near(bar.Top, screen.Top) && work.Top == screen.Top) room.Top = bar.Bottom;
            else if (down && Near(bar.Right, screen.Right) && work.Right == screen.Right) room.Right = bar.Left;
            else if (down && Near(bar.Left, screen.Left) && work.Left == screen.Left) room.Left = bar.Right;
            else return false;
            return true;
        }

        private static bool Near(int a, int b)
        {
            return Math.Abs(a - b) <= 2;
        }

        private static void Repair(Display d, Native.RECT room)
        {
            if (!Native.SystemParametersInfo(Native.SPI_SETWORKAREA, 0, ref room, 0))
            {
                Log.Write(string.Format("taskbar: can't give it room on {0}, error {1}", d.Name, Marshal.GetLastWin32Error()));
                return;
            }
            // Tells the other programs, without waiting for them.
            Native.SendNotifyMessage(Native.HWND_BROADCAST, Native.WM_SETTINGCHANGE, new IntPtr(Native.SPI_SETWORKAREA), IntPtr.Zero);

            // Windows that were already maximised stay as they are: make them smaller by the taskbar, still maximised.
            int moved = 0;
            List<Display> all = Displays.All();
            foreach (IntPtr hwnd in WindowTools.NormalWindows())
            {
                if (!Native.IsZoomed(hwnd) || Native.IsIconic(hwnd) || Displays.OfWindow(all, hwnd).Id != d.Id || FullScreen.Is(hwnd, d)) continue;
                Native.RECT f = Snapper.FrameOf(hwnd), r;
                if (!FullScreen.Covers(f, d.Bounds) || !WindowTools.Answers(hwnd, 200)) continue;
                Native.GetWindowRect(hwnd, out r);
                r.Left += room.Left - d.Work.Left;
                r.Top += room.Top - d.Work.Top;
                r.Right += room.Right - d.Work.Right;
                r.Bottom += room.Bottom - d.Work.Bottom;
                if (Native.SetWindowPos(hwnd, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE)) moved++;
            }
            Log.Write(string.Format("taskbar: Windows kept no room for it on {0}. Repaired; {1} maximised window{2} moved off it", d.Name, moved, moved == 1 ? "" : "s"));
        }

        // The taskbars you can see. None if they hide by themselves.
        private static List<Native.RECT> FindTaskbars()
        {
            List<Native.RECT> result = new List<Native.RECT>();
            Native.APPBARDATA a = new Native.APPBARDATA();
            a.cbSize = (uint)Marshal.SizeOf(typeof(Native.APPBARDATA));
            if ((Native.SHAppBarMessage(Native.ABM_GETSTATE, ref a).ToInt64() & Native.ABS_AUTOHIDE) != 0) return result;
            foreach (string name in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
            {
                IntPtr h = IntPtr.Zero;
                while ((h = Native.FindWindowEx(IntPtr.Zero, h, name, null)) != IntPtr.Zero)
                {
                    Native.RECT r;
                    if (Native.IsWindowVisible(h) && Native.GetWindowRect(h, out r)) result.Add(r);
                }
            }
            return result;
        }
    }
}
