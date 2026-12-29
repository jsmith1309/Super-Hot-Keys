using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace SuperHotKey
{
    internal enum Phase { Down, Repeat, Up }

    // What an action needs from the running app. Implemented by TrayApp.
    internal interface IHost
    {
        void Post(Action work);   // run on the input thread (in order, never blocked by the UI)
        void Ui(Action work);     // run on the UI thread
        void TogglePause();       // UI thread only
        void Reload();            // UI thread only
        void KeepAwake(int minutes); // UI thread only. 0 = on/off; otherwise on for that many minutes
        void ShowPopup(ContextMenuStrip menu); // UI thread only: show a menu at the mouse pointer
        void ShowInfoList(string name);       // UI thread only: show a [list: NAME] section at the mouse pointer
        Config Settings { get; }              // the settings in use
        void ToggleEyeBreaks();               // UI thread only
    }

    internal sealed class ActionDef
    {
        public string Name;
        public string Usage;          // shown in README and in error messages
        public bool Repeats;          // run again on key auto-repeat
        public bool Wildcard;         // also fires when extra Ctrl/Shift/Alt/Win are held (Caps combos only)
        public bool WorksWhilePaused;
        public Func<Binding, string> Validate;    // returns an error, or null; may fill Binding.Data
        public Action<IHost, Binding, Phase> Run;  // called on the hook thread: must only queue work
    }

    internal struct LayoutCall
    {
        public bool Save, Open; // Open: also open the apps that are missing, without asking
        public string Name;

        public LayoutCall(string name, bool save, bool open) { Name = name; Save = save; Open = open; }
        public override string ToString() { return (Save ? "save " : Open ? "open " : "") + Name; }
    }

    // The action table: name -> what it does. To add an action, add one Register call below.
    internal static class Actions
    {
        private static readonly Dictionary<string, ActionDef> table = new Dictionary<string, ActionDef>();

        public static ActionDef Get(string name)
        {
            ActionDef d;
            return table.TryGetValue(name, out d) ? d : null;
        }

        public static IEnumerable<ActionDef> All { get { return table.Values; } }

        private static ActionDef Register(string name, string usage, Action<IHost, Binding, Phase> run)
        {
            ActionDef d = new ActionDef();
            d.Name = name;
            d.Usage = usage;
            d.Run = run;
            table[name] = d;
            return d;
        }

        static Actions()
        {
            ActionDef d;

            // mouse_key left|right: hold the key to hold the mouse button.
            d = Register("mouse_key", "mouse_key left|right", delegate(IHost h, Binding b, Phase p)
            {
                bool right = (bool)b.Data;
                if (p == Phase.Down) h.Post(delegate { Input.MouseButton(right, true); });
                else if (p == Phase.Up) h.Post(delegate { Input.MouseButton(right, false); });
            });
            d.Validate = delegate(Binding b)
            {
                string a = b.Args.ToLowerInvariant();
                if (a == "left") { b.Data = false; return null; }
                if (a == "right") { b.Data = true; return null; }
                return "expected left or right";
            };

            // send COMBO: press a key or combination, e.g. Volume_Down or Ctrl+Shift+Esc.
            d = Register("send", "send KEY  (a key or combo such as Volume_Down or Ctrl+Shift+Esc)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Up) return;
                int[] k = (int[])b.Data;
                h.Post(delegate { Input.SendCombo(k[0], k[1]); });
            });
            d.Repeats = true;
            d.Validate = delegate(Binding b)
            {
                int vk, mods;
                string err = KeyNames.TryParseCombo(b.Args, false, out vk, out mods);
                if (err != null) return err;
                b.Data = new int[] { vk, mods };
                return null;
            };

            // remap KEY: the combo acts as KEY, held for as long as it is held. Extra modifiers pass through.
            d = Register("remap", "remap KEY  (e.g. remap Left: Caps+Shift+H then selects to the left)", delegate(IHost h, Binding b, Phase p)
            {
                int vk = (int)b.Data;
                if (p == Phase.Up) h.Post(delegate { Input.Key(vk, false); });
                else h.Post(delegate { Input.Key(vk, true); });
            });
            d.Repeats = true;
            d.Wildcard = true;
            d.Validate = delegate(Binding b)
            {
                int vk;
                if (!KeyNames.TryParseKey(b.Args, out vk)) return string.Format("unknown key '{0}'", b.Args);
                b.Data = vk;
                return null;
            };

            // type TEXT: types the text. {date:FORMAT}, {enter} and {tab} are replaced.
            d = Register("type", "type TEXT  ({date:FORMAT}, {enter} and {tab} are replaced)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                string text = TextTemplate.Expand(b.Args, DateTime.Now);
                h.Post(delegate { Input.TypeText(text); });
            });
            d.Validate = delegate(Binding b) { return b.Args.Length == 0 ? "missing text" : null; };

            d = Register("sleep", "sleep", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(Power.Sleep);
            });
            d.Validate = NoArgs;

            d = Register("screens_off", "screens_off  (turn all screens off while the PC keeps working; a key or the mouse turns them on)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                h.Ui(delegate
                {
                    TrayApp.Notify("Screens off. The PC keeps working");
                    Power.ScreensOff();
                });
            });
            d.Validate = NoArgs;

            d = Register("pause", "pause  (pause or resume all other shortcuts)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(h.TogglePause);
            });
            d.WorksWhilePaused = true;
            d.Validate = NoArgs;

            d = Register("reload", "reload  (re-read keys.ini)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(h.Reload);
            });
            d.Validate = NoArgs;

            d = Register("case_menu", "case_menu  (change case of the selected text)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(delegate { CaseMenu.Show(h); });
            });
            d.Validate = NoArgs;

            // run TARGET [ARGS]: start a program, document, folder or URL.
            d = Register("run", "run TARGET [ARGUMENTS]  (a program, file, folder or URL; use quotes around paths with spaces)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                List<string> a = (List<string>)b.Data;
                h.Ui(delegate { WindowTools.Start(a[0], JoinArgs(a, 1)); });
            });
            d.Validate = delegate(Binding b)
            {
                List<string> a = Config.SplitArgs(b.Args);
                if (a.Count == 0) return "missing program, file or URL";
                b.Data = a;
                return null;
            };

            // app PROCESS TARGET [ARGS]: focus the app's window if it's running (again: next window), else start it.
            d = Register("app", "app PROCESS_NAME TARGET [ARGUMENTS]  (focus the app if it's open, otherwise start it)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                List<string> a = (List<string>)b.Data;
                h.Ui(delegate { WindowTools.FocusOrStart(a[0], a[1], JoinArgs(a, 2)); });
            });
            d.Validate = delegate(Binding b)
            {
                List<string> a = Config.SplitArgs(b.Args);
                if (a.Count < 2) return "expected a process name and a program to start, e.g. app chrome \"C:\\...\\chrome.exe\"";
                if (a[0].EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) a[0] = a[0].Substring(0, a[0].Length - 4);
                b.Data = a;
                return null;
            };

            d = Register("paste_plain", "paste_plain  (paste the clipboard as plain text)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(ClipTools.PastePlain);
            });
            d.Validate = NoArgs;

            d = Register("google", "google [URL]  (search the selected text; URL defaults to Google, {q} marks where the text goes)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                string url = b.Args.Length > 0 ? b.Args : "https://www.google.com/search?q={q}";
                h.Ui(delegate { ClipTools.SearchSelection(url); });
            });
            d.Validate = delegate(Binding b)
            {
                if (b.Args.Length > 0 && b.Args.IndexOf("{q}", StringComparison.Ordinal) < 0) return "the URL needs {q} where the text goes";
                return null;
            };

            d = Register("topmost", "topmost  (toggle always-on-top for the active window)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(WindowTools.ToggleTopmost);
            });
            d.Validate = NoArgs;

            d = Register("next_monitor", "next_monitor  (move the active window to the next monitor)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(WindowTools.MoveToNextMonitor);
            });
            d.Validate = NoArgs;

            d = Register("snap", "snap SLOT  (put the active window in a part of its monitor: half 1-2, third 1-3, two_thirds 1-2, quarter 1-4, centre, full, LEFT TOP WIDTH HEIGHT in percent, or back)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                SnapSlot slot = (SnapSlot)b.Data;
                h.Ui(delegate { Snapper.SnapActive(slot); });
            });
            d.Validate = delegate(Binding b)
            {
                if (b.Args.Trim().ToLowerInvariant() == "back") { b.Data = null; return null; }
                b.Data = SnapSlot.Parse(b.Args);
                return b.Data == null ? SnapSlot.Expected : null;
            };

            // layout NAME: puts the open windows back as saved. layout save NAME: saves them.
            d = Register("layout", "layout [save|open] NAME  (put the open windows back where they were in layout NAME; save = remember where they are now; open = also open the apps that are missing)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                LayoutCall l = (LayoutCall)b.Data;
                h.Ui(delegate
                {
                    if (l.Save) { WindowLayouts.Save(l.Name); return; }
                    Binding save = h.Settings.Bindings.Find(delegate(Binding x) { return x.Action == "layout" && x.Data.Equals(new LayoutCall(l.Name, true, false)); });
                    WindowLayouts.Restore(l.Name, b.Combo, save == null ? null : save.Combo, l.Open);
                });
            });
            d.Validate = delegate(Binding b)
            {
                string[] words = b.Args.ToLowerInvariant().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                bool save = words.Length > 0 && words[0] == "save", open = words.Length > 0 && words[0] == "open";
                int skip = save || open ? 1 : 0;
                string name = string.Join(" ", words, skip, words.Length - skip);
                if (name.Length == 0) return "missing layout name, e.g. layout 1 or layout save 1";
                if (name.IndexOfAny(new[] { '[', ']' }) >= 0) return "a layout name can't have [ or ]";
                b.Data = new LayoutCall(name, save, open);
                return null;
            };

            Register("app_rule", "app_rule  (always open this app where its window is now: writes its [app_rules] line; again to undo)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(delegate { RuleHere.Press(h, b.Combo); });
            }).Validate = NoArgs;

            // scene NAME: runs the lines of [scene: NAME] (whether there is one is checked after reading the whole file).
            d = Register("scene", "scene NAME  (run the actions of the [scene: NAME] section, one after the other)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(delegate { Scenes.Run(h, b.Args, b.Combo); });
            });
            d.Validate = delegate(Binding b) { return b.Args.Length > 0 ? null : "missing scene name, e.g. scene Work"; };

            d = Register("stats", "stats [keys]  (how far the pointer travelled, keys pressed and eye breaks taken, per day; keys = how often each key was pressed; needs daily_stats = on, or keys)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                if (b.Args.Length > 0) h.Ui(TrayApp.ShowKeyCounts);
                else h.Ui(TrayApp.ShowStats);
            });
            d.Validate = delegate(Binding b)
            {
                return b.Args.Length == 0 || b.Args.Equals("keys", StringComparison.OrdinalIgnoreCase) ? null : "expected nothing, or keys";
            };

            // show_list NAME: shows the [list: NAME] section of keys.ini at the mouse pointer.
            d = Register("show_list", "show_list NAME  (show the [list: NAME] section, e.g. a keyboard's Fn keys)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                string name = b.Args;
                h.Ui(delegate { h.ShowInfoList(name); });
            });
            d.Validate = delegate(Binding b) { return b.Args.Length == 0 ? "missing list name" : null; };

            d = Register("keep_awake", "keep_awake [MINUTES|off]  (nothing: on/off; a number: on for that many minutes)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                int minutes = (int)b.Data;
                h.Ui(delegate { h.KeepAwake(minutes); });
            });
            d.Validate = delegate(Binding b)
            {
                int minutes = 0;
                if (b.Args.ToLowerInvariant() == "off") { b.Data = -1; return null; }
                if (b.Args.Length > 0 && (!int.TryParse(b.Args, out minutes) || minutes < 1 || minutes > 7 * 24 * 60))
                    return "expected a number of minutes (1 to 10080), off, or nothing for on/off";
                b.Data = minutes;
                return null;
            };

            d = Register("window_hopper", "window_hopper  (next window of the app in front)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(WindowTools.HopWithinApp);
            });
            d.Validate = NoArgs;

            d = Register("monitor_windows", "monitor_windows  (menu of the windows on the monitor under the pointer)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(delegate { WindowTools.ShowMonitorWindows(h); });
            });
            d.Validate = NoArgs;

            d = Register("paste_menu", "paste_menu  (paste the clipboard text in a chosen format)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(delegate { PasteMenu.Show(h); });
            });
            d.Validate = NoArgs;

            d = Register("color_picker", "color_picker [hex|rgb]  (copy the colour under the pointer)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                string format = b.Args;
                h.Ui(delegate { ColorPicker.Pick(format); });
            });
            d.Validate = delegate(Binding b)
            {
                string a = b.Args.ToLowerInvariant();
                return a.Length == 0 || a == "hex" || a == "rgb" ? null : "expected hex or rgb";
            };

            d = Register("rescue_windows", "rescue_windows  (bring windows that are off screen back)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(WindowTools.RescueWindows);
            });
            d.Validate = NoArgs;

            d = Register("minimize_monitor", "minimize_monitor  (minimise all windows on the monitor under the pointer; again restores them)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(WindowTools.MinimizeMonitor);
            });
            d.Validate = NoArgs;

            d = Register("jump_pointer", "jump_pointer  (move the pointer to the other monitor)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(WindowTools.JumpPointer);
            });
            d.Validate = NoArgs;

            d = Register("swap_windows", "swap_windows [all]  (swap the active window with the front one on the other monitor; all: swap the screens)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                bool all = (bool)b.Data;
                h.Ui(delegate { WindowTools.Swap(all); });
            });
            d.Validate = delegate(Binding b)
            {
                string a = b.Args.ToLowerInvariant();
                if (a.Length == 0) { b.Data = false; return null; }
                if (a == "all") { b.Data = true; return null; }
                return "expected nothing, or all";
            };

            // note [FILE]: adds the selected text to it. note open [FILE]: opens it.
            d = Register("note", "note [open] [FILE]  (add the selected text to a notes file, with the date and time; open = open that file; FILE defaults to Documents\\Quick notes.txt)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                KeyValuePair<bool, string> n = (KeyValuePair<bool, string>)b.Data;
                h.Ui(delegate
                {
                    if (!n.Key) { Notes.AddSelection(n.Value); return; }
                    Binding add = h.Settings.Bindings.Find(delegate(Binding x) { return x.Action == "note" && x.Data.Equals(new KeyValuePair<bool, string>(false, n.Value)); });
                    Notes.Open(n.Value, add == null ? null : add.Combo);
                });
            });
            d.Validate = delegate(Binding b)
            {
                string a = b.Args;
                bool open = a.Equals("open", StringComparison.OrdinalIgnoreCase) || a.StartsWith("open ", StringComparison.OrdinalIgnoreCase);
                string file = Notes.PathOf(open ? a.Substring(4) : a);
                if (file == null) return "that can't be a file name";
                b.Data = new KeyValuePair<bool, string>(open, file);
                return null;
            };
            d = Register("screenshot_monitor", "screenshot_monitor [FOLDER]  (copy the monitor under the pointer; also save it to FOLDER)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                string folder = b.Args.Trim('"');
                h.Ui(delegate { WindowTools.ScreenshotMonitor(folder); });
            });

            // brightness +10 | -10 | + | - | 50  [all]: the monitor under the pointer, or all monitors.
            d = Register("brightness", "brightness +N|-N|+|-|N [all|monitor N]  (+/- alone use brightness_step; all = every monitor; brightness auto = back to the day/night schedule)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Up) return;
                int[] a = (int[])b.Data; // value, relative (1/0), all (1/0), sign for the default step, monitor (0 = under the pointer)
                if (a == null) { if (p == Phase.Down) h.Ui(DisplayActions.Auto); return; }
                h.Ui(delegate
                {
                    int value = a[0];
                    if (a[1] == 1 && value == 0) value = a[3] * h.Settings.BrightnessStep;
                    DisplayActions.Brightness(value, a[1] == 1, a[2] == 1, a[4]);
                });
            });
            d.Repeats = true;
            d.Validate = delegate(Binding b)
            {
                if (b.Args.ToLowerInvariant() == "auto") { b.Data = null; return null; }
                List<string> parts = Config.SplitArgs(b.Args);
                bool all = parts.RemoveAll(delegate(string s) { return s.Equals("all", StringComparison.OrdinalIgnoreCase); }) > 0;
                int monitor = 0;
                if (!all && parts.Count == 3 && parts[1].Equals("monitor", StringComparison.OrdinalIgnoreCase))
                {
                    if (!int.TryParse(parts[2], out monitor) || monitor < 1) return "expected a monitor's number, like brightness 50% monitor 2";
                    parts.RemoveRange(1, 2);
                }
                if (parts.Count != 1) return "expected +10, -10, +, - or a percentage like 50, then optionally all or monitor 2; or auto";
                string v = parts[0];
                int n;
                if (v == "+") { b.Data = new int[] { 0, 1, all ? 1 : 0, 1, monitor }; return null; }
                if (v == "-") { b.Data = new int[] { 0, 1, all ? 1 : 0, -1, monitor }; return null; }
                if ((v.StartsWith("+") || v.StartsWith("-")) && int.TryParse(v, out n) && n != 0 && Math.Abs(n) <= 100) { b.Data = new int[] { n, 1, all ? 1 : 0, Math.Sign(n), monitor }; return null; }
                if (int.TryParse(v.TrimEnd('%'), out n) && n >= 0 && n <= 100) { b.Data = new int[] { n, 0, all ? 1 : 0, 0, monitor }; return null; }
                return "expected +10, -10, +, - or a percentage like 50";
            };

            d = Register("display_panel", "display_panel  (brightness and warmth sliders, day/night schedule)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(delegate { DisplayPanel.Show(h, h.Settings); });
            });
            d.Validate = NoArgs;

            d = Register("monitor_power", "monitor_power  (put the monitor the pointer isn't on to sleep; again wakes it)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(DisplayActions.TogglePowerOther);
            });
            d.Validate = NoArgs;

            d = Register("dim_other", "dim_other [on|off]  (dim the monitors the pointer isn't on, unless something is full screen there; again to stop)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                if (b.Data == null) h.Ui(DimOverlay.Toggle);
                else h.Ui(delegate { DimOverlay.Set((bool)b.Data); });
            });
            d.Validate = delegate(Binding b)
            {
                string a = b.Args.ToLowerInvariant();
                b.Data = a == "on" ? true : a == "off" ? (object)false : null;
                return a.Length == 0 || b.Data != null ? null : "expected on, off, or nothing to switch";
            };

            d = Register("next_wallpaper", "next_wallpaper  (a new picture on each monitor that has a wallpaper folder)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(delegate { Wallpaper.Next(true); });
            });
            d.Validate = NoArgs;

            d = Register("eye_break", "eye_break [now|toggle|pause [MINUTES]|resume]  (take an eye break now, turn eye breaks on/off, or pause them for now)", delegate(IHost h, Binding b, Phase p)
            {
                if (p != Phase.Down) return;
                if (b.Data is int)
                {
                    int minutes = (int)b.Data;
                    h.Ui(delegate { if (minutes < 0) EyeBreaks.Resume(); else EyeBreaks.Pause(minutes); });
                    return;
                }
                bool toggle = (bool)b.Data;
                h.Ui(delegate { if (toggle) h.ToggleEyeBreaks(); else EyeBreaks.BreakNow(); });
            });
            d.Validate = delegate(Binding b)
            {
                string a = b.Args.ToLowerInvariant();
                if (a.Length == 0 || a == "now") { b.Data = false; return null; }
                if (a == "toggle") { b.Data = true; return null; }
                if (a == "resume") { b.Data = -1; return null; }
                if (a == "pause") { b.Data = 0; return null; }
                int minutes;
                if (a.StartsWith("pause ") && int.TryParse(a.Substring(6).Trim(), out minutes) && minutes >= 1 && minutes <= 7 * 24 * 60) { b.Data = minutes; return null; }
                return "expected now, toggle, pause, pause and a number of minutes, or resume";
            };

            d = Register("lock_pointer", "lock_pointer  (keep the pointer on its monitor; again to free it)", delegate(IHost h, Binding b, Phase p)
            {
                if (p == Phase.Down) h.Ui(WindowTools.ToggleLockPointer);
            });
            d.Validate = NoArgs;
        }

        private static string NoArgs(Binding b)
        {
            return b.Args.Length == 0 ? null : "takes no arguments";
        }

        private static string JoinArgs(List<string> a, int from)
        {
            List<string> parts = new List<string>();
            for (int i = from; i < a.Count; i++)
            {
                string s = a[i];
                parts.Add(s.Length == 0 || s.IndexOf(' ') >= 0 ? "\"" + s + "\"" : s);
            }
            return string.Join(" ", parts.ToArray());
        }
    }

    // Bindings of one scope (all apps, or one app), indexed for the hook.
    internal sealed class KeyTable
    {
        public readonly Dictionary<int, Binding> Keys = new Dictionary<int, Binding>();
        public readonly Dictionary<int, Binding> Chords = new Dictionary<int, Binding>();
        public readonly HashSet<int> Leaders = new HashSet<int>();   // MakeKey(first chord key, mods)

        public void Add(Binding b)
        {
            if (b.ChordVk != 0)
            {
                Chords[KeyMap.MakeChordKey(b.ChordVk, b.Vk, b.Mods)] = b;
                Leaders.Add(KeyMap.MakeKey(b.ChordVk, b.Mods));
            }
            else Keys[KeyMap.MakeKey(b.Vk, b.Mods)] = b;
        }

        public Binding Find(int vk, int mods)
        {
            Binding b;
            if (Keys.TryGetValue(KeyMap.MakeKey(vk, mods), out b)) return b;
            // Caps+Shift+H finds "Caps+H = remap Left", so Shift+Left reaches the app.
            if ((mods & Mods.Caps) != 0 && mods != Mods.Caps
                && Keys.TryGetValue(KeyMap.MakeKey(vk, Mods.Caps), out b) && b.Def.Wildcard)
                return b;
            return null;
        }
    }

    // The bindings of one Config, indexed for the hook. Immutable once built.
    internal sealed class KeyMap
    {
        private readonly KeyTable global = new KeyTable();
        private readonly Dictionary<string, KeyTable> apps = new Dictionary<string, KeyTable>(StringComparer.OrdinalIgnoreCase);
        public readonly Config Config;
        public readonly bool CapsLayer;       // CapsLock is taken over as the Caps modifier
        public readonly Binding CapsTap;      // the plain "CapsLock = ..." line: runs when CapsLock is tapped
        public readonly Snippet[] Snippets;

        public static int MakeKey(int vk, int mods)
        {
            return (mods << 8) | (vk & 0xFF);
        }

        public static int MakeChordKey(int chordVk, int vk, int mods)
        {
            return ((chordVk & 0xFF) << 16) | MakeKey(vk, mods);
        }

        // True if some shortcuts only work in one app (the hook then looks up the app in front).
        public bool HasAppKeys
        {
            get { return apps.Count > 0; }
        }

        public KeyMap(Config c)
        {
            Config = c;
            CapsLayer = c.CapsLock != LockMode.Free;
            foreach (Binding b in c.Bindings)
            {
                if (b.App == null && CapsLayer && b.Vk == VK.Capital && b.Mods == 0 && b.ChordVk == 0)
                {
                    CapsTap = b;
                    continue;
                }
                KeyTable t = global;
                if (b.App != null && !apps.TryGetValue(b.App, out t))
                {
                    t = new KeyTable();
                    apps[b.App] = t;
                }
                t.Add(b);
            }
            Snippets = c.Snippets.ToArray();
        }

        private KeyTable AppTable(string app)
        {
            KeyTable t;
            if (app != null && apps.TryGetValue(app, out t)) return t;
            return null;
        }

        private static Binding Allowed(Binding b, bool paused)
        {
            if (b != null && paused && !b.Def.WorksWhilePaused) return null;
            return b;
        }

        public Binding Find(int vk, int mods, bool paused)
        {
            return Find(vk, mods, paused, null);
        }

        // The binding for a key press, or null if the key should do its normal thing.
        // A shortcut for the app in front wins over one for all apps.
        public Binding Find(int vk, int mods, bool paused, string app)
        {
            KeyTable t = AppTable(app);
            Binding b = t != null ? t.Find(vk, mods) : null;
            if (b == null) b = global.Find(vk, mods);
            return Allowed(b, paused);
        }

        // Does pressing this key (with these modifiers) start a chord?
        public bool IsChordStart(int vk, int mods, bool paused, string app)
        {
            if (paused) return false;
            int key = MakeKey(vk, mods);
            KeyTable t = AppTable(app);
            return (t != null && t.Leaders.Contains(key)) || global.Leaders.Contains(key);
        }

        public Binding FindChord(int chordVk, int vk, int mods, bool paused, string app)
        {
            int key = MakeChordKey(chordVk, vk, mods);
            Binding b = null;
            KeyTable t = AppTable(app);
            if (t != null) t.Chords.TryGetValue(key, out b);
            if (b == null) global.Chords.TryGetValue(key, out b);
            return Allowed(b, paused);
        }
    }
}
