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
        // relative: change by value (0 = the configured step, sign from 'up'); else set to value.
        public static void Brightness(int value, bool relative, bool all)
        {
            List<Display> targets;
            using (new DpiScope())
            {
                List<Display> displays = Displays.All();
                targets = all ? displays : new List<Display> { Displays.AtCursor(displays) };
            }
            foreach (Display d in targets)
            {
                Display shown = d;
                if (relative)
                {
                    MonitorControl.ChangeBrightness(d, value, delegate(int pct)
                    {
                        if (pct >= 0 && DisplayScheduler.Current != null) DisplayScheduler.Current.ManualBrightness(shown.Name, pct);
                        TrayApp.Notify(pct >= 0 ? string.Format("{0}: brightness {1}%", shown.Label, pct) : shown.Name + " doesn't accept brightness changes");
                    });
                }
                else
                {
                    if (DisplayScheduler.Current != null) DisplayScheduler.Current.ManualBrightness(d.Name, value);
                    MonitorControl.SetBrightness(d, value, delegate(bool ok)
                    {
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
                if (all.Count < 2) { TrayApp.Notify("Only one monitor"); return; }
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

            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
            Deactivate += delegate { if (!saving) Close(); };
            Load += delegate { PlaceNearCursor(); };
        }

        private bool saving;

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
            int known = MonitorControl.KnownBrightness(d.Name);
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
                if (DisplayScheduler.Current != null) DisplayScheduler.Current.ManualBrightness(d.Name, bright.Value);
                MonitorControl.SetBrightness(d, bright.Value, null);
            };

            Label wValue = new Label();
            wValue.AutoSize = true;
            wValue.Anchor = AnchorStyles.Left;
            TrackBar warm = Slider(12, 65, 5); // hundreds of kelvin: 1200K .. 6500K
            warm.Value = Math.Max(12, Math.Min(65, MonitorControl.CurrentWarmth(d.Name) / 100));
            wValue.Text = Kelvin(warm.Value * 100);
            warm.Scroll += delegate
            {
                int k = warm.Value * 100;
                wValue.Text = Kelvin(k);
                if (DisplayScheduler.Current != null) DisplayScheduler.Current.ManualWarmth(d.Name, k);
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
            CheckBox on = new CheckBox();
            on.Text = "On";
            on.AutoSize = true;
            on.Checked = config.Schedule != ScheduleMode.Off;
            DateTimePicker day = TimePicker(config.DayStart);
            DateTimePicker night = TimePicker(config.NightStart);
            NumericUpDown fade = new NumericUpDown();
            fade.Minimum = 0;
            fade.Maximum = 180;
            fade.Width = 55;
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
                saving = true;
                string path = TrayApp.SettingsPath;
                IniWriter.Set(path, "display", "schedule", on.Checked ? day.Value.ToString("HH:mm") + " " + night.Value.ToString("HH:mm") : "off");
                IniWriter.Set(path, "display", "fade_minutes", ((int)fade.Value).ToString());
                saving = false;
                host.Reload();
                Close();
            }));
            if (config.Schedule == ScheduleMode.Sun)
            {
                day.Enabled = night.Enabled = false;
                row.Controls.Add(Caption("(sunrise/sunset from keys.ini; Save switches to these times)"));
            }
            f.Controls.Add(row);

            Label status = new Label();
            status.AutoSize = true;
            status.ForeColor = SystemColors.GrayText;
            status.Text = DisplayScheduler.Current != null ? DisplayScheduler.Current.Status() : "";
            f.Controls.Add(status);
            return box;
        }

        private void SaveProfile(Display d, string which, TrackBar bright, TrackBar warm)
        {
            saving = true;
            string value = (bright.Enabled ? bright.Value + "% " : "") + (warm.Value * 100) + "K";
            IniWriter.Set(TrayApp.SettingsPath, "display: " + d.Name, which, value);
            saving = false;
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
            p.Width = 70;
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
            base.OnFormClosed(e);
        }
    }
}
