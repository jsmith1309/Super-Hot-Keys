using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace SuperHotKey
{
    // The actions behind the brightness / monitor shortcuts. UI thread.
    internal static class DisplayActions
    {
        // Replaced in tests.
        internal static Action<Display, int, Action<bool>> Send = MonitorControl.SetBrightness;

        // Back to what the day/night schedule says.
        public static void Auto()
        {
            bool scheduled = DisplayScheduler.Current != null && DisplayScheduler.Current.Resume();
            TrayApp.Notify(scheduled ? "Brightness: by the day/night schedule" : "Brightness: stays, the day/night schedule is off");
        }

        // relative: change by value (0 = the configured step, sign from 'up'); else set to value.
        // monitor: its number, or 0 for the one under the pointer.
        public static void Brightness(int value, bool relative, bool all, int monitor = 0)
        {
            List<Display> targets;
            using (new DpiScope())
            {
                List<Display> displays = Displays.All();
                targets = all ? displays : monitor > 0 ? displays.FindAll(delegate(Display x) { return x.Number == monitor; }) : new List<Display> { Displays.AtCursor(displays) };
            }
            if (targets.Count == 0) TrayApp.Notify("Monitor " + monitor + " is off");
            bool scene = Scenes.Running;
            foreach (Display d in targets)
            {
                Display shown = d;
                if (relative)
                {
                    MonitorControl.ChangeBrightness(d, value, delegate(int pct)
                    {
                        if (pct >= 0 && DisplayScheduler.Current != null) DisplayScheduler.Current.ManualBrightness(shown.Id, pct);
                        TrayApp.Notify(pct >= 0 ? string.Format("{0}: brightness {1}%", shown.Label, pct) : shown.Name + " doesn't accept brightness changes");
                    });
                }
                else
                {
                    if (DisplayScheduler.Current != null)
                    {
                        if (scene) DisplayScheduler.Current.HoldBrightness(d.Id, value);
                        else DisplayScheduler.Current.ManualBrightness(d.Id, value);
                    }
                    if (scene) TrayApp.Notify(string.Format("{0}: brightness {1}%", d.Label, value)); // with the scene's other messages
                    Send(d, value, delegate(bool ok)
                    {
                        if (ok && scene) return;
                        TrayApp.Notify(ok ? string.Format("{0}: brightness {1}%", shown.Label, value) : shown.Name + " doesn't accept brightness changes");
                    });
                }
            }
        }

        // Wakes a sleeping monitor; if none is asleep, puts the one the pointer is NOT on to sleep.
        public static void TogglePowerOther()
        {
            List<Display> all;
            Display other;
            using (new DpiScope())
            {
                all = Displays.All();
                if (all.Count < 2) { TrayApp.Notify(WindowTools.OneMonitor); return; }
                other = Displays.Next(all, Displays.AtCursor(all));
            }
            MonitorControl.TogglePower(all, other, delegate(string message) { TrayApp.Notify(message); });
        }
    }

    // Caps+B: brightness and warmth for each monitor, the day/night schedule, and buttons to
    // save the current values as the day or night setting (written into keys.ini).
    internal sealed class DisplayPanel : Form
    {
        private static DisplayPanel open;
        private readonly IHost host;
        private readonly Config config;
        private bool dimChanged;

        public static void Show(IHost host, Config config)
        {
            if (open != null && !open.IsDisposed) { open.Activate(); return; }
            open = new DisplayPanel(host, config);
            Input.Mask();
            open.Show();
            open.Activate();
        }

        private DisplayPanel(IHost host, Config config)
        {
            this.host = host;
            this.config = config;
            Text = "Brightness and warmth";
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            StartPosition = FormStartPosition.Manual;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Font = new Font("Segoe UI", 9.5f);
            Padding = new Padding(10);

            FlowLayoutPanel root = new FlowLayoutPanel();
            root.FlowDirection = FlowDirection.TopDown;
            root.AutoSize = true;
            root.WrapContents = false;
            Controls.Add(root);

            if (Process.GetProcessesByName("flux").Length > 0) // a common screen-tint app
            {
                Label warn = new Label();
                warn.AutoSize = true;
                warn.ForeColor = Color.Firebrick;
                warn.Text = "Another screen-tint app is running: quit it, or both will change the colours.";
                root.Controls.Add(warn);
            }

            List<Display> displays;
            using (new DpiScope()) displays = Displays.All();
            foreach (Display d in displays) root.Controls.Add(MonitorBox(d));
            root.Controls.Add(ScheduleBox());
            root.Controls.Add(FullScreenBox());
            if (displays.Count > 1) root.Controls.Add(DimBox());

            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
            Deactivate += delegate { Close(); };
            Load += delegate { PlaceNearCursor(); };
        }

        private void PlaceNearCursor()
        {
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Right - Width - 12, area.Bottom - Height - 12);
        }

        private Control MonitorBox(Display d)
        {
            GroupBox box = new GroupBox();
            box.Text = d.Label + (d.Primary ? " (main)" : "");
            box.AutoSize = true;
            box.Padding = new Padding(8, 4, 8, 8);

            TableLayoutPanel t = new TableLayoutPanel();
            t.AutoSize = true;
            t.ColumnCount = 3;
            t.Dock = DockStyle.Fill;
            box.Controls.Add(t);

            Label bValue = new Label();
            bValue.AutoSize = true;
            bValue.Anchor = AnchorStyles.Left;
            TrackBar bright = Slider(0, 100, 10);
            int known = MonitorControl.KnownBrightness(d.Id);
            if (known >= 0) { bright.Value = known; bValue.Text = known + "%"; }
            else
            {
                bright.Enabled = false;
                bValue.Text = "reading\u2026";
                MonitorControl.ReadBrightness(d, delegate(int pct)
                {
                    if (bright.IsDisposed) return;
                    if (pct >= 0) { bright.Value = pct; bValue.Text = pct + "%"; bright.Enabled = true; }
                    else bValue.Text = "not supported";
                });
            }
            bright.Scroll += delegate
            {
                bValue.Text = bright.Value + "%";
                if (DisplayScheduler.Current != null) DisplayScheduler.Current.ManualBrightness(d.Id, bright.Value);
                MonitorControl.SetBrightness(d, bright.Value, null);
            };

            Label wValue = new Label();
            wValue.AutoSize = true;
            wValue.Anchor = AnchorStyles.Left;
            TrackBar warm = Slider(12, 65, 5); // hundreds of kelvin: 1200K .. 6500K
            warm.Value = Math.Max(12, Math.Min(65, MonitorControl.CurrentWarmth(d.Id) / 100));
            wValue.Text = Kelvin(warm.Value * 100);
            warm.Scroll += delegate
            {
                int k = warm.Value * 100;
                wValue.Text = Kelvin(k);
                if (DisplayScheduler.Current != null) DisplayScheduler.Current.ManualWarmth(d.Id, k);
                MonitorControl.SetWarmth(d, k);
            };

            AddRow(t, "Brightness", bright, bValue);
            AddRow(t, "Warmth", warm, wValue);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.AutoSize = true;
            buttons.Controls.Add(Button("Save as day", delegate { SaveProfile(d, "day", bright, warm); }));
            buttons.Controls.Add(Button("Save as night", delegate { SaveProfile(d, "night", bright, warm); }));
            DisplayProfile p;
            if (config.Profiles.TryGetValue(d.Name, out p))
            {
                Label current = new Label();
                current.AutoSize = true;
                current.Anchor = AnchorStyles.Left;
                current.Margin = new Padding(8, 8, 0, 0);
                current.ForeColor = SystemColors.GrayText;
                current.Text = string.Format("Day {0} {1}K, night {2} {3}K",
                    p.DayBrightness >= 0 ? p.DayBrightness + "%" : "-", p.DayTemp, p.NightBrightness >= 0 ? p.NightBrightness + "%" : "-", p.NightTemp);
                buttons.Controls.Add(current);
            }
            t.Controls.Add(buttons, 0, 2);
            t.SetColumnSpan(buttons, 3);
            return box;
        }

        private Control ScheduleBox()
        {
            GroupBox box = new GroupBox();
            box.Text = "Day / night schedule";
            box.AutoSize = true;
            box.Padding = new Padding(8, 4, 8, 8);
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.FlowDirection = FlowDirection.TopDown;
            f.AutoSize = true;
            f.Dock = DockStyle.Fill;
            box.Controls.Add(f);

            FlowLayoutPanel row = new FlowLayoutPanel();
            row.AutoSize = true;
            bool sun = config.Schedule == ScheduleMode.Sun;
            CheckBox on = new CheckBox();
            on.Text = "On";
            on.AutoSize = true;
            on.Checked = config.Schedule != ScheduleMode.Off;
            DateTimePicker day = TimePicker(config.DayStart);
            DateTimePicker night = TimePicker(config.NightStart);
            NumericUpDown fade = new NumericUpDown();
            fade.Minimum = 0;
            fade.Maximum = 180;
            fade.Width = Ui.Px(55);
            fade.Value = config.FadeMinutes;
            row.Controls.Add(on);
            row.Controls.Add(Caption("Day from"));
            row.Controls.Add(day);
            row.Controls.Add(Caption("Night from"));
            row.Controls.Add(night);
            row.Controls.Add(Caption("Fade"));
            row.Controls.Add(fade);
            row.Controls.Add(Caption("min"));
            row.Controls.Add(Button("Save", delegate
            {
                SaveDim();
                string times = day.Value.ToString("HH:mm") + " " + night.Value.ToString("HH:mm");
                if (on.Checked && !sun && day.Value.TimeOfDay == night.Value.TimeOfDay)
                {
                    TrayApp.Notify("Day and night can't start at the same time");
                    return;
                }
                // Following the sun: that line stays as it is, unless the schedule is turned off.
                bool saved = on.Checked && sun || TrayApp.SaveSetting("display", "schedule", on.Checked ? times : "off");
                if (!saved || !TrayApp.SaveSetting("display", "fade_minutes", ((int)fade.Value).ToString())) return;
                host.Reload();
                Close();
            }));
            if (sun)
            {
                day.Enabled = night.Enabled = false;
                row.Controls.Add(Caption("(follows sunrise and sunset: see keys.ini)"));
            }
            f.Controls.Add(row);

            Label status = new Label();
            status.AutoSize = true;
            status.ForeColor = SystemColors.GrayText;
            status.Text = DisplayScheduler.Current != null ? DisplayScheduler.Current.Status() : "";
            f.Controls.Add(status);
            return box;
        }

        private Control FullScreenBox()
        {
            GroupBox box = new GroupBox();
            box.Text = "Full-screen games and videos";
            box.AutoSize = true;
            box.Padding = new Padding(8, 4, 8, 8);
            FlowLayoutPanel row = new FlowLayoutPanel();
            row.AutoSize = true;
            row.Dock = DockStyle.Fill;
            box.Controls.Add(row);

            CheckBox on = new CheckBox();
            on.Text = "No warmth or dimming on that monitor";
            on.AutoSize = true;
            on.Checked = config.FullScreenBrightness >= 0;
            NumericUpDown bright = new NumericUpDown();
            bright.Minimum = 0;
            bright.Maximum = 100;
            bright.Increment = 5;
            bright.Width = Ui.Px(55);
            bright.Value = on.Checked ? config.FullScreenBrightness : 100;
            bright.Enabled = on.Checked;
            on.CheckedChanged += delegate { bright.Enabled = on.Checked; };
            row.Controls.Add(on);
            row.Controls.Add(Caption("Brightness"));
            row.Controls.Add(bright);
            row.Controls.Add(Caption("%"));
            row.Controls.Add(Button("Save", delegate
            {
                SaveDim();
                if (!TrayApp.SaveSetting("display", "full_screen", on.Checked ? (int)bright.Value + "%" : "off")) return;
                host.Reload();
                TrayApp.Notify(on.Checked ? "Full-screen games and videos: no warmth, brightness " + (int)bright.Value + "%" : "Full-screen games and videos: same as always");
                Close();
            }));
            return box;
        }

        // How much darker Caps+I makes the other monitor, in steps of 5%. It shows while you choose,
        // and is saved when the panel closes.
        private Control DimBox()
        {
            GroupBox box = new GroupBox();
            box.Text = "Dim the other monitor" + TrayApp.KeysFor(config, "dim_other");
            box.AutoSize = true;
            box.Padding = new Padding(8, 4, 8, 8);
            TableLayoutPanel t = new TableLayoutPanel();
            t.AutoSize = true;
            t.ColumnCount = 3;
            t.Dock = DockStyle.Fill;
            box.Controls.Add(t);

            Label value = new Label();
            value.AutoSize = true;
            value.Anchor = AnchorStyles.Left;
            value.Text = Darker(DimOverlay.Percent);
            TrackBar dim = Slider(0, 20, 2);
            dim.Value = (DimOverlay.Percent + 2) / 5;
            dim.Scroll += delegate
            {
                dimChanged = true;
                value.Text = Darker(dim.Value * 5);
                DimOverlay.Preview(dim.Value * 5);
            };
            AddRow(t, "Darker by", dim, value);
            return box;
        }

        private static string Darker(int percent)
        {
            return percent + "%" + (percent == 0 ? " (no change)" : percent == 100 ? " (black)" : "");
        }

        // Before anything reads keys.ini again.
        private void SaveDim()
        {
            if (!dimChanged) return;
            dimChanged = false;
            TrayApp.SaveSetting("display", "dim", DimOverlay.Percent + "%");
        }

        private void SaveProfile(Display d, string which, TrackBar bright, TrackBar warm)
        {
            SaveDim();
            string value = (bright.Enabled ? bright.Value + "% " : "") + (warm.Value * 100) + "K";
            if (!TrayApp.SaveSetting("display: " + d.Name, which, value)) return;
            host.Reload();
            TrayApp.Notify(string.Format("{0}: {1} setting saved ({2})", d.Name, which, value));
            Close();
        }

        private static string Kelvin(int k)
        {
            return k >= 6500 ? "6500K (neutral)" : k + "K";
        }

        private static TrackBar Slider(int min, int max, int tick)
        {
            TrackBar t = new TrackBar();
            t.Minimum = min;
            t.Maximum = max;
            t.TickFrequency = tick;
            t.SmallChange = 1;
            t.LargeChange = tick;
            t.Width = 260;
            return t;
        }

        private static DateTimePicker TimePicker(int minutes)
        {
            DateTimePicker p = new DateTimePicker();
            p.Format = DateTimePickerFormat.Custom;
            p.CustomFormat = "HH:mm";
            p.ShowUpDown = true;
            p.Width = Ui.Px(70);
            p.Value = DateTime.Today.AddMinutes(minutes);
            return p;
        }

        private static Label Caption(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Margin = new Padding(6, 6, 0, 0);
            return l;
        }

        private static Button Button(string text, EventHandler click)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.Click += click;
            return b;
        }

        private static void AddRow(TableLayoutPanel t, string caption, Control slider, Control value)
        {
            int row = t.RowCount;
            Label l = new Label();
            l.Text = caption;
            l.AutoSize = true;
            l.Anchor = AnchorStyles.Left;
            t.Controls.Add(l, 0, row);
            t.Controls.Add(slider, 1, row);
            t.Controls.Add(value, 2, row);
            t.RowCount = row + 1;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            open = null;
            SaveDim();
            DimOverlay.EndPreview();
            base.OnFormClosed(e);
        }
    }
}
