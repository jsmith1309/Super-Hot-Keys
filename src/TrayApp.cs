using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SuperHotKey
{
    // The tray icon, its menus, and the glue between settings, hook and actions.
    internal sealed class TrayApp : ApplicationContext, IHost
    {
        private static TrayApp instance;

        private readonly AnchorForm anchor;   // invisible: target for Ui() calls and owner of popup menus
        private readonly InputQueue input;
        private readonly KeyboardHook hook;
        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip mainMenu;
        private readonly ContextMenuStrip listMenu;
        private readonly ToolStripMenuItem pauseItem;
        private readonly ToolStripMenuItem awakeItem;
        private readonly ToolStripMenuItem autostartItem;
        private readonly ToolStripMenuItem displaysMenu = new ToolStripMenuItem("Displays");
        private readonly ToolStripMenuItem wallpaperMenu = new ToolStripMenuItem("Wallpaper");
        private readonly ToolStripMenuItem breaksItem = new ToolStripMenuItem("Eye breaks");
        private readonly ToolStripMenuItem breakNowItem = new ToolStripMenuItem("Take an eye break now");
        private readonly DisplayScheduler scheduler = new DisplayScheduler();
        private readonly System.Collections.Generic.List<ToolStripItem> listItems = new System.Collections.Generic.List<ToolStripItem>();
        private readonly Timer lockTimer;
        private OsdForm osd;
        private KeyMap map;
        private bool paused;
        private bool awake;
        private DateTime awakeUntil = DateTime.MinValue;
        private Icon currentIcon;
        private IntPtr currentIconHandle;

        public static string SettingsPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "keys.ini"); }
        }

        public TrayApp()
        {
            instance = this;
            anchor = new AnchorForm();
            IntPtr unused = anchor.Handle; // create the window now, so Ui() works at once
            ClipTools.Owner = anchor.Handle;
            Native.AddClipboardFormatListener(anchor.Handle);
            Power.Attach(anchor.Handle);

            input = new InputQueue();
            hook = new KeyboardHook(this);
            Power.KeysHeld = hook.AnyHeld;
            Power.LastKey = hook.LastKey;

            mainMenu = new ContextMenuStrip();
            mainMenu.Items.Add("Show shortcuts", null, delegate { ShowList(); });
            pauseItem = new ToolStripMenuItem("Pause", null, delegate { TogglePause(); });
            mainMenu.Items.Add(pauseItem);
            awakeItem = new ToolStripMenuItem("Keep awake", null, delegate { KeepAwake(0); });
            mainMenu.Items.Add(awakeItem);
            autostartItem = new ToolStripMenuItem("Start with Windows", null, delegate { ToggleAutostart(); });
            mainMenu.Items.Add(autostartItem);
            breaksItem.Click += delegate { ToggleEyeBreaks(); };
            breakNowItem.Click += delegate { EyeBreaks.BreakNow(); };
            mainMenu.Items.Add(breaksItem);
            mainMenu.Items.Add(breakNowItem);
            mainMenu.Opening += delegate
            {
                breaksItem.Checked = EyeBreaks.Enabled && !EyeBreaks.Paused;
                breaksItem.Text = EyeBreaks.Enabled ? "Eye breaks (" + EyeBreaks.Status() + ")" : "Eye breaks";
            };
            mainMenu.Items.Add(displaysMenu);
            mainMenu.Items.Add(wallpaperMenu);
            displaysMenu.DropDownItems.Add("(loading)");
            wallpaperMenu.DropDownItems.Add("(loading)");
            displaysMenu.DropDownOpening += delegate { BuildDisplaysMenu(); };
            wallpaperMenu.DropDownOpening += delegate { BuildWallpaperMenu(); };
            // Read the Startup folder each time, in case the shortcut was added or removed by hand.
            mainMenu.Opening += delegate { autostartItem.Checked = Autostart.IsEnabled; };
            mainMenu.Items.Add(new ToolStripSeparator());
            mainMenu.Items.Add("Open settings (keys.ini)", null, delegate { WindowTools.Start(SettingsPath, ""); });
            mainMenu.Items.Add("Reload settings", null, delegate { Reload(); });
            mainMenu.Items.Add(new ToolStripSeparator());
            mainMenu.Items.Add("Exit", null, delegate { Quit(); });

            listMenu = new ContextMenuStrip();
            listMenu.ShowImageMargin = false;

            tray = new NotifyIcon();
            tray.ContextMenuStrip = mainMenu;
            tray.MouseUp += OnTrayMouseUp;

            LoadSettings(true);
            UpdateIcon();
            tray.Visible = true;

            hook.Start();

            // Something else (another program, the lock screen, waking from sleep) may
            // change a lock key, so check them every second.
            lockTimer = new Timer();
            lockTimer.Interval = 1000;
            lockTimer.Tick += delegate { EnforceLocks(); CheckAwakeTimer(); DailyStats.Tick(DateTime.Now); Crossing.Check(); };
            lockTimer.Start();

            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        }

        // ---- IHost ----

        public void Post(Action work)
        {
            input.Post(work);
        }

        public void Ui(Action work)
        {
            try
            {
                anchor.BeginInvoke(work);
            }
            catch (InvalidOperationException)
            {
                // shutting down
            }
        }

        public void TogglePause()
        {
            paused = !paused;
            hook.Paused = paused;
            pauseItem.Checked = paused;
            UpdateIcon();
            RebuildList();
            Notify(paused ? "SuperHotKey paused" : "SuperHotKey resumed");
        }

        public void Reload()
        {
            LoadSettings(false);
        }

        // minutes = 0: on/off. minutes < 0: off. minutes > 0: on for that long, then off by itself
        // (pressing it again while a timer runs sets the new time).
        public void KeepAwake(int minutes)
        {
            if (minutes < 0) SetAwake(false, DateTime.MinValue);
            else if (minutes == 0) SetAwake(!awake, DateTime.MinValue);
            else SetAwake(true, DateTime.Now.AddMinutes(minutes));
        }

        private void SetAwake(bool on, DateTime until)
        {
            awake = on;
            awakeUntil = on ? until : DateTime.MinValue;
            Power.KeepAwake = on;
            awakeItem.Checked = on;
            awakeItem.Text = on && until != DateTime.MinValue ? string.Format("Keep awake (until {0:HH:mm})", until) : "Keep awake";
            UpdateIcon();
            if (!on) Notify("Keep awake: off");
            else if (until == DateTime.MinValue) Notify("Keep awake: on");
            else Notify(string.Format("Keep awake until {0:HH:mm} ({1})", until, Duration(until - DateTime.Now)));
        }

        private static string Duration(TimeSpan t)
        {
            int m = (int)Math.Round(t.TotalMinutes);
            if (m < 60) return m + " min";
            return m % 60 == 0 ? string.Format("{0} h", m / 60) : string.Format("{0} h {1} min", m / 60, m % 60);
        }

        private void CheckAwakeTimer()
        {
            if (awake && awakeUntil != DateTime.MinValue && DateTime.Now >= awakeUntil) SetAwake(false, DateTime.MinValue);
        }

        private void ToggleAutostart()
        {
            try
            {
                if (Autostart.IsEnabled) Autostart.Disable();
                else Autostart.Enable();
                Notify(Autostart.IsEnabled ? "Start with Windows: on" : "Start with Windows: off");
            }
            catch (Exception e)
            {
                Log.Write("Changing Start with Windows failed: " + e);
                ShowError("Could not change Start with Windows:\r\n\r\n" + e.Message + "\r\n\r\nThe shortcut lives in:\r\n" + Autostart.ShortcutPath);
            }
        }

        public void ToggleEyeBreaks()
        {
            if (EyeBreaks.Enabled && EyeBreaks.Paused) { EyeBreaks.Resume(); return; }
            bool on = !EyeBreaks.Enabled;
            if (!SaveSetting("eye_breaks", "enabled", on ? "on" : "off")) return;
            LoadSettings(true);
            Notify(on ? "Eye breaks: on (" + EyeBreaks.Status() + ")" : "Eye breaks: off");
        }

        private void ToggleCrossing()
        {
            bool on = !Settings.SmoothCrossing;
            if (!SaveSetting("pointer", "smooth_crossing", on ? "on" : "off")) return;
            LoadSettings(true);
            Notify(on ? "Smooth pointer crossing: on" : "Smooth pointer crossing: off");
        }

        private void ToggleSticky()
        {
            bool on = Settings.StickyEdge == 0;
            if (!SaveSetting("pointer", "sticky_edge", on ? "on" : "off")) return;
            LoadSettings(true);
            Notify(on ? "Sticky edge: on. Push a little further to cross, or hold Ctrl" : "Sticky edge: off");
        }

        private void ToggleTaskbarSpace()
        {
            bool on = !Settings.TaskbarSpace;
            if (!SaveSetting("display", "taskbar_space", on ? "on" : "off")) return;
            LoadSettings(true);
            Notify(on ? "Keep windows off the taskbar: on" : "Keep windows off the taskbar: off");
        }

        private void SaveLevel(string monitor, double mm)
        {
            if (!SaveSetting("pointer", monitor, mm.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " mm") || !SaveSetting("pointer", "smooth_crossing", "on")) return;
            LoadSettings(true);
            Notify("Saved. The pointer now crosses level");
        }

        // Writes one setting into keys.ini (Reload to use it). False, with a message, if the file
        // can't be changed.
        public static bool SaveSetting(string section, string name, string value)
        {
            return Saved(delegate { IniWriter.Set(SettingsPath, section, name, value); });
        }

        // False (and a message) if keys.ini can't be written.
        internal static bool Saved(Action write)
        {
            try
            {
                write();
                return true;
            }
            catch (IOException e) { return NotSaved(e); }
            catch (UnauthorizedAccessException e) { return NotSaved(e); }
        }

        private static bool NotSaved(Exception e)
        {
            Log.Write("Saving to keys.ini failed: " + e.Message);
            Notify("Not saved. " + e.Message);
            return false;
        }

        public Config Settings
        {
            get { return map != null ? map.Config : new Config(); }
        }

        // Runs work on the UI thread from any thread (e.g. when a monitor command finishes).
        public static void RunOnUi(Action work)
        {
            if (instance != null) instance.Ui(work);
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            // Monitors were added, removed or rearranged: old monitor handles are invalid.
            MonitorControl.Forget();
            Ui(delegate { LineUp.Close(); scheduler.DisplaysChanged(); WindowTools.DisplaysChanged(); Crossing.DisplaysChanged(); });
        }

        private void BuildDisplaysMenu()
        {
            displaysMenu.DropDownItems.Clear();
            int on;
            using (new DpiScope()) on = Displays.All().Count;
            displaysMenu.DropDownItems.Add("Brightness and warmth\u2026" + KeysFor("display_panel"), null, delegate { DisplayPanel.Show(this, Settings); });
            ToolStripMenuItem dim = new ToolStripMenuItem("Dim the other monitor" + KeysFor("dim_other"), null, delegate { DimOverlay.Toggle(); });
            dim.Checked = DimOverlay.On;
            dim.Enabled = on > 1 || DimOverlay.On;
            displaysMenu.DropDownItems.Add(dim);
            ToolStripMenuItem sleep = new ToolStripMenuItem("Other monitor to sleep / wake" + KeysFor("monitor_power"), null, delegate { DisplayActions.TogglePowerOther(); });
            sleep.Enabled = on > 1;
            displaysMenu.DropDownItems.Add(sleep);
            displaysMenu.DropDownItems.Add(new ToolStripSeparator());
            ToolStripMenuItem cross = new ToolStripMenuItem("Smooth pointer crossing", null, delegate { ToggleCrossing(); });
            cross.Checked = Settings.SmoothCrossing;
            cross.Enabled = on > 1 || Settings.SmoothCrossing;
            displaysMenu.DropDownItems.Add(cross);
            ToolStripMenuItem edge = new ToolStripMenuItem("Sticky edge between the monitors", null, delegate { ToggleSticky(); });
            edge.Checked = Settings.StickyEdge > 0;
            edge.Enabled = on > 1 || edge.Checked;
            displaysMenu.DropDownItems.Add(edge);
            ToolStripMenuItem line = new ToolStripMenuItem("Line up the monitors for the pointer\u2026", null, delegate { LineUp.Show(Settings, SaveLevel); });
            line.Enabled = on > 1;
            displaysMenu.DropDownItems.Add(line);
            List<KeyValuePair<string, Action>> choices = DisplayLayout.Choices();
            displaysMenu.DropDownItems.Add(new ToolStripSeparator());
            ToolStripMenuItem room = new ToolStripMenuItem("Keep windows off the taskbar", null, delegate { ToggleTaskbarSpace(); });
            room.Checked = Settings.TaskbarSpace;
            displaysMenu.DropDownItems.Add(room);
            foreach (KeyValuePair<string, Action> c in choices)
            {
                Action act = c.Value;
                displaysMenu.DropDownItems.Add(c.Key + "\u2026", null, delegate { act(); });
            }
        }

        // "  (Caps+B)": the shortcut that runs this action, or nothing if it has none.
        private string KeysFor(string action)
        {
            return KeysFor(Settings, action);
        }

        internal static string KeysFor(Config c, string action)
        {
            Binding b = c.Bindings.Find(delegate(Binding x) { return x.Action == action && x.App == null; });
            return b == null ? "" : "  (" + b.Combo + ")";
        }

        private void BuildWallpaperMenu()
        {
            wallpaperMenu.DropDownItems.Clear();
            Config c = Settings;
            wallpaperMenu.DropDownItems.Add("Next picture" + KeysFor("next_wallpaper"), null, delegate { Wallpaper.Next(true); });
            wallpaperMenu.DropDownItems.Add(new ToolStripSeparator());
            List<Display> displays;
            using (new DpiScope()) displays = Displays.All();
            foreach (Display d in displays)
            {
                string folder;
                c.WallpaperFolders.TryGetValue(d.Name, out folder);
                string model = d.Name;
                string label = string.Format("{0}: {1}", d.Label, string.IsNullOrEmpty(folder) ? "choose a folder\u2026" : Shorten(folder) + "\u2026");
                string current = folder;
                wallpaperMenu.DropDownItems.Add(label.Replace("&", "&&"), null, delegate { ChooseWallpaperFolder(model, current); });
            }
            wallpaperMenu.DropDownItems.Add(new ToolStripSeparator());
            ToolStripMenuItem every = new ToolStripMenuItem("Change every");
            int[] minutes = { 0, 5, 15, 30, 60, 180, 1440 };
            string[] names = { "Off", "5 minutes", "15 minutes", "30 minutes", "1 hour", "3 hours", "Day" };
            for (int i = 0; i < minutes.Length; i++)
            {
                int m = minutes[i];
                ToolStripMenuItem item = new ToolStripMenuItem(names[i], null, delegate
                {
                    if (!SaveSetting("wallpaper", "every", m.ToString())) return;
                    LoadSettings(true);
                    Notify(m == 0 ? "Wallpaper slideshow: off" : "Wallpaper changes every " + names[Array.IndexOf(minutes, m)].ToLowerInvariant());
                });
                item.Checked = c.WallpaperMinutes == m;
                every.DropDownItems.Add(item);
            }
            wallpaperMenu.DropDownItems.Add(every);
            wallpaperMenu.DropDownItems.Add(new ToolStripSeparator());
            ToolStripMenuItem note = new ToolStripMenuItem("Tip: set Windows' own Background to \"Picture\", not \"Slideshow\"");
            note.Enabled = false;
            wallpaperMenu.DropDownItems.Add(note);
        }

        private void ChooseWallpaperFolder(string model, string current)
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Wallpaper pictures for " + model;
                if (!string.IsNullOrEmpty(current) && System.IO.Directory.Exists(current)) dlg.SelectedPath = current;
                if (dlg.ShowDialog() != DialogResult.OK) return;
                if (!SaveSetting("wallpaper", model, dlg.SelectedPath)) return;
                // A folder without an interval yet: start with 30 minutes.
                if (Settings.WallpaperMinutes == 0) SaveSetting("wallpaper", "every", "30");
                LoadSettings(true);
                Wallpaper.Next(true);
            }
        }

        private static string Shorten(string path)
        {
            return path.Length <= 45 ? path : path.Substring(0, 18) + "\u2026" + path.Substring(path.Length - 24);
        }

        public void ShowInfoList(string name)
        {
            InfoList list = map == null ? null : map.Config.FindList(name);
            if (list != null) ShowInfoList(list);
        }

        public static void ShowKeyCounts()
        {
            if (!KeyCounts.On) { Notify("Keys aren't counted one by one. To do that, set daily_stats = keys under [settings] in keys.ini"); return; }
            DailyStats.Save(DateTime.Now);
            if (instance != null) instance.ShowInfoList(KeyCounts.Table());
        }

        public static void ShowStats()
        {
            if (!DailyStats.On) { Notify("Daily stats are off. To count, set daily_stats = on under [settings] in keys.ini"); return; }
            DailyStats.Save(DateTime.Now);
            if (instance != null) instance.ShowInfoList(DailyStats.Table(DateTime.Now));
        }

        private void ShowInfoList(InfoList list)
        {
            ContextMenuStrip menu = InfoMenu(list);
            menu.Closed += delegate { anchor.BeginInvoke((Action)menu.Dispose); };
            ShowPopup(menu);
        }

        internal static ContextMenuStrip InfoMenu(InfoList list)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.ShowImageMargin = false;
            AddHeader(menu, list.Name);
            foreach (InfoRow row in list.Rows)
            {
                if (row.Keys == null)
                {
                    if (menu.Items.Count > 1) menu.Items.Add(new ToolStripSeparator());
                    AddHeader(menu, row.Text);
                }
                else AddRow(menu, row.Text, row.Keys);
            }
            return menu;
        }

        public void ShowPopup(ContextMenuStrip menu)
        {
            IntPtr previous = Native.GetForegroundWindow();
            Point p = Cursor.Position;
            anchor.Location = p;
            anchor.Show();
            // A menu only gets the keyboard (arrows, Enter, &-letters) when its window is in front.
            Input.Mask();
            Native.SetForegroundWindow(anchor.Handle);
            anchor.Activate();

            ToolStripDropDownClosedEventHandler closed = null;
            menu.Tag = null;
            closed = delegate
            {
                menu.Closed -= closed;
                anchor.BeginInvoke((Action)delegate
                {
                    anchor.Hide();
                    // A menu that picks a window (e.g. the windows on one monitor) puts it in Tag.
                    // Read here, not earlier: a menu closes just before its item's Click runs.
                    object chosen = menu.Tag;
                    if (chosen is IntPtr) WindowTools.Activate((IntPtr)chosen);
                    else if (previous != IntPtr.Zero) Native.SetForegroundWindow(previous);
                });
            };
            menu.Closed += closed;
            menu.Show(anchor, new Point(0, 0));
        }

        // A short message near the bottom of the screen, gone after a moment.
        public static void Notify(string text)
        {
            Notify(text, Color.Empty);
        }

        // With a colour: a small swatch of it is shown before the text.
        public static void Notify(string text, Color swatch)
        {
            if (Scenes.Collect(text) || instance == null) return;
            if (instance.osd == null) instance.osd = new OsdForm();
            instance.osd.ShowText(text, swatch);
        }

        // ---- settings ----

        private void LoadSettings(bool startup)
        {
            string path = SettingsPath;
            Config c;
            try
            {
                if (!File.Exists(path)) WriteDefaultSettings(path);
                c = Config.Load(path);
            }
            catch (Exception e)
            {
                Log.Write("Reading keys.ini failed: " + e);
                ShowError("SuperHotKey could not read its settings file:\r\n" + path + "\r\n\r\n" + e.Message
                    + (map != null ? "\r\n\r\nThe previous settings stay in use." : ""));
                if (map == null)
                {
                    map = new KeyMap(new Config());
                    hook.Map = map;
                    RebuildList();
                }
                return;
            }

            map = new KeyMap(c);
            hook.Map = map;
            WindowTools.ApplyBorderSetting(c.TopmostBorder);
            DimOverlay.SetPercent(c.DimPercent);
            scheduler.Apply(c);
            Wallpaper.Apply(c);
            EyeBreaks.Apply(c);
            AppRules.Apply(c);
            DailyStats.Apply(c);
            Crossing.Apply(c);
            TaskbarSpace.Apply(c);
            RebuildList();
            ResetLockGuard();
            EnforceLocks();

            if (c.Errors.Count > 0)
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Some lines in keys.ini were skipped:");
                sb.AppendLine();
                int shown = 0;
                foreach (string err in c.Errors)
                {
                    if (++shown > 15) { sb.AppendLine("..."); break; }
                    sb.AppendLine(err);
                }
                sb.AppendLine();
                sb.Append("The other lines are in use. Fix the file, then choose Reload settings from the tray icon.");
                ShowError(sb.ToString());
            }
            else if (!startup)
            {
                Notify(string.Format("Settings reloaded: {0} shortcuts, {1} snippets", c.Bindings.Count, c.Snippets.Count));
            }
        }

        private static void WriteDefaultSettings(string path)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("SuperHotKey.keys.ini"))
            using (FileStream f = File.Create(path))
            {
                s.CopyTo(f);
            }
        }

        private void ShowError(string text)
        {
            // Not modal to the caller: the app keeps running while the box is open.
            Ui(delegate { MessageBox.Show(text, "SuperHotKey", MessageBoxButtons.OK, MessageBoxIcon.Warning); });
        }

        // Lock-key fixes in a row that didn't take effect, per key. Guards against flipping a key
        // back and forth for ever if Windows ever reported a stale state.
        private readonly int[] failedFixes = new int[256];
        private const int MaxFailedFixes = 2;

        private void ResetLockGuard()
        {
            Array.Clear(failedFixes, 0, failedFixes.Length);
        }

        private void EnforceLocks()
        {
            // Windows would ignore the correction; trying anyway would use up the two attempts.
            if (map == null || OutOfReach.Now()) return;
            Config c = map.Config;
            Enforce(VK.NumLock, c.NumLock);
            Enforce(VK.Capital, c.CapsLock);
            Enforce(VK.Scroll, c.ScrollLock);
        }

        private void Enforce(int vk, LockMode mode)
        {
            if (mode == LockMode.Free) return;
            bool on = (Native.GetKeyState(vk) & 1) != 0;
            if (on == (mode == LockMode.On))
            {
                failedFixes[vk] = 0;
                return;
            }
            if (failedFixes[vk] >= MaxFailedFixes) return;
            if (++failedFixes[vk] == MaxFailedFixes)
                Log.Write(string.Format("{0} didn't change when set; stopped correcting it until the next reload, wake-up or unlock.", KeyNames.KeyName(vk)));
            input.Post(delegate { Input.Tap(vk); });
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) Ui(delegate { ResetLockGuard(); EnforceLocks(); });
            if (e.Mode == PowerModes.Suspend) Ui(delegate { EyeBreaks.Suspending(); DailyStats.Save(DateTime.Now); });
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.SessionUnlock) hook.ForgetHeldKeys();
            if (e.Reason == SessionSwitchReason.SessionLock) Ui(delegate { EyeBreaks.SessionLocked(true); });
            if (e.Reason == SessionSwitchReason.SessionUnlock) Ui(delegate { EyeBreaks.SessionLocked(false); });
            if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.ConsoleConnect
                || e.Reason == SessionSwitchReason.RemoteConnect)
                Ui(delegate { ResetLockGuard(); EnforceLocks(); });
        }

        // ---- tray ----

        private void OnTrayMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) ShowList();
        }

        // Shows the shortcut list where the tray menu would appear. NotifyIcon only exposes
        // this for its own menu, so swap the list in and call its private ShowContextMenu.
        private void ShowList()
        {
            MethodInfo show = typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic);
            if (show == null)
            {
                listMenu.Show(Cursor.Position);
                return;
            }
            tray.ContextMenuStrip = listMenu;
            try
            {
                show.Invoke(tray, null);
            }
            finally
            {
                tray.ContextMenuStrip = mainMenu;
            }
        }

        private void RebuildList()
        {
            listMenu.SuspendLayout();
            listMenu.Items.Clear();

            AddHeader(paused ? PausedHeader() : "SuperHotKey: shortcuts");
            if (map != null)
            {
                Config c = map.Config;
                Dictionary<string, ToolStripMenuItem> groups = new Dictionary<string, ToolStripMenuItem>();
                foreach (Binding b in c.Bindings)
                {
                    string combo = b.Combo;
                    if (b == map.CapsTap) combo = "CapsLock (tap)";
                    if (b.Action == "snap" || b.Action == "layout" || b.Action == "scene")
                    {
                        // In submenus: there are many, and the list has to fit on the screen.
                        ToolStripMenuItem group;
                        if (!groups.TryGetValue(b.Action, out group))
                        {
                            group = new ToolStripMenuItem(b.Action == "snap" ? "Snap the window to part of its monitor" : b.Action == "layout" ? "Window layouts: save and put back" : "Scenes: several things at once");
                            ((ToolStripDropDownMenu)group.DropDown).ShowImageMargin = false;
                            listMenu.Items.Add(group);
                            groups[b.Action] = group;
                        }
                        group.DropDownItems.Add(Row(b.Description, combo));
                        continue;
                    }
                    AddRow(b.Description, combo);
                }
                if (c.Snippets.Count > 0)
                {
                    listMenu.Items.Add(new ToolStripSeparator());
                    AddHeader("Snippets: type the trigger");
                    foreach (Snippet s in c.Snippets) AddRow(Preview(s.Text), s.Trigger);
                }
                listMenu.Items.Add(new ToolStripSeparator());
                AddHeader(string.Format("NumLock {0}, CapsLock {1}, ScrollLock {2}",
                    LockText(c.NumLock), LockText(c.CapsLock), LockText(c.ScrollLock)));
                if (c.CapsLock != LockMode.Free) AddHeader("Caps+ means: hold CapsLock and press the key");
            }
            listMenu.ResumeLayout();

            // One right-click menu entry per [list: NAME], after "Show shortcuts".
            foreach (ToolStripItem old in listItems) mainMenu.Items.Remove(old);
            listItems.Clear();
            if (map != null)
            {
                int at = 1;
                foreach (InfoList l in map.Config.Lists)
                {
                    string name = l.Name;
                    ToolStripMenuItem item = new ToolStripMenuItem(Escape(name), null, delegate { ShowInfoList(name); });
                    mainMenu.Items.Insert(at++, item);
                    listItems.Add(item);
                }
            }

            int count = map == null ? 0 : map.Config.Bindings.Count;
            string admin = ShellLauncher.IsElevated ? " (admin)" : "";
            tray.Text = paused ? "SuperHotKey (paused)" + admin : string.Format("SuperHotKey{0}: {1} shortcuts. Click for the list.", admin, count);
        }

        // "SuperHotKey: paused (Win+ScrollLock or Win+NumLock resumes)", from the pause lines in keys.ini.
        private string PausedHeader()
        {
            System.Collections.Generic.List<string> combos = new System.Collections.Generic.List<string>();
            if (map != null)
            {
                foreach (Binding b in map.Config.Bindings)
                {
                    if (b.Action == "pause") combos.Add(b.Combo);
                }
            }
            if (combos.Count == 0) return "SuperHotKey: paused (the tray menu resumes)";
            return string.Format("SuperHotKey: paused ({0} resumes)", string.Join(" or ", combos.ToArray()));
        }

        private void AddHeader(string text)
        {
            AddHeader(listMenu, text);
        }

        private void AddRow(string description, string combo)
        {
            AddRow(listMenu, description, combo);
        }

        private static void AddHeader(ContextMenuStrip menu, string text)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(Escape(text));
            item.Enabled = false;
            menu.Items.Add(item);
        }

        // The description on the left, the keys right-aligned, as in a menu's shortcut column.
        private static void AddRow(ContextMenuStrip menu, string description, string keys)
        {
            menu.Items.Add(Row(description, keys));
        }

        private static ToolStripMenuItem Row(string description, string keys)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(Escape(description));
            item.ShortcutKeyDisplayString = keys.Replace("&", "&&");
            return item;
        }

        private static string Escape(string s)
        {
            return s.Replace("&", "&&");
        }

        private static string Preview(string text)
        {
            string s = text.Replace("{enter}", " \u21B5 ").Replace("{date}", "today's date");
            s = System.Text.RegularExpressions.Regex.Replace(s, @"\{date:([^}]*)\}", "today's date ($1)");
            return s.Length > 40 ? s.Substring(0, 39) + "\u2026" : s;
        }

        private static string LockText(LockMode m)
        {
            return m == LockMode.On ? "always on" : m == LockMode.Off ? "always off" : "free";
        }

        private void UpdateIcon()
        {
            int size = Math.Max(16, SystemInformation.SmallIconSize.Width);
            using (Bitmap bmp = new Bitmap(size, size))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.Transparent);

                    Color fill = paused ? Color.FromArgb(120, 120, 120) : Color.FromArgb(37, 99, 235);
                    float r = size / 4f;
                    using (GraphicsPath path = RoundedRect(new RectangleF(0.5f, 0.5f, size - 1f, size - 1f), r))
                    using (SolidBrush brush = new SolidBrush(fill))
                    {
                        g.FillPath(brush, path);
                    }
                    using (Font font = new Font("Segoe UI", size * 0.66f, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString("S", font, Brushes.White, new RectangleF(0, -size * 0.04f, size, size), sf);
                    }
                    if (awake)
                    {
                        float d = size * 0.42f;
                        RectangleF dot = new RectangleF(size - d, 0, d, d);
                        using (SolidBrush amber = new SolidBrush(Color.FromArgb(245, 158, 11)))
                            g.FillEllipse(amber, dot);
                        using (Pen pen = new Pen(Color.White, Math.Max(1f, size / 16f)))
                            g.DrawEllipse(pen, dot);
                    }
                }
                IntPtr handle = bmp.GetHicon();
                Icon icon = Icon.FromHandle(handle);
                tray.Icon = icon;
                if (currentIcon != null) currentIcon.Dispose();
                if (currentIconHandle != IntPtr.Zero) Native.DestroyIcon(currentIconHandle);
                currentIcon = icon;
                currentIconHandle = handle;
            }
        }

        private static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private void Quit()
        {
            scheduler.Stop();
            DimOverlay.Stop();
            EyeBreaks.Stop();
            AppRules.Stop();
            Crossing.Stop();
            LineUp.Close();
            LayoutOpener.Stop();
            TaskbarSpace.Stop();
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            lockTimer.Stop();
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            hook.Stop();
            input.Stop();
            DailyStats.Save(DateTime.Now);
            Power.Stop();
            WindowTools.ReleaseAll();
            tray.Visible = false;
            tray.Dispose();
            ExitThread();
        }
    }

    // An invisible, 1x1 window. Popup menus need a window of ours in front to get the keyboard.
    internal sealed class AnchorForm : Form
    {
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_POWERBROADCAST && m.WParam.ToInt64() == Native.PBT_POWERSETTINGCHANGE) Power.SettingChanged(m.LParam);
            if (m.Msg == Native.WM_INPUT) Power.MouseInput(m.LParam);
            if (m.Msg == Native.WM_CLIPBOARDUPDATE) ClipTools.Changed();
            base.WndProc(ref m);
        }

        public AnchorForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(1, 1);
            Opacity = 0;
            TopMost = true;
            Text = "SuperHotKey";
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW: not in Alt+Tab
                return cp;
            }
        }
    }

    // The short on-screen message (e.g. "Keep awake: on"). Never takes focus, ignores the mouse.
    internal sealed class OsdForm : Form
    {
        private readonly Label label;
        private readonly Panel swatch;
        private readonly Timer timer;

        public OsdForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.FromArgb(32, 32, 32);
            Text = "SuperHotKey";

            label = new Label();
            label.AutoSize = true;
            label.ForeColor = Color.White;
            label.Font = new Font("Segoe UI", 11f);
            label.Location = new Point(14, 9);
            Controls.Add(label);

            swatch = new Panel();
            swatch.BorderStyle = BorderStyle.FixedSingle;
            swatch.Visible = false;
            Controls.Add(swatch);

            timer = new Timer();
            timer.Tick += delegate { timer.Stop(); Hide(); };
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

        public void ShowText(string text, Color swatchColor)
        {
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            label.MaximumSize = new Size(Math.Min(area.Width - 120, Ui.Px(600)), 0); // long messages wrap
            label.Text = text;
            timer.Interval = Math.Min(8000, 1400 + 50 * Math.Max(0, text.Length - 30)); // and stay longer
            Size s = label.PreferredSize;
            int left = 14;
            if (swatchColor.IsEmpty) swatch.Visible = false;
            else
            {
                swatch.BackColor = swatchColor;
                swatch.Size = new Size(s.Height, s.Height);
                swatch.Location = new Point(14, 9);
                swatch.Visible = true;
                left += s.Height + 8;
            }
            label.Location = new Point(left, 9);
            ClientSize = new Size(left + s.Width + 14, s.Height + 18);
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Bottom - Height - 60);
            if (!Visible) Show();
            timer.Stop();
            timer.Start();
        }
    }
}
