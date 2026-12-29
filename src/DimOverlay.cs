using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SuperHotKey
{
    // Dims every monitor except the one the pointer is on, with a see-through black layer that
    // ignores the mouse. Move the pointer to the other screen and the dimming follows. A monitor
    // showing a game or a video full screen stays bright. UI thread.
    internal static class DimOverlay
    {
        private static readonly Dictionary<string, DimForm> forms = new Dictionary<string, DimForm>(StringComparer.OrdinalIgnoreCase);
        private static System.Windows.Forms.Timer timer;
        private static int percent = 50; // how much darker: 0 = no change, 100 = black
        private static bool preview;     // on only while the amount is being chosen

        private const int FollowEvery = 120, LookEvery = 480, StayBright = 1500; // ms
        private static readonly Dictionary<string, int> fullSeen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); // when it was last full screen
        private static string lastActive;
        private static int lastLook;

        // Replaced in tests.
        internal static Func<List<Display>, Dictionary<IntPtr, string>> FindFullScreen = FullScreen.Find;

        public static bool On
        {
            get { return timer != null; }
        }

        public static int Percent
        {
            get { return percent; }
        }

        public static void SetPercent(int p)
        {
            percent = p;
            foreach (DimForm f in forms.Values) f.Opacity = Darkness(p);
        }

        // Never quite 1: a form then stops being see-through to Windows and keeps its old darkness.
        // This is black too (254 of 255).
        internal static double Darkness(int p)
        {
            return Math.Min(p / 100.0, 0.998);
        }

        // While the amount is chosen in the panel, show it. Caps+I meanwhile keeps it on.
        public static void Preview(int p)
        {
            SetPercent(p);
            if (On) return;
            preview = true;
            Start();
        }

        public static void EndPreview()
        {
            if (preview) Stop();
        }

        public static void Toggle()
        {
            Set(!On || preview);
        }

        public static void Set(bool on)
        {
            if (!on)
            {
                Stop();
                TrayApp.Notify("Dimming: off");
                return;
            }
            using (new DpiScope())
            {
                if (Displays.All().Count < 2) { TrayApp.Notify(WindowTools.OneMonitor); return; }
            }
            preview = false;
            if (!On) Start();
            List<string> bright = Follow();
            TrayApp.Notify(bright.Count == 0 ? "Dimming the other monitor by " + percent + "%" : "Dimming: on, except " + string.Join(" and ", bright.ToArray()) + " (full screen)");
        }

        private static void Start()
        {
            timer = new System.Windows.Forms.Timer();
            timer.Interval = FollowEvery;
            timer.Tick += delegate { Follow(); };
            timer.Start();
            Follow();
        }

        public static void Stop()
        {
            preview = false;
            if (timer == null) return;
            timer.Stop();
            timer.Dispose();
            timer = null;
            foreach (DimForm f in forms.Values) { f.Close(); f.Dispose(); }
            forms.Clear();
            Reset();
        }

        internal static void Reset()
        {
            fullSeen.Clear();
            lastActive = null; // look at once next time
        }

        // Which monitors to dim now.
        internal static List<Display> ToDim(List<Display> all, Display active, int now)
        {
            // Also when the pointer has just left a monitor: a video there mustn't go dark for a moment.
            string id = active == null ? "" : active.Id;
            if (id != lastActive || unchecked(now - lastLook) >= LookEvery)
            {
                lastActive = id;
                lastLook = now;
                Dictionary<IntPtr, string> full = FindFullScreen(all);
                foreach (Display d in all)
                {
                    string program;
                    if (!full.TryGetValue(d.Handle, out program)) continue;
                    if (!fullSeen.ContainsKey(d.Id)) Log.Write(string.Format("dimming: {0} stays bright, {1} is full screen", d.Name, program));
                    fullSeen[d.Id] = now;
                }
            }
            List<Display> dim = new List<Display>();
            foreach (Display d in all)
            {
                // Not at the first look without it: no flicker while windows change places.
                int seen;
                if (fullSeen.TryGetValue(d.Id, out seen))
                {
                    if (unchecked(now - seen) < StayBright) continue;
                    fullSeen.Remove(d.Id);
                }
                if (d != active) dim.Add(d);
            }
            return dim;
        }

        // Returns the other monitors that stay bright.
        private static List<string> Follow()
        {
            List<string> bright = new List<string>();
            using (new DpiScope())
            {
                List<Display> all = Displays.All();
                Display active = Displays.AtCursor(all);
                List<Display> dim = ToDim(all, active, Environment.TickCount);
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Display d in all)
                {
                    string key = d.DeviceName;
                    seen.Add(key);
                    DimForm f;
                    if (!forms.TryGetValue(key, out f))
                    {
                        f = new DimForm(Darkness(percent));
                        forms[key] = f;
                    }
                    f.Place(d.Bounds, dim.Contains(d));
                    if (d != active && !dim.Contains(d)) bright.Add(d.Name);
                }
                // Monitors that went away.
                foreach (string key in new List<string>(forms.Keys))
                {
                    if (!seen.Contains(key)) { forms[key].Close(); forms[key].Dispose(); forms.Remove(key); }
                }
            }
            return bright;
        }

        private sealed class DimForm : Form
        {
            private bool shown;
            private Native.RECT placed;

            public DimForm(double opacity)
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                BackColor = Color.Black;
                Opacity = opacity;
                Text = "SuperHotKey dim";
                using (new DpiScope())
                {
                    IntPtr h = Handle; // physical-pixel window
                }
            }

            protected override bool ShowWithoutActivation
            {
                get { return true; }
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    // TOOLWINDOW | TOPMOST | TRANSPARENT (click-through) | LAYERED | NOACTIVATE
                    cp.ExStyle |= 0x80 | 0x08 | 0x20 | 0x80000 | 0x08000000;
                    return cp;
                }
            }

            // Called inside a DpiScope.
            public void Place(Native.RECT r, bool dim)
            {
                if (!dim)
                {
                    if (shown) { Native.ShowWindow(Handle, Native.SW_HIDE); shown = false; }
                    return;
                }
                bool moved = r.Left != placed.Left || r.Top != placed.Top || r.Right != placed.Right || r.Bottom != placed.Bottom;
                if (moved || !shown)
                {
                    Native.SetWindowPos(Handle, Native.HWND_TOPMOST, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, Native.SWP_NOACTIVATE);
                    placed = r;
                }
                if (!shown) { Native.ShowWindow(Handle, Native.SW_SHOWNOACTIVATE); shown = true; }
            }
        }
    }
}
