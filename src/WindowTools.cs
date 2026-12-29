using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SuperHotKey
{
    // Window and monitor actions. UI thread.
    internal static class WindowTools
    {
        // ================= starting programs =================

        // False (and a message) if it couldn't be started.
        public static bool Start(string target, string arguments)
        {
            // Running as admin: start it through Explorer, so it gets normal rights. If that
            // fails, don't start it at all: starting it directly would give it admin rights, and
            // keys.ini (which names what to start) can be changed without admin rights.
            if (ShellLauncher.IsElevated)
            {
                if (ShellLauncher.TryStart(Environment.ExpandEnvironmentVariables(target),
                        Environment.ExpandEnvironmentVariables(arguments ?? ""), 1 /* SW_SHOWNORMAL */))
                    return true;
                Log.Write(string.Format("Not started (running as admin, and Explorer couldn't start it with normal rights): {0}", WithoutQuery(target)));
                TrayApp.Notify("Not started: SuperHotKey runs as admin and Explorer couldn't start it normally");
                return false;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Environment.ExpandEnvironmentVariables(target));
                if (!string.IsNullOrEmpty(arguments)) psi.Arguments = Environment.ExpandEnvironmentVariables(arguments);
                psi.UseShellExecute = true;
                Process.Start(psi);
                return true;
            }
            catch (Exception e)
            {
                Log.Write(string.Format("Could not start '{0}': {1}", WithoutQuery(target), e.Message));
                TrayApp.Notify(string.Format("Could not start {0}: {1}", WithoutQuery(target), e.Message));
                return false;
            }
        }

        // A web address without its search text: what you selected doesn't belong in the log.
        private static string WithoutQuery(string target)
        {
            int q = target.IndexOf('?');
            return q > 0 && target.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? target.Substring(0, q) : target;
        }

        // Activates the app's window. If one of its windows is already active, activates its
        // next window (so pressing again cycles). If the app has no window, starts it.
        public static void FocusOrStart(string processName, string target, string arguments)
        {
            List<IntPtr> windows = AppWindows(processName);
            if (windows.Count == 0)
            {
                Start(target, arguments);
                return;
            }
            IntPtr fg = Native.GetForegroundWindow();
            if (windows.Contains(fg))
            {
                if (windows.Count > 1) Activate(windows[windows.Count - 1]);
                else TrayApp.Notify("Already in front (it has only one window)");
                return;
            }
            Activate(windows[0]);
        }

        // Window Hopper: the next window of the app in front (Chrome window 1 -> 2 -> 3 -> 1).
        public static void HopWithinApp()
        {
            IntPtr fg = Native.GetForegroundWindow();
            string name = fg == IntPtr.Zero ? null : ProcessNames.OfWindow(fg);
            if (name == null) return;
            List<IntPtr> windows = AppWindows(name);
            // Windows are in z-order (front first): the back-most one is the next to show.
            if (windows.Count > 1) Activate(windows[windows.Count - 1]);
            else TrayApp.Notify("This app has only one window");
        }

        // Brings a window to the front. Windows often refuses a background program this (the
        // taskbar button just flashes), so each step is checked and the next trick tried.
        public static void Activate(IntPtr hwnd)
        {
            if (Native.IsIconic(hwnd)) Native.ShowWindow(hwnd, Native.SW_RESTORE);
            Input.Mask();
            Native.SetForegroundWindow(hwnd);
            if (Native.GetForegroundWindow() == hwnd) return;

            // Borrow the foreground thread's input state.
            uint pid;
            uint fgThread = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
            uint me = Native.GetCurrentThreadId();
            if (fgThread != 0 && fgThread != me && Native.AttachThreadInput(me, fgThread, true))
            {
                Native.BringWindowToTop(hwnd);
                Native.SetForegroundWindow(hwnd);
                Native.AttachThreadInput(me, fgThread, false);
            }
            if (Native.GetForegroundWindow() == hwnd) return;

            // Last resort: Windows always allows the switch while Alt is held. The unused key
            // in between stops the Alt release from opening the window's menu bar.
            Input.Key(VK.LAlt, true);
            Native.SetForegroundWindow(hwnd);
            Input.Mask();
            Input.Key(VK.LAlt, false);
            if (Native.GetForegroundWindow() != hwnd) Log.Write("Could not bring a window to the front: " + (ProcessNames.OfWindow(hwnd) ?? "?"));
        }

        // ================= finding windows =================

        // Top-level, visible, ordinary windows (what Alt+Tab shows), front first.
        public static List<IntPtr> NormalWindows()
        {
            List<IntPtr> result = new List<IntPtr>();
            Native.EnumWindows(delegate(IntPtr hwnd, IntPtr lParam)
            {
                if (IsNormalWindow(hwnd) && !IsShellWindow(hwnd)) result.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            return result;
        }

        // The app's windows, front first.
        private static List<IntPtr> AppWindows(string processName)
        {
            List<IntPtr> result = new List<IntPtr>();
            Dictionary<uint, bool> matches = new Dictionary<uint, bool>();
            foreach (IntPtr hwnd in NormalWindows())
            {
                uint pid;
                Native.GetWindowThreadProcessId(hwnd, out pid);
                bool match;
                if (!matches.TryGetValue(pid, out match))
                {
                    match = string.Equals(ProcessNames.Of(pid), processName, StringComparison.OrdinalIgnoreCase);
                    matches[pid] = match;
                }
                if (match) result.Add(hwnd);
            }
            return result;
        }

        internal static bool IsNormalWindow(IntPtr hwnd)
        {
            if (!Native.IsWindowVisible(hwnd)) return false;
            if (Native.GetWindow(hwnd, Native.GW_OWNER) != IntPtr.Zero) return false;
            if ((Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE) & Native.WS_EX_TOOLWINDOW) != 0) return false;
            if (Native.GetWindowTextLength(hwnd) == 0) return false;
            int cloaked;
            if (Native.DwmGetWindowAttribute(hwnd, Native.DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0) return false;
            return true;
        }

        // Moving a window waits for its program, so ask first whether it's listening.
        internal static bool Answers(IntPtr hwnd, uint ms)
        {
            IntPtr result;
            return Native.SendMessageTimeout(hwnd, 0 /* WM_NULL */, IntPtr.Zero, IntPtr.Zero, Native.SMTO_ABORTIFHUNG, ms, out result) != IntPtr.Zero;
        }

        // The desktop and the taskbar must not be made topmost or moved.
        internal static bool IsShellWindow(IntPtr hwnd)
        {
            StringBuilder sb = new StringBuilder(64);
            Native.GetClassName(hwnd, sb, sb.Capacity);
            string c = sb.ToString();
            return c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd";
        }

        public static string TitleOf(IntPtr hwnd)
        {
            StringBuilder sb = new StringBuilder(256);
            Native.GetWindowText(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        // ================= moving windows between monitors =================

        public const string OneMonitor = "Only one monitor is on";

        public static void MoveToNextMonitor()
        {
            IntPtr hwnd = Native.GetForegroundWindow();
            if (hwnd == IntPtr.Zero || IsShellWindow(hwnd)) return;
            using (new DpiScope())
            {
                List<Display> all = Displays.All();
                if (all.Count < 2) { TrayApp.Notify(OneMonitor); return; }
                Display src = Displays.OfWindow(all, hwnd);
                MoveToMonitor(hwnd, src, Displays.Next(all, src), false);
            }
        }

        // Swap: the active window and the front window on the other monitor change places.
        // all = every window moves to the next monitor (with two monitors: the screens swap).
        public static void Swap(bool all)
        {
            using (new DpiScope())
            {
                List<Display> displays = Displays.All();
                if (displays.Count < 2) { TrayApp.Notify(OneMonitor); return; }
                List<IntPtr> windows = NormalWindows();
                if (all)
                {
                    int moved = 0;
                    // Back to front, so the window that was in front ends up in front.
                    for (int i = windows.Count - 1; i >= 0; i--)
                    {
                        IntPtr w = windows[i];
                        if (Native.IsIconic(w)) continue;
                        Display src = Displays.OfWindow(displays, w);
                        MoveToMonitor(w, src, Displays.Next(displays, src), true);
                        moved++;
                    }
                    TrayApp.Notify(moved == 0 ? "No windows to swap" : "Swapped the screens");
                    return;
                }

                IntPtr active = Native.GetForegroundWindow();
                if (active == IntPtr.Zero || IsShellWindow(active) || !windows.Contains(active)) return;
                Display from = Displays.OfWindow(displays, active);
                Display to = Displays.Next(displays, from);
                IntPtr other = IntPtr.Zero;
                foreach (IntPtr w in windows)
                {
                    if (w != active && !Native.IsIconic(w) && Displays.OfWindow(displays, w) == to) { other = w; break; }
                }
                MoveToMonitor(active, from, to, true);
                if (other != IntPtr.Zero) MoveToMonitor(other, to, from, true);
            }
        }

        // Moves a window to another monitor, keeping its relative position. proportional: also
        // keep its relative size (a window filling half one screen fills half the other);
        // otherwise keep its size, made smaller only if it doesn't fit. A snapped window takes the
        // same slot on the other monitor instead. Call inside a DpiScope.
        internal static void MoveToMonitor(IntPtr hwnd, Display src, Display dst, bool proportional)
        {
            if (src == dst || Snapper.MoveTo(hwnd, dst)) return;
            bool maximized = Native.IsZoomed(hwnd);
            if (maximized) Native.ShowWindow(hwnd, Native.SW_RESTORE);

            Native.RECT w;
            Native.GetWindowRect(hwnd, out w);
            Native.RECT s = src.Work, d = dst.Work;
            int sw = s.Right - s.Left, sh = s.Bottom - s.Top, dw = d.Right - d.Left, dh = d.Bottom - d.Top;
            int width = w.Right - w.Left, height = w.Bottom - w.Top;
            if (proportional)
            {
                width = Scale(width, sw, dw);
                height = Scale(height, sh, dh);
            }
            width = Math.Min(width, dw);
            height = Math.Min(height, dh);
            int x = d.Left + Scale(w.Left - s.Left, sw, dw);
            int y = d.Top + Scale(w.Top - s.Top, sh, dh);
            x = Math.Max(d.Left, Math.Min(x, d.Right - width));
            y = Math.Max(d.Top, Math.Min(y, d.Bottom - height));

            uint flags = Native.SWP_NOZORDER | Native.SWP_NOACTIVATE;
            Native.SetWindowPos(hwnd, IntPtr.Zero, x, y, width, height, flags);
            // Moving to a monitor with other scaling makes many apps resize themselves;
            // setting the size a second time makes it stick.
            Native.SetWindowPos(hwnd, IntPtr.Zero, x, y, width, height, flags);

            if (maximized) Native.ShowWindow(hwnd, Native.SW_MAXIMIZE);
        }

        private static int Scale(int value, int from, int to)
        {
            if (from <= 0) return 0;
            return (int)((long)value * to / from);
        }

        // Rescue: brings back windows that are entirely or mostly off every screen
        // (after a monitor slept, was unplugged or changed resolution).
        public static void RescueWindows()
        {
            using (new DpiScope())
            {
                List<Display> all = Displays.All();
                Display primary = all.Find(delegate(Display m) { return m.Primary; }) ?? all[0];
                int moved = 0;
                foreach (IntPtr hwnd in NormalWindows())
                {
                    if (Native.IsIconic(hwnd) || Native.IsZoomed(hwnd)) continue;
                    Native.RECT r;
                    if (Native.DwmGetWindowRect(hwnd, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out r, 16) != 0) Native.GetWindowRect(hwnd, out r);
                    long area = (long)Math.Max(1, r.Right - r.Left) * Math.Max(1, r.Bottom - r.Top);
                    long visible = 0;
                    foreach (Display m in all) visible += Overlap(r, m.Work);
                    if (visible * 2 >= area) continue; // at least half is on a screen

                    Native.RECT d = primary.Work;
                    int width = Math.Min(r.Right - r.Left, d.Right - d.Left);
                    int height = Math.Min(r.Bottom - r.Top, d.Bottom - d.Top);
                    int x = d.Left + (d.Right - d.Left - width) / 2;
                    int y = d.Top + (d.Bottom - d.Top - height) / 2;
                    Native.SetWindowPos(hwnd, IntPtr.Zero, x, y, width, height, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
                    moved++;
                }
                TrayApp.Notify(moved == 0 ? "No lost windows" : string.Format("Brought back {0} window{1}", moved, moved == 1 ? "" : "s"));
            }
        }

        internal static long Overlap(Native.RECT a, Native.RECT b)
        {
            int w = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left);
            int h = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
            return w > 0 && h > 0 ? (long)w * h : 0;
        }

        // ================= one monitor at a time =================

        private static readonly Dictionary<IntPtr, List<IntPtr>> minimizedByUs = new Dictionary<IntPtr, List<IntPtr>>();

        // Minimises every window on the monitor under the pointer. Pressed again while that
        // monitor is still empty, it brings them back.
        public static void MinimizeMonitor()
        {
            using (new DpiScope())
            {
                List<Display> all = Displays.All();
                Display mon = Displays.AtCursor(all);
                List<IntPtr> visible = new List<IntPtr>();
                foreach (IntPtr w in NormalWindows())
                {
                    if (!Native.IsIconic(w) && Displays.OfWindow(all, w) == mon) visible.Add(w);
                }

                List<IntPtr> earlier;
                if (visible.Count == 0 && minimizedByUs.TryGetValue(mon.Handle, out earlier))
                {
                    minimizedByUs.Remove(mon.Handle);
                    // Back to front, so the window that was in front ends up in front.
                    for (int i = earlier.Count - 1; i >= 0; i--)
                    {
                        if (Native.IsWindow(earlier[i]) && Native.IsIconic(earlier[i])) Native.ShowWindow(earlier[i], Native.SW_RESTORE);
                    }
                    return;
                }
                if (visible.Count == 0) return;
                foreach (IntPtr w in visible) Native.ShowWindow(w, Native.SW_SHOWMINNOACTIVE);
                minimizedByUs[mon.Handle] = visible;
            }
        }

        // Moves the pointer to the same relative spot on the next monitor.
        public static void JumpPointer()
        {
            using (new DpiScope())
            {
                List<Display> all = Displays.All();
                if (all.Count < 2) { TrayApp.Notify(OneMonitor); return; }
                Native.POINT p;
                Native.GetCursorPos(out p);
                Display src = Displays.AtCursor(all);
                Display dst = Displays.Next(all, src);
                int x = dst.Bounds.Left + Scale(p.X - src.Bounds.Left, src.Width, dst.Width);
                int y = dst.Bounds.Top + Scale(p.Y - src.Bounds.Top, src.Height, dst.Height);
                Native.SetCursorPos(x, y);
            }
        }

        // The windows on the monitor under the pointer, as a menu (Alt+Tab for one monitor).
        public static void ShowMonitorWindows(IHost host)
        {
            List<IntPtr> windows = new List<IntPtr>();
            Display mon;
            using (new DpiScope())
            {
                List<Display> all = Displays.All();
                mon = Displays.AtCursor(all);
                foreach (IntPtr w in NormalWindows())
                {
                    if (Displays.OfWindow(all, w) == mon) windows.Add(w);
                }
            }
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.ShowImageMargin = false;
            ToolStripMenuItem header = new ToolStripMenuItem(string.Format("Windows on monitor {0}", mon.Number));
            header.Enabled = false;
            menu.Items.Add(header);
            if (windows.Count == 0)
            {
                ToolStripMenuItem none = new ToolStripMenuItem("(none)");
                none.Enabled = false;
                menu.Items.Add(none);
            }
            for (int i = 0; i < windows.Count; i++)
            {
                IntPtr hwnd = windows[i];
                string title = TitleOf(hwnd);
                if (title.Length > 70) title = title.Substring(0, 69) + "\u2026";
                string prefix = i < 9 ? "&" + (i + 1) + "  " : "    ";
                ToolStripMenuItem item = new ToolStripMenuItem(prefix + title.Replace("&", "&&"));
                string app = ProcessNames.OfWindow(hwnd) ?? "";
                item.ShortcutKeyDisplayString = Native.IsIconic(hwnd) ? app + " (minimised)" : app;
                item.Click += delegate { menu.Tag = hwnd; };
                menu.Items.Add(item);
            }
            menu.Closed += delegate { menu.BeginInvoke((Action)menu.Dispose); };
            host.ShowPopup(menu);
        }

        // Copies the monitor under the pointer to the clipboard, and saves it if a folder is given.
        public static void ScreenshotMonitor(string folder)
        {
            Bitmap bmp;
            int number;
            using (new DpiScope())
            {
                Display mon = Displays.AtCursor(Displays.All());
                number = mon.Number;
                bmp = new Bitmap(mon.Width, mon.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                    g.CopyFromScreen(mon.Bounds.Left, mon.Bounds.Top, 0, 0, new Size(mon.Width, mon.Height), CopyPixelOperation.SourceCopy);
            }
            using (bmp)
            {
                bool copied = true;
                try { Clipboard.SetImage(bmp); }
                catch (System.Runtime.InteropServices.ExternalException) { copied = false; }
                string saved = null, problem = null;
                if (!string.IsNullOrEmpty(folder))
                {
                    try
                    {
                        string dir = Environment.ExpandEnvironmentVariables(folder);
                        Directory.CreateDirectory(dir);
                        saved = Path.Combine(dir, string.Format("Screenshot {0:yyyy-MM-dd HHmmss} monitor {1}.png", DateTime.Now, number));
                        bmp.Save(saved, ImageFormat.Png);
                    }
                    catch (Exception e)
                    {
                        Log.Write("Saving the screenshot failed: " + e.Message);
                        saved = null;
                        problem = e.Message;
                    }
                }
                TrayApp.Notify(string.Format("Monitor {0}: {1}{2}", number,
                    copied && saved != null ? "copied and saved" : copied ? "copied" : saved != null ? "saved, but not copied (another program is using the clipboard)" : "not copied (another program is using the clipboard)",
                    problem != null ? ", but not saved: " + problem : ""));
            }
        }

        // ================= pointer lock =================

        private static System.Windows.Forms.Timer lockTimer;
        private static Native.RECT lockRect;

        // Keeps the pointer on the monitor it's on; again to free it. Windows drops such a lock
        // when windows are switched, so it's re-applied several times a second.
        public static void ToggleLockPointer()
        {
            if (lockTimer != null)
            {
                UnlockPointer();
                TrayApp.Notify("Pointer free");
                return;
            }
            int number;
            using (new DpiScope())
            {
                Display mon = Displays.AtCursor(Displays.All());
                lockRect = mon.Bounds;
                number = mon.Number;
                Native.ClipCursor(ref lockRect);
            }
            lockTimer = new System.Windows.Forms.Timer();
            lockTimer.Interval = 250;
            lockTimer.Tick += delegate
            {
                using (new DpiScope()) Native.ClipCursor(ref lockRect);
            };
            lockTimer.Start();
            TrayApp.Notify(string.Format("Pointer locked to monitor {0}", number));
        }

        // Monitors were added, removed or rearranged: don't hold the pointer in a place that's gone.
        public static void DisplaysChanged()
        {
            if (lockTimer == null) return;
            using (new DpiScope())
            {
                foreach (Display d in Displays.All())
                {
                    if (d.Bounds.Left == lockRect.Left && d.Bounds.Top == lockRect.Top
                        && d.Bounds.Right == lockRect.Right && d.Bounds.Bottom == lockRect.Bottom) return;
                }
            }
            UnlockPointer();
            TrayApp.Notify("Pointer free: the monitors changed");
        }

        private static void UnlockPointer()
        {
            if (lockTimer == null) return;
            lockTimer.Stop();
            lockTimer.Dispose();
            lockTimer = null;
            Native.ClipCursorFree(IntPtr.Zero);
        }

        // ================= always on top =================

        // Colour of the border around windows pinned with "topmost"; -1 = no border.
        public static int TopmostBorderColor = 0xF59E0B;
        private static readonly Dictionary<IntPtr, BorderForm> borders = new Dictionary<IntPtr, BorderForm>();
        private static System.Windows.Forms.Timer borderTimer;

        public static void ToggleTopmost()
        {
            IntPtr hwnd = Native.GetForegroundWindow();
            if (hwnd == IntPtr.Zero || IsShellWindow(hwnd)) return;
            bool topmost = (Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE) & Native.WS_EX_TOPMOST) != 0;
            Native.SetWindowPos(hwnd, topmost ? Native.HWND_NOTOPMOST : Native.HWND_TOPMOST, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            if (topmost) RemoveBorder(hwnd);
            else if (TopmostBorderColor >= 0) AddBorder(hwnd);
            TrayApp.Notify(topmost ? "Always on top: off" : "Always on top: on");
        }

        private static void AddBorder(IntPtr hwnd)
        {
            if (borders.ContainsKey(hwnd)) return;
            BorderForm f = new BorderForm(hwnd, Color.FromArgb(TopmostBorderColor | unchecked((int)0xFF000000)));
            borders[hwnd] = f;
            f.Follow();
            if (borderTimer == null)
            {
                borderTimer = new System.Windows.Forms.Timer();
                borderTimer.Interval = 40;
                borderTimer.Tick += delegate { FollowBorders(); };
            }
            borderTimer.Start();
        }

        private static void RemoveBorder(IntPtr hwnd)
        {
            BorderForm f;
            if (!borders.TryGetValue(hwnd, out f)) return;
            borders.Remove(hwnd);
            f.Close();
            f.Dispose();
            if (borders.Count == 0 && borderTimer != null) borderTimer.Stop();
        }

        private static void FollowBorders()
        {
            List<IntPtr> gone = new List<IntPtr>();
            foreach (KeyValuePair<IntPtr, BorderForm> kv in borders)
            {
                IntPtr w = kv.Key;
                // Closed, or no longer on top (unpinned some other way): drop the border.
                if (!Native.IsWindow(w) || (Native.GetWindowLong(w, Native.GWL_EXSTYLE) & Native.WS_EX_TOPMOST) == 0) gone.Add(w);
                else kv.Value.Follow();
            }
            foreach (IntPtr w in gone) RemoveBorder(w);
        }

        // Settings were reloaded: a changed colour applies to new pins; "off" removes them all.
        public static void ApplyBorderSetting(int color)
        {
            TopmostBorderColor = color;
            if (color < 0)
            {
                foreach (IntPtr w in new List<IntPtr>(borders.Keys)) RemoveBorder(w);
            }
        }

        // On exit: free the pointer and remove the borders.
        public static void ReleaseAll()
        {
            UnlockPointer();
            foreach (IntPtr w in new List<IntPtr>(borders.Keys)) RemoveBorder(w);
        }
    }

    // A coloured frame drawn just outside a pinned window. Its middle is cut out, so it never
    // covers the window, and it ignores the mouse. Created and moved in physical pixels.
    internal sealed class BorderForm : Form
    {
        private readonly IntPtr target;
        private Native.RECT last;
        private bool shown;
        private const int Thickness = 4;

        public BorderForm(IntPtr target, Color color)
        {
            this.target = target;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = color;
            Text = "SuperHotKey border";
            using (new DpiScope())
            {
                IntPtr h = Handle; // the window's DPI mode is fixed when it's created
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
                // TOOLWINDOW | TOPMOST | TRANSPARENT (click-through) | NOACTIVATE
                cp.ExStyle |= 0x80 | 0x08 | 0x20 | 0x08000000;
                return cp;
            }
        }

        public void Follow()
        {
            using (new DpiScope())
            {
                bool hide = !Native.IsWindowVisible(target) || Native.IsIconic(target) || Native.IsZoomed(target);
                if (hide)
                {
                    if (shown) { Native.ShowWindow(Handle, Native.SW_HIDE); shown = false; }
                    return;
                }
                Native.RECT r;
                if (Native.DwmGetWindowRect(target, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out r, 16) != 0) Native.GetWindowRect(target, out r);
                bool same = r.Left == last.Left && r.Top == last.Top && r.Right == last.Right && r.Bottom == last.Bottom;
                if (same && shown) return;

                int w = r.Right - r.Left + 2 * Thickness, h = r.Bottom - r.Top + 2 * Thickness;
                Native.SetWindowPos(Handle, Native.HWND_TOPMOST, r.Left - Thickness, r.Top - Thickness, w, h, Native.SWP_NOACTIVATE);
                if (w != last.Right - last.Left + 2 * Thickness || h != last.Bottom - last.Top + 2 * Thickness || !shown)
                {
                    IntPtr outer = Native.CreateRectRgn(0, 0, w, h);
                    IntPtr inner = Native.CreateRectRgn(Thickness, Thickness, w - Thickness, h - Thickness);
                    Native.CombineRgn(outer, outer, inner, Native.RGN_DIFF);
                    Native.DeleteObject(inner);
                    Native.SetWindowRgn(Handle, outer, true); // the window now owns the region
                }
                last = r;
                if (!shown) { Native.ShowWindow(Handle, Native.SW_SHOWNOACTIVATE); shown = true; }
            }
        }
    }
}
