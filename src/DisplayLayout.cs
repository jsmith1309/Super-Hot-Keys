using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SuperHotKey
{
    // Making a monitor the main display, and turning a monitor off or on in Windows (as if
    // unplugged). Every change asks "Keep these display settings?" and goes back by itself
    // after 15 seconds, like Windows does. UI thread.
    internal static class DisplayLayout
    {
        private sealed class Output
        {
            public string DeviceName;   // \\.\DISPLAY1. Windows can renumber these when a monitor goes on or off
            public string Id;            // the monitor itself (device path): always the same
            public string Name;          // "Monitor 1", for the menu and messages
            public bool Attached;
            public bool Primary;
            public Native.DEVMODE Mode;  // the current mode, or the one it had when it was turned off here
            public Remembered Before;    // turned off here: how things were before that
        }

        // Every monitor that's plugged in, once: the ones that are on, then the ones that are off.
        private static List<Output> Outputs()
        {
            Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (new DpiScope())
            {
                foreach (Display d in Displays.All()) names[d.DeviceName] = d.Name;
            }
            List<Output> list = new List<Output>();
            List<DisplayOutput> outputs = Displays.Outputs();
            foreach (DisplayOutput d in outputs)
            {
                if (!d.Attached) continue;
                Output o = new Output();
                o.DeviceName = d.DeviceName;
                o.Id = d.Monitor ?? d.DeviceName;
                if (!names.TryGetValue(d.DeviceName, out o.Name)) o.Name = "the other monitor";
                o.Attached = true;
                o.Primary = d.Primary;
                o.Mode = NewMode();
                Native.EnumDisplaySettingsEx(d.DeviceName, Native.ENUM_CURRENT_SETTINGS, ref o.Mode, 0);
                RememberedLayouts.Remove(o.Id);  // on again, so what was remembered is out of date
                list.Add(o);
            }
            List<Output> unnamed = new List<Output>();
            foreach (KeyValuePair<string, string> off in Displays.SwitchedOff(outputs))
            {
                Output o = new Output();
                o.Id = off.Key;
                o.DeviceName = off.Value;
                o.Before = RememberedLayouts.Get(o.Id);
                if (o.Before != null)
                {
                    o.Mode = ModeOf(o.Before);
                    o.Name = o.Before.Name;
                }
                if (string.IsNullOrEmpty(o.Name)) unnamed.Add(o);
                list.Add(o);
            }
            for (int i = 0; i < unnamed.Count; i++)
                unnamed[i].Name = "the other monitor" + (unnamed.Count > 1 ? string.Format(" ({0} of {1})", i + 1, unnamed.Count) : "");
            return list;
        }

        private static Native.DEVMODE NewMode()
        {
            Native.DEVMODE m = new Native.DEVMODE();
            m.dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.DEVMODE));
            return m;
        }

        private static Native.DEVMODE ModeOf(Remembered r)
        {
            Native.DEVMODE m = NewMode();
            m.dmFields = Native.DM_PELSWIDTH | Native.DM_PELSHEIGHT | Native.DM_DISPLAYORIENTATION;
            m.dmPelsWidth = r.Width;
            m.dmPelsHeight = r.Height;
            m.dmDisplayOrientation = r.Rotation;
            if (r.Hertz > 1) { m.dmFields |= Native.DM_DISPLAYFREQUENCY; m.dmDisplayFrequency = r.Hertz; }
            if (r.Bits > 0) { m.dmFields |= Native.DM_BITSPERPEL; m.dmBitsPerPel = r.Bits; }
            return m;
        }

        // For the tray menu: (label, action) pairs for what can be done now.
        public static List<KeyValuePair<string, Action>> Choices()
        {
            List<KeyValuePair<string, Action>> choices = new List<KeyValuePair<string, Action>>();
            List<Output> outs = Outputs();
            int attached = outs.FindAll(delegate(Output o) { return o.Attached; }).Count;
            foreach (Output o in outs)
            {
                Output target = o;
                if (o.Attached && !o.Primary)
                    choices.Add(new KeyValuePair<string, Action>("Make " + o.Name + " the main display", delegate { MakePrimary(target.DeviceName); }));
            }
            foreach (Output o in outs)
            {
                Output target = o;
                if (o.Attached && attached > 1)
                    choices.Add(new KeyValuePair<string, Action>("Turn " + o.Name + " off in Windows", delegate { Detach(target.DeviceName); }));
                if (!o.Attached)
                    choices.Add(new KeyValuePair<string, Action>("Turn " + o.Name + " back on in Windows", delegate { Attach(target.Id); }));
            }
            return choices;
        }

        public static void MakePrimary(string device)
        {
            List<Output> before = Outputs();
            Output p = before.Find(delegate(Output o) { return o.DeviceName == device && o.Attached; });
            if (p == null) return;
            int dx = p.Mode.dmPositionX, dy = p.Mode.dmPositionY;
            // The main display is always at 0,0: move every display by the same amount.
            bool ok = true;
            foreach (Output o in before)
            {
                if (!o.Attached) continue;
                Native.DEVMODE m = o.Mode;
                m.dmFields = Native.DM_POSITION;
                m.dmPositionX -= dx;
                m.dmPositionY -= dy;
                ok &= Queue(o.DeviceName, m, o.DeviceName == device ? Native.CDS_SET_PRIMARY : 0);
            }
            Finish(ok, before, "The main display is now " + p.Name);
        }

        public static void Detach(string device)
        {
            List<Output> before = Outputs();
            Output o = before.Find(delegate(Output x) { return x.DeviceName == device && x.Attached; });
            if (o == null) return;
            if (o.Primary)
            {
                // Hand "main display" to another monitor first.
                Output other = before.Find(delegate(Output x) { return x.Attached && x.DeviceName != device; });
                if (other == null) return;
                MakePrimaryQuietly(before, other.DeviceName);
            }
            Remembered r = new Remembered();
            r.Width = o.Mode.dmPelsWidth;
            r.Height = o.Mode.dmPelsHeight;
            r.Rotation = o.Mode.dmDisplayOrientation;
            r.Hertz = o.Mode.dmDisplayFrequency;
            r.Bits = o.Mode.dmBitsPerPel;
            r.Primary = o.Primary;
            r.Name = o.Name;
            r.Positions = PositionsOf(before);
            RememberedLayouts.Set(o.Id, r);
            bool ok = Queue(device, OffMode(), 0);
            Finish(ok, before, o.Name + " is off");
        }

        public static void Attach(string id)
        {
            List<Output> before = Outputs();
            Output o = before.Find(delegate(Output x) { return x.Id == id && !x.Attached; });
            if (o == null) return;
            // Not turned off here: leave the place to Windows, which knows the last layout too.
            bool on = o.Before != null ? Put(WithReturned(before, o)) : Extend() && AllOn(new List<string> { id });
            if (!on)
            {
                Restore(before);
                TrayApp.Notify("Windows couldn't turn " + o.Name + " back on. Check it has power, then try Win+P, Extend");
                return;
            }
            KeepDialog.Ask(o.Name + " is back on", delegate { Restore(before); });
        }

        // The layout `before`, with monitor `o` on again in its old place.
        private static List<Output> WithReturned(List<Output> before, Output o)
        {
            bool primary = o.Before.Primary;
            Dictionary<string, Point> now = PositionsOf(before);
            Dictionary<string, Point> places = PlacesWithReturned(o.Id, primary, o.Before.Positions, now);
            if (places == null)
            {
                // None of its neighbours from then is on: put it to the right of the other displays.
                primary = false;
                int right = 0;
                foreach (Output x in before)
                {
                    if (x.Attached) right = Math.Max(right, x.Mode.dmPositionX + x.Mode.dmPelsWidth);
                }
                places = now;
                places[o.Id] = new Point(right, 0);
            }
            List<Output> wanted = new List<Output>();
            foreach (Output x in before)
            {
                Output w = new Output();
                w.Id = x.Id;
                w.DeviceName = x.DeviceName;
                w.Name = x.Name;
                w.Attached = x.Attached || x == o;
                w.Primary = primary ? x == o : x.Primary;
                w.Mode = x.Mode;
                if (w.Attached)
                {
                    w.Mode.dmPositionX = places[x.Id].X;
                    w.Mode.dmPositionY = places[x.Id].Y;
                }
                wanted.Add(w);
            }
            return wanted;
        }

        // Makes the displays match `wanted`. True if every monitor that should be on is on.
        private static bool Put(List<Output> wanted)
        {
            List<string> on = new List<string>();
            foreach (Output w in wanted)
            {
                if (w.Attached) on.Add(w.Id);
            }
            QueueChanges(wanted);
            Apply();
            if (AllOn(on)) return true;
            // Windows can refuse to turn a monitor on this way. Extend always goes through its own
            // list of layouts; then everything only has to move to its place.
            if (!Extend()) return false;
            QueueChanges(wanted);
            Apply();
            return AllOn(on);
        }

        private static void QueueChanges(List<Output> wanted)
        {
            List<Output> now = Outputs();
            // The main display first; monitors to turn off last, when "main" has moved elsewhere.
            List<Output> order = wanted.FindAll(delegate(Output w) { return w.Attached && w.Primary; });
            order.AddRange(wanted.FindAll(delegate(Output w) { return w.Attached && !w.Primary; }));
            order.AddRange(wanted.FindAll(delegate(Output w) { return !w.Attached; }));
            foreach (Output w in order)
            {
                string id = w.Id;
                Output cur = now.Find(delegate(Output x) { return string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase); });
                if (cur == null) continue;  // unplugged meanwhile
                if (!w.Attached)
                {
                    if (cur.Attached) Queue(cur.DeviceName, OffMode(), 0);
                    continue;
                }
                if (cur.Attached && cur.Primary == w.Primary && SameMode(cur.Mode, w.Mode)) continue;
                Native.DEVMODE m = w.Mode;
                m.dmFields |= Native.DM_POSITION | Native.DM_PELSWIDTH | Native.DM_PELSHEIGHT;
                Queue(cur.DeviceName, m, w.Primary ? Native.CDS_SET_PRIMARY : 0);
            }
        }

        private static bool SameMode(Native.DEVMODE a, Native.DEVMODE b)
        {
            return a.dmPositionX == b.dmPositionX && a.dmPositionY == b.dmPositionY && a.dmPelsWidth == b.dmPelsWidth
                && a.dmPelsHeight == b.dmPelsHeight && a.dmDisplayOrientation == b.dmDisplayOrientation;
        }

        private static bool AllOn(List<string> ids)
        {
            List<Output> now = Outputs();
            return ids.TrueForAll(delegate(string id)
            {
                return now.Exists(delegate(Output x) { return x.Attached && string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase); });
            });
        }

        // The same as Win+P, Extend: every monitor on, as in the last layout that had them all.
        private static bool Extend()
        {
            int result = Native.SetDisplayConfig(0, IntPtr.Zero, 0, IntPtr.Zero, Native.SDC_APPLY | Native.SDC_TOPOLOGY_EXTEND);
            if (result != 0) Log.Write(string.Format("Extending the desktop failed ({0})", result));
            return result == 0;
        }

        // 0 x 0 = off.
        private static Native.DEVMODE OffMode()
        {
            Native.DEVMODE m = NewMode();
            m.dmFields = Native.DM_POSITION | Native.DM_PELSWIDTH | Native.DM_PELSHEIGHT;
            return m;
        }

        // A change waits until Apply.
        private static bool Queue(string device, Native.DEVMODE m, uint flags)
        {
            int result = Native.ChangeDisplaySettingsEx(device, ref m, IntPtr.Zero, Native.CDS_UPDATEREGISTRY | Native.CDS_NORESET | flags, IntPtr.Zero);
            if (result == Native.DISP_CHANGE_SUCCESSFUL) return true;
            Log.Write(string.Format("{0}: Windows refused {1} x {2} at {3},{4} ({5})", device, m.dmPelsWidth, m.dmPelsHeight, m.dmPositionX, m.dmPositionY, result));
            return false;
        }

        private static bool Apply()
        {
            int result = Native.ChangeDisplaySettingsApply(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
            if (result != Native.DISP_CHANGE_SUCCESSFUL) Log.Write(string.Format("Applying the display change failed ({0})", result));
            return result == Native.DISP_CHANGE_SUCCESSFUL;
        }

        private static Dictionary<string, Point> PositionsOf(List<Output> outs)
        {
            Dictionary<string, Point> d = new Dictionary<string, Point>(StringComparer.OrdinalIgnoreCase);
            foreach (Output o in outs)
            {
                if (o.Attached) d[o.Id] = new Point(o.Mode.dmPositionX, o.Mode.dmPositionY);
            }
            return d;
        }

        // Where every display goes when monitor `id` comes back: on the same side of its neighbour as
        // before. Positions can't just be reused: turning the main display off moves the others
        // (the new main one goes to 0,0). Null if no neighbour from then is still on.
        internal static Dictionary<string, Point> PlacesWithReturned(string id, bool wasPrimary,
            Dictionary<string, Point> then, Dictionary<string, Point> now)
        {
            foreach (KeyValuePair<string, Point> n in now)
            {
                Point old;
                if (!then.TryGetValue(n.Key, out old)) continue;
                Point back = new Point(then[id].X - old.X + n.Value.X, then[id].Y - old.Y + n.Value.Y);
                Dictionary<string, Point> places = new Dictionary<string, Point>(StringComparer.OrdinalIgnoreCase);
                // The main display is always at 0,0.
                Point origin = wasPrimary ? back : Point.Empty;
                foreach (KeyValuePair<string, Point> p in now) places[p.Key] = new Point(p.Value.X - origin.X, p.Value.Y - origin.Y);
                places[id] = new Point(back.X - origin.X, back.Y - origin.Y);
                return places;
            }
            return null;
        }

        private static void MakePrimaryQuietly(List<Output> outs, string device)
        {
            Output p = outs.Find(delegate(Output o) { return o.DeviceName == device; });
            int dx = p.Mode.dmPositionX, dy = p.Mode.dmPositionY;
            foreach (Output o in outs)
            {
                if (!o.Attached) continue;
                Native.DEVMODE m = o.Mode;
                m.dmFields = Native.DM_POSITION;
                m.dmPositionX -= dx;
                m.dmPositionY -= dy;
                Queue(o.DeviceName, m, o.DeviceName == device ? Native.CDS_SET_PRIMARY : 0);
            }
        }

        // Applies the queued changes and asks whether to keep them.
        private static void Finish(bool ok, List<Output> before, string what)
        {
            if (!Apply() || !ok)
            {
                Restore(before);
                TrayApp.Notify("Windows refused that display change");
                return;
            }
            KeepDialog.Ask(what, delegate { Restore(before); });
        }

        private static void Restore(List<Output> before)
        {
            if (!Put(before)) Log.Write("Going back to the earlier display layout didn't fully work");
            foreach (Output o in before)
            {
                if (!o.Attached && o.Before != null) RememberedLayouts.Set(o.Id, o.Before);  // off again: still knows its place
            }
        }

        // "Keep these display settings?" with a 15-second countdown that goes back by itself.
        private sealed class KeepDialog : Form
        {
            private readonly Timer timer = new Timer();
            private readonly Label countdown = new Label();
            private int left = 15;
            private readonly Action revert;
            private bool decided;

            public static void Ask(string what, Action revert)
            {
                KeepDialog d = new KeepDialog(what, revert);
                d.Show();
                d.Activate();
            }

            private KeepDialog(string what, Action revert)
            {
                this.revert = revert;
                Text = "SuperHotKey";
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = MinimizeBox = false;
                TopMost = true;
                StartPosition = FormStartPosition.CenterScreen;
                Font = new Font("Segoe UI", 10f);
                AutoSize = true;
                AutoSizeMode = AutoSizeMode.GrowAndShrink;
                Padding = new Padding(Ui.Px(14));

                // Everything takes the size its text needs, whatever the scaling.
                FlowLayoutPanel rows = new FlowLayoutPanel();
                rows.FlowDirection = FlowDirection.TopDown;
                rows.WrapContents = false;
                rows.AutoSize = true;
                rows.Location = new Point(Padding.Left, Padding.Top);
                Label question = new Label();
                question.AutoSize = true;
                question.MaximumSize = new Size(Ui.Px(380), 0);
                question.Text = what + ". Keep these display settings?";
                countdown.AutoSize = true;
                countdown.Margin = new Padding(3, Ui.Px(6), 3, Ui.Px(12));
                FlowLayoutPanel buttons = new FlowLayoutPanel();
                buttons.AutoSize = true;
                buttons.Margin = new Padding(0);
                buttons.Anchor = AnchorStyles.Right;
                Button keep = MakeButton("&Keep");
                keep.Click += delegate { decided = true; Close(); };
                Button back = MakeButton("&Go back");
                back.Click += delegate { Close(); };
                buttons.Controls.Add(keep);
                buttons.Controls.Add(back);
                ShowTimeLeft();
                rows.Controls.Add(question);
                rows.Controls.Add(countdown);
                rows.Controls.Add(buttons);
                Controls.Add(rows);
                AcceptButton = keep;
                CancelButton = back;

                timer.Interval = 1000;
                timer.Tick += delegate { left--; ShowTimeLeft(); if (left <= 0) Close(); };
                timer.Start();
            }

            private static Button MakeButton(string text)
            {
                Button b = new Button();
                b.Text = text;
                b.AutoSize = true;
                b.MinimumSize = new Size(Ui.Px(90), Ui.Px(32));
                return b;
            }

            private void ShowTimeLeft()
            {
                countdown.Text = string.Format("Going back by itself in {0} s.", left);
            }

            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                timer.Stop();
                if (!decided) revert();
                base.OnFormClosed(e);
            }
        }
    }
}
