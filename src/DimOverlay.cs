using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SuperHotKey
{
    // Dims every monitor except the one the pointer is on, with a see-through black layer that
    // ignores the mouse. Move the pointer to the other screen and the dimming follows. UI thread.
    internal static class DimOverlay
    {
        private static readonly Dictionary<string, DimForm> forms = new Dictionary<string, DimForm>(StringComparer.OrdinalIgnoreCase);
        private static System.Windows.Forms.Timer timer;
        private static int percent = 50;

        public static bool On
        {
            get { return timer != null; }
        }

        public static void SetPercent(int p)
        {
            percent = p;
            foreach (DimForm f in forms.Values) f.Opacity = p / 100.0;
        }

        public static void Toggle()
        {
            if (On)
            {
                Stop();
                TrayApp.Notify("Dimming: off");
                return;
            }
            using (new DpiScope())
            {
                if (Displays.All().Count < 2) { TrayApp.Notify(WindowTools.OneMonitor); return; }
            }
            timer = new System.Windows.Forms.Timer();
            timer.Interval = 120;
            timer.Tick += delegate { Follow(); };
            timer.Start();
            Follow();
            TrayApp.Notify("Dimming the other monitor");
        }

        public static void Stop()
        {
            if (timer == null) return;
            timer.Stop();
            timer.Dispose();
            timer = null;
            foreach (DimForm f in forms.Values) { f.Close(); f.Dispose(); }
            forms.Clear();
        }

        private static void Follow()
        {
            using (new DpiScope())
            {
                List<Display> all = Displays.All();
                Display active = Displays.AtCursor(all);
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Display d in all)
                {
                    string key = d.DeviceName;
                    seen.Add(key);
                    DimForm f;
                    if (!forms.TryGetValue(key, out f))
                    {
                        f = new DimForm(percent / 100.0);
                        forms[key] = f;
                    }
                    f.Place(d.Bounds, d != active);
                }
                // Monitors that went away.
                foreach (string key in new List<string>(forms.Keys))
                {
                    if (!seen.Contains(key)) { forms[key].Close(); forms[key].Dispose(); forms.Remove(key); }
                }
            }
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
