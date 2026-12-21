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
            public string DeviceName;   // \\.\DISPLAY1
            public string Model;
            public bool Attached;
            public bool Primary;
            public Native.DEVMODE Mode;  // current mode (attached) or the saved one (detached)
        }

        // Settings remembered for monitors turned off here, so they can come back as they were.
        private static readonly Dictionary<string, Native.DEVMODE> detachedModes = new Dictionary<string, Native.DEVMODE>(StringComparer.OrdinalIgnoreCase);

        // "Monitor 1" etc. for an output: its current number if it's on, else the number it had.
        private static readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static string NameOf(string device)
        {
            using (new DpiScope())
            {
                foreach (Display d in Displays.All()) names[d.DeviceName] = d.Name;
            }
            string n;
            return names.TryGetValue(device, out n) ? n : "the other monitor";
        }

        private static List<Output> Outputs()
        {
            List<Output> list = new List<Output>();
            for (uint i = 0; i < 16; i++)
            {
                Native.DISPLAY_DEVICE ad = new Native.DISPLAY_DEVICE();
                ad.cb = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
                if (!Native.EnumDisplayDevices(null, i, ref ad, 0)) break;
                // Only outputs with a monitor plugged in.
                Native.DISPLAY_DEVICE md = new Native.DISPLAY_DEVICE();
                md.cb = ad.cb;
                if (!Native.EnumDisplayDevices(ad.DeviceName, 0, ref md, Native.EDD_GET_DEVICE_INTERFACE_NAME)) continue;
                Output o = new Output();
                o.DeviceName = ad.DeviceName;
                o.Model = NameOf(ad.DeviceName);
                o.Attached = (ad.StateFlags & Native.DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0;
                o.Primary = (ad.StateFlags & Native.DISPLAY_DEVICE_PRIMARY_DEVICE) != 0;
                o.Mode = NewMode();
                if (o.Attached) Native.EnumDisplaySettingsEx(ad.DeviceName, Native.ENUM_CURRENT_SETTINGS, ref o.Mode, 0);
                else if (!detachedModes.TryGetValue(ad.DeviceName, out o.Mode))
                {
                    o.Mode = NewMode();
                    if (!Native.EnumDisplaySettingsEx(ad.DeviceName, Native.ENUM_REGISTRY_SETTINGS, ref o.Mode, 0)) continue;
                }
                list.Add(o);
            }
            return list;
        }

        private static Native.DEVMODE NewMode()
        {
            Native.DEVMODE m = new Native.DEVMODE();
            m.dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.DEVMODE));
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
                    choices.Add(new KeyValuePair<string, Action>("Make " + o.Model + " the main display", delegate { MakePrimary(target.DeviceName); }));
            }
            foreach (Output o in outs)
            {
                Output target = o;
                if (o.Attached && attached > 1)
                    choices.Add(new KeyValuePair<string, Action>("Turn " + o.Model + " off in Windows", delegate { Detach(target.DeviceName); }));
                if (!o.Attached)
                    choices.Add(new KeyValuePair<string, Action>("Turn " + o.Model + " back on in Windows", delegate { Attach(target.DeviceName); }));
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
                uint flags = Native.CDS_UPDATEREGISTRY | Native.CDS_NORESET | (o.DeviceName == device ? Native.CDS_SET_PRIMARY : 0);
                ok &= Native.ChangeDisplaySettingsEx(o.DeviceName, ref m, IntPtr.Zero, flags, IntPtr.Zero) == Native.DISP_CHANGE_SUCCESSFUL;
            }
            Finish(ok, before, "The main display is now " + p.Model);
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
            detachedModes[device] = o.Mode;
            Native.DEVMODE m = NewMode();
            m.dmFields = Native.DM_POSITION | Native.DM_PELSWIDTH | Native.DM_PELSHEIGHT; // 0 x 0 = off
            bool ok = Native.ChangeDisplaySettingsEx(device, ref m, IntPtr.Zero, Native.CDS_UPDATEREGISTRY | Native.CDS_NORESET, IntPtr.Zero) == Native.DISP_CHANGE_SUCCESSFUL;
            Finish(ok, before, o.Model + " is off");
        }

        public static void Attach(string device)
        {
            List<Output> before = Outputs();
            Output o = before.Find(delegate(Output x) { return x.DeviceName == device && !x.Attached; });
            if (o == null) return;
            Native.DEVMODE m = o.Mode;
            if (!detachedModes.ContainsKey(device))
            {
                // Not turned off by us: put it to the right of the other displays.
                int right = 0;
                foreach (Output x in before)
                {
                    if (x.Attached) right = Math.Max(right, x.Mode.dmPositionX + x.Mode.dmPelsWidth);
                }
                m.dmPositionX = right;
                m.dmPositionY = 0;
            }
            m.dmFields |= Native.DM_POSITION | Native.DM_PELSWIDTH | Native.DM_PELSHEIGHT;
            bool ok = Native.ChangeDisplaySettingsEx(device, ref m, IntPtr.Zero, Native.CDS_UPDATEREGISTRY | Native.CDS_NORESET, IntPtr.Zero) == Native.DISP_CHANGE_SUCCESSFUL;
            if (ok) detachedModes.Remove(device);
            Finish(ok, before, o.Model + " is back on");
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
                Native.ChangeDisplaySettingsEx(o.DeviceName, ref m, IntPtr.Zero,
                    Native.CDS_UPDATEREGISTRY | Native.CDS_NORESET | (o.DeviceName == device ? Native.CDS_SET_PRIMARY : 0), IntPtr.Zero);
            }
        }

        // Applies the queued changes and asks whether to keep them.
        private static void Finish(bool ok, List<Output> before, string what)
        {
            int result = Native.ChangeDisplaySettingsApply(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
            if (!ok || result != Native.DISP_CHANGE_SUCCESSFUL)
            {
                Log.Write(string.Format("Display change failed ({0}); going back", result));
                Restore(before);
                TrayApp.Notify("Windows refused that display change");
                return;
            }
            KeepDialog.Ask(what, delegate { Restore(before); });
        }

        private static void Restore(List<Output> before)
        {
            foreach (Output o in before)
            {
                Native.DEVMODE m = o.Mode;
                uint flags = Native.CDS_UPDATEREGISTRY | Native.CDS_NORESET;
                if (o.Attached)
                {
                    m.dmFields |= Native.DM_POSITION | Native.DM_PELSWIDTH | Native.DM_PELSHEIGHT;
                    if (o.Primary) flags |= Native.CDS_SET_PRIMARY;
                }
                else
                {
                    m = NewMode();
                    m.dmFields = Native.DM_POSITION | Native.DM_PELSWIDTH | Native.DM_PELSHEIGHT;
                }
                Native.ChangeDisplaySettingsEx(o.DeviceName, ref m, IntPtr.Zero, flags, IntPtr.Zero);
                if (o.Attached) detachedModes.Remove(o.DeviceName);
            }
            Native.ChangeDisplaySettingsApply(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
        }

        // "Keep these display settings?" with a 15-second countdown that goes back by itself.
        private sealed class KeepDialog : Form
        {
            private readonly Timer timer = new Timer();
            private readonly Label label = new Label();
            private readonly string what;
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
                this.what = what;
                this.revert = revert;
                Text = "SuperHotKey";
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = MinimizeBox = false;
                TopMost = true;
                StartPosition = FormStartPosition.CenterScreen;
                ClientSize = new Size(380, 120);
                Font = new Font("Segoe UI", 10f);

                label.SetBounds(16, 14, 350, 48);
                Controls.Add(label);
                Button keep = new Button();
                keep.Text = "Keep";
                keep.SetBounds(170, 72, 90, 32);
                keep.Click += delegate { decided = true; Close(); };
                Button back = new Button();
                back.Text = "Go back";
                back.SetBounds(270, 72, 90, 32);
                back.Click += delegate { Close(); };
                Controls.Add(keep);
                Controls.Add(back);
                AcceptButton = keep;
                CancelButton = back;

                timer.Interval = 1000;
                timer.Tick += delegate { left--; Update(); if (left <= 0) Close(); };
                timer.Start();
                Update();
            }

            private new void Update()
            {
                label.Text = string.Format("{0}. Keep these display settings?\r\nGoing back in {1} s.", what, left);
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
