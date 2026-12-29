using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SuperHotKey
{
    internal enum LockMode { Free, On, Off }

    // One line of the [keys] section.
    internal sealed class Binding
    {
        public int Vk;
        public int Mods;
        public int ChordVk;         // first key of a chord ("Caps+A+H": A), or 0
        public string App;          // lower-case process name for [keys: APP] lines, or null
        public string Combo;        // as shown in the tray list, e.g. "Win+F5"
        public string Action;       // lower-case action name
        public string Args;         // everything after the action name
        public string Description;  // text after " ;", or a generated one
        public int Line;
        public ActionDef Def;
        public object Data;         // parsed arguments, filled in by the action's validator
    }

    // One line of the [snippets] section.
    internal sealed class Snippet
    {
        public string Trigger;
        public string Text;
        public int Line;
    }

    // A [list: NAME] section: a reference list shown by the show_list action (e.g. a keyboard's Fn keys).
    internal sealed class InfoList
    {
        public string Name;
        public int Line;
        public readonly List<InfoRow> Rows = new List<InfoRow>();
    }

    // "keys = what they do", or a heading (a line without '=').
    internal sealed class InfoRow
    {
        public string Keys;   // null for a heading
        public string Text;
    }

    internal enum ScheduleMode { Off, Times, Sun }

    // A [display: Monitor N] section: what one monitor should be by day and by night.
    internal sealed class DisplayProfile
    {
        public string Model;
        public int DayBrightness = -1, NightBrightness = -1;  // percent; -1 = leave alone
        public int DayTemp = 6500, NightTemp = 6500;          // kelvin; 6500 = neutral
        public int Line;
    }

    // keys.ini, parsed. Parse never throws: problems go to Errors and the line is skipped.
    internal sealed class Config
    {
        public LockMode NumLock = LockMode.On;
        public LockMode CapsLock = LockMode.Off;
        public LockMode ScrollLock = LockMode.Off;
        public int CapsTapMs = 500;
        public bool CountStats, CountKeys;    // daily_stats; CountKeys = each key by itself too
        public int TopmostBorder = 0xF59E0B;  // RGB of the border around always-on-top windows; -1 = none
        public readonly List<Binding> Bindings = new List<Binding>();
        public readonly List<Snippet> Snippets = new List<Snippet>();
        public readonly List<InfoList> Lists = new List<InfoList>();

        // [display]
        public ScheduleMode Schedule = ScheduleMode.Off;
        public int DayStart = 7 * 60, NightStart = 21 * 60;   // minutes after midnight (Times mode)
        public double Latitude, Longitude;                    // Sun mode
        public int FadeMinutes = 30;
        public int DimPercent = 50;                           // how much darker Caps+I makes the other monitor
        public int BrightnessStep = 10;
        public int FullScreenBrightness = -1;                 // for full-screen games and videos, without warmth; -1 = as always
        public readonly Dictionary<string, DisplayProfile> Profiles = new Dictionary<string, DisplayProfile>(StringComparer.OrdinalIgnoreCase);

        // [pointer]
        public bool TaskbarSpace;                             // give the taskbars their room back if Windows forgets it
        public bool SmoothCrossing;
        public int StickyEdge;                                // pixels to push before the pointer crosses; 0 = off
        public const int StickyOn = 150;
        // How much higher a monitor's middle is than Monitor 1's, in millimetres.
        public readonly Dictionary<string, double> PointerLevels = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        // [app_rules]
        public readonly List<AppRule> AppRules = new List<AppRule>();

        // [eye_breaks]
        public bool BreaksEnabled;
        public int BreakEveryMinutes = 20;
        public int BreakLengthSeconds = 20;
        public int BreakWarnSeconds = 10;
        public bool BreakAllowSkip;
        public bool BreakPictures;            // save_pictures: of the screens, when a break doesn't show properly
        public string BreakMessage = "Look at something about 20 feet (6 m) away.";

        public readonly List<Scene> Scenes = new List<Scene>();

        public Scene FindScene(string name)
        {
            return Scenes.Find(delegate(Scene s) { return s.Name.Equals(name, StringComparison.OrdinalIgnoreCase); });
        }

        // [wallpaper]
        public int WallpaperMinutes;   // 0 = no slideshow
        public readonly Dictionary<string, string> WallpaperFolders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Errors = new List<string>();

        public const int MaxTriggerLength = 32;

        // Everything the day/night schedule and the wallpaper slideshow use, to tell whether a
        // reload changed any of it.
        public string DisplaySettings()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(string.Join(" ", new object[] { Schedule, DayStart, NightStart, Latitude, Longitude, FadeMinutes }));
            foreach (KeyValuePair<string, DisplayProfile> p in Profiles)
                sb.Append("|" + string.Join(" ", new object[] { p.Key, p.Value.DayBrightness, p.Value.DayTemp, p.Value.NightBrightness, p.Value.NightTemp }));
            return sb.ToString();
        }

        public string WallpaperSettings()
        {
            StringBuilder sb = new StringBuilder(WallpaperMinutes.ToString(CultureInfo.InvariantCulture));
            foreach (KeyValuePair<string, string> p in WallpaperFolders) sb.Append("|" + p.Key + "=" + p.Value);
            return sb.ToString();
        }

        // "Monitor 1", "Monitor 2", ...: the only names monitors have.
        private static bool IsMonitorName(string name)
        {
            int n;
            return name.StartsWith("monitor ", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(name.Substring(8), NumberStyles.None, CultureInfo.InvariantCulture, out n) && n > 0;
        }

        public static Config Load(string path)
        {
            string text = File.ReadAllText(path, new UTF8Encoding(false));
            return Parse(text);
        }

        public static Config Parse(string text)
        {
            Config c = new Config();
            HashSet<string> seenCombos = new HashSet<string>(StringComparer.Ordinal);
            string keysApp = null;
            Scene currentScene = null;
            HashSet<string> seenTriggers = new HashSet<string>(StringComparer.Ordinal);
            string section = "";
            InfoList currentList = null;
            DisplayProfile currentProfile = null;
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

            for (int i = 0; i < lines.Length; i++)
            {
                int lineNo = i + 1;
                string line = lines[i].Trim();
                if (lineNo == 1 && line.Length > 0 && line[0] == '\uFEFF') line = line.Substring(1).Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;

                // "[ = ..." is the [ key, not a section.
                if (line[0] == '[' && !line.Substring(1).TrimStart().StartsWith("=", StringComparison.Ordinal))
                {
                    int close = line.IndexOf(']');
                    if (close < 0) { c.Error(lineNo, "missing ']'"); continue; }
                    string raw = line.Substring(1, close - 1).Trim();
                    section = raw.ToLowerInvariant();
                    if (section == "keys") keysApp = null;
                    if (section.StartsWith("keys:"))
                    {
                        // [keys: chrome] = shortcuts that only work while that app is in front.
                        keysApp = raw.Substring(5).Trim().ToLowerInvariant();
                        if (keysApp.EndsWith(".exe")) keysApp = keysApp.Substring(0, keysApp.Length - 4);
                        if (keysApp.Length == 0) { c.Error(lineNo, "an app section needs a process name: [keys: chrome]"); section = "skip"; }
                        else section = "keys";
                    }
                    else if (section.StartsWith("display:"))
                    {
                        string model = raw.Substring(8).Trim();
                        if (model.Length == 0) { c.Error(lineNo, "a monitor section needs its name: [display: Monitor 1]"); section = "skip"; }
                        else if (!IsMonitorName(model)) { c.Error(lineNo, string.Format("there is no monitor called '{0}': use Monitor 1, Monitor 2, ... (left to right)", model)); section = "skip"; }
                        else if (c.Profiles.ContainsKey(model)) { c.Error(lineNo, string.Format("[display: {0}] appears twice", model)); section = "skip"; }
                        else
                        {
                            currentProfile = new DisplayProfile();
                            currentProfile.Model = model;
                            currentProfile.Line = lineNo;
                            c.Profiles[model] = currentProfile;
                            section = "display:";
                        }
                    }
                    else if (section.StartsWith("scene:"))
                    {
                        section = "scene";
                        currentScene = new Scene();
                        currentScene.Name = raw.Substring(6).Trim();
                        currentScene.Line = lineNo;
                        if (currentScene.Name.Length == 0) { c.Error(lineNo, "a scene needs a name: [scene: Work]"); section = "skip"; }
                        else if (c.FindScene(currentScene.Name) != null) { c.Error(lineNo, string.Format("there is already a scene called '{0}'", currentScene.Name)); section = "skip"; }
                        else c.Scenes.Add(currentScene);
                    }
                    else if (section.StartsWith("list:"))
                    {
                        section = "list";
                        currentList = new InfoList();
                        currentList.Name = raw.Substring(5).Trim();
                        currentList.Line = lineNo;
                        if (currentList.Name.Length == 0) { c.Error(lineNo, "a list needs a name: [list: NAME]"); section = "skip"; }
                        else if (c.FindList(currentList.Name) != null) { c.Error(lineNo, string.Format("there is already a list called '{0}'", currentList.Name)); section = "skip"; }
                        else c.Lists.Add(currentList);
                    }
                    else if (section != "settings" && section != "keys" && section != "snippets" && section != "display" && section != "wallpaper" && section != "eye_breaks" && section != "app_rules" && section != "pointer")
                    {
                        c.Error(lineNo, string.Format("unknown section [{0}] (use [settings], [keys], [keys: APP], [snippets], [scene: NAME], [list: NAME], [display], [display: Monitor 1], [pointer], [app_rules], [wallpaper] or [eye_breaks])", raw));
                        section = "skip";
                    }
                    continue;
                }

                if (section == "settings") c.ParseSetting(lineNo, line);
                else if (section == "keys") c.ParseKey(lineNo, line, seenCombos, keysApp);
                else if (section == "snippets") c.ParseSnippet(lineNo, line, seenTriggers);
                else if (section == "scene") c.ParseStep(lineNo, line, currentScene);
                else if (section == "list") c.ParseListRow(lineNo, line, currentList);
                else if (section == "display") c.ParseDisplay(lineNo, line);
                else if (section == "display:") c.ParseProfile(lineNo, line, currentProfile);
                else if (section == "wallpaper") c.ParseWallpaper(lineNo, line);
                else if (section == "eye_breaks") c.ParseBreaks(lineNo, line);
                else if (section == "app_rules") c.ParseAppRule(lineNo, line);
                else if (section == "pointer") c.ParsePointer(lineNo, line);
                else if (section == "skip") { }
                else c.Error(lineNo, "line is outside a [section]");
            }

            // show_list lines can come before their [list: NAME] section, so check them at the end.
            for (int i = c.Bindings.Count - 1; i >= 0; i--)
            {
                Binding b = c.Bindings[i];
                if (b.Action != "show_list" || c.FindList(b.Args) != null) continue;
                c.Error(b.Line, string.Format("show_list: there is no [list: {0}] section", b.Args));
                c.Bindings.RemoveAt(i);
            }
            foreach (Scene s in c.Scenes)
            {
                if (s.Steps.Count == 0) c.Error(s.Line, string.Format("the scene '{0}' does nothing: put an action on each line below it", s.Name));
            }
            for (int i = c.Bindings.Count - 1; i >= 0; i--)
            {
                Binding b = c.Bindings[i];
                if (b.Action != "scene" || c.FindScene(b.Args) != null) continue;
                c.Error(b.Line, string.Format("scene: there is no [scene: {0}] section", b.Args));
                c.Bindings.RemoveAt(i);
            }
            // A trigger that contains a shorter one can never be typed to its end: the short one runs first.
            for (int i = c.Snippets.Count - 1; i >= 0; i--)
            {
                Snippet s = c.Snippets[i];
                string start = s.Trigger.Substring(0, s.Trigger.Length - 1);
                Snippet first = c.Snippets.Find(delegate(Snippet x) { return start.IndexOf(x.Trigger, StringComparison.Ordinal) >= 0; });
                if (first == null) continue;
                c.Error(s.Line, string.Format("trigger \"{0}\" can never run, because \"{1}\" (line {2}) runs first", s.Trigger, first.Trigger, first.Line));
                c.Snippets.RemoveAt(i);
            }
            c.Errors.Sort(CompareByLine);
            return c;
        }

        private static bool NameValue(string line, out string name, out string value)
        {
            int eq = line.IndexOf('=');
            name = value = null;
            if (eq <= 0) return false;
            name = line.Substring(0, eq).Trim();
            string comment;
            SplitComment(line.Substring(eq + 1), out value, out comment);
            return true;
        }

        // "21:30" -> minutes after midnight, or -1.
        internal static int ParseClock(string s)
        {
            string[] p = s.Split(':');
            int h, m;
            if (p.Length != 2 || !int.TryParse(p[0], out h) || !int.TryParse(p[1], out m)) return -1;
            if (h < 0 || h > 23 || m < 0 || m > 59) return -1;
            return h * 60 + m;
        }

        private void ParsePointer(int lineNo, string line)
        {
            string name, value;
            if (!NameValue(line, out name, out value)) { Error(lineNo, "expected name = value"); return; }
            if (name.Equals("smooth_crossing", StringComparison.OrdinalIgnoreCase))
            {
                SmoothCrossing = value.Equals("on", StringComparison.OrdinalIgnoreCase);
                if (!SmoothCrossing && !value.Equals("off", StringComparison.OrdinalIgnoreCase)) Error(lineNo, "smooth_crossing should be on or off");
                return;
            }
            if (name.Equals("sticky_edge", StringComparison.OrdinalIgnoreCase))
            {
                int px;
                if (value.Equals("off", StringComparison.OrdinalIgnoreCase)) StickyEdge = 0;
                else if (value.Equals("on", StringComparison.OrdinalIgnoreCase)) StickyEdge = StickyOn;
                else if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out px) && px >= 10 && px <= 2000) StickyEdge = px;
                else Error(lineNo, "sticky_edge should be on, off, or how many pixels to push, 10 to 2000");
                return;
            }
            if (!IsMonitorName(name)) { Error(lineNo, string.Format("unknown setting '{0}'", name)); return; }
            string number = value.EndsWith("mm", StringComparison.OrdinalIgnoreCase) ? value.Substring(0, value.Length - 2).Trim() : value;
            double mm;
            if (double.TryParse(number, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out mm) && Math.Abs(mm) <= 2000) PointerLevels[name] = mm;
            else Error(lineNo, "expected how much higher this monitor's middle is than Monitor 1's, like 35 mm or -20 mm");
        }

        private void ParseDisplay(int lineNo, string line)
        {
            string name, value;
            if (!NameValue(line, out name, out value)) { Error(lineNo, "expected name = value"); return; }
            int n;
            switch (name.ToLowerInvariant())
            {
                case "schedule":
                    string[] w = value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (w.Length == 1 && w[0].Equals("off", StringComparison.OrdinalIgnoreCase)) { Schedule = ScheduleMode.Off; return; }
                    if (w.Length == 2 && ParseClock(w[0]) >= 0 && ParseClock(w[1]) >= 0)
                    {
                        Schedule = ScheduleMode.Times;
                        DayStart = ParseClock(w[0]);
                        NightStart = ParseClock(w[1]);
                        if (DayStart == NightStart) { Error(lineNo, "day and night can't start at the same time"); Schedule = ScheduleMode.Off; }
                        return;
                    }
                    double lat, lon;
                    if (w.Length == 3 && w[0].Equals("sun", StringComparison.OrdinalIgnoreCase)
                        && double.TryParse(w[1], NumberStyles.Float, CultureInfo.InvariantCulture, out lat)
                        && double.TryParse(w[2], NumberStyles.Float, CultureInfo.InvariantCulture, out lon)
                        && Math.Abs(lat) <= 90 && Math.Abs(lon) <= 180)
                    {
                        Schedule = ScheduleMode.Sun;
                        Latitude = lat;
                        Longitude = lon;
                        return;
                    }
                    Error(lineNo, "schedule should be: off,  or two times like 07:00 21:00,  or: sun LATITUDE LONGITUDE");
                    return;
                case "fade_minutes":
                    if (int.TryParse(value, out n) && n >= 0 && n <= 180) FadeMinutes = n;
                    else Error(lineNo, "fade_minutes must be 0 to 180");
                    return;
                case "dim":
                    if (int.TryParse(value.TrimEnd('%'), NumberStyles.None, CultureInfo.InvariantCulture, out n) && n <= 100) DimPercent = n;
                    else Error(lineNo, "dim must be 0% (no change) to 100% (black)");
                    return;
                case "full_screen":
                    if (value.Equals("off", StringComparison.OrdinalIgnoreCase)) FullScreenBrightness = -1;
                    else if (value.Equals("on", StringComparison.OrdinalIgnoreCase)) FullScreenBrightness = 100;
                    else if (int.TryParse(value.TrimEnd('%'), NumberStyles.None, CultureInfo.InvariantCulture, out n) && n <= 100) FullScreenBrightness = n;
                    else Error(lineNo, "full_screen should be off, or a brightness like 100%");
                    return;
                case "taskbar_space":
                    TaskbarSpace = value.Equals("on", StringComparison.OrdinalIgnoreCase);
                    if (!TaskbarSpace && !value.Equals("off", StringComparison.OrdinalIgnoreCase)) Error(lineNo, "taskbar_space should be on or off");
                    return;
                case "brightness_step":
                    if (int.TryParse(value.TrimEnd('%'), out n) && n >= 1 && n <= 50) BrightnessStep = n;
                    else Error(lineNo, "brightness_step must be 1 to 50");
                    return;
            }
            Error(lineNo, string.Format("unknown display setting '{0}'", name));
        }

        // day = 70% 6500K      night = 40% 3400K      (either part may be left out)
        private void ParseProfile(int lineNo, string line, DisplayProfile p)
        {
            string name, value;
            if (!NameValue(line, out name, out value)) { Error(lineNo, "expected day = ... or night = ..."); return; }
            bool day = name.Equals("day", StringComparison.OrdinalIgnoreCase);
            if (!day && !name.Equals("night", StringComparison.OrdinalIgnoreCase)) { Error(lineNo, "expected day = ... or night = ..."); return; }
            int brightness = -1, temp = -1;
            foreach (string part in value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int n;
                if (part.EndsWith("%") && int.TryParse(part.TrimEnd('%'), out n) && n >= 0 && n <= 100) brightness = n;
                else if ((part.EndsWith("K") || part.EndsWith("k")) && int.TryParse(part.Substring(0, part.Length - 1), out n) && n >= 1200 && n <= 6500) temp = n;
                else { Error(lineNo, string.Format("'{0}' should be a brightness like 70% or a warmth like 3400K (1200K to 6500K)", part)); return; }
            }
            if (day) { if (brightness >= 0) p.DayBrightness = brightness; if (temp > 0) p.DayTemp = temp; }
            else { if (brightness >= 0) p.NightBrightness = brightness; if (temp > 0) p.NightTemp = temp; }
        }

        // brave = monitor 1 half 1
        private void ParseAppRule(int lineNo, string line)
        {
            string app, place;
            if (!NameValue(line, out app, out place)) { Error(lineNo, "expected APP = PLACE, e.g. notepad = monitor 2 full"); return; }
            if (app.IndexOfAny(new[] { '\\', '/' }) >= 0) { Error(lineNo, "use the program's name without its folder, e.g. notepad"); return; }
            AppRule r = AppRule.Parse(app, place);
            if (r == null) Error(lineNo, string.Format("{0}: {1}; positions: {2}", app, AppRule.Expected, SnapSlot.Expected.Replace("expected ", "").Replace("full, back, ", "full, ")));
            else if (AppRules.Exists(delegate(AppRule x) { return x.App == r.App; })) Error(lineNo, string.Format("there is already a rule for {0}", r.App));
            else AppRules.Add(r);
        }

        private void ParseBreaks(int lineNo, string line)
        {
            int eq = line.IndexOf('=');
            if (eq <= 0) { Error(lineNo, "expected name = value"); return; }
            string name = line.Substring(0, eq).Trim().ToLowerInvariant();
            string rest = line.Substring(eq + 1);
            if (name == "message")
            {
                // The whole rest of the line: a message may contain " ;".
                string m = rest.Trim();
                if (m.Length == 0) { Error(lineNo, "missing message"); return; }
                BreakMessage = m.Length > 200 ? m.Substring(0, 200) : m;
                return;
            }
            string value, comment;
            SplitComment(rest, out value, out comment);
            int n;
            switch (name)
            {
                case "enabled":
                case "allow_skip":
                case "save_pictures":
                    bool on;
                    if (value.Equals("on", StringComparison.OrdinalIgnoreCase)) on = true;
                    else if (value.Equals("off", StringComparison.OrdinalIgnoreCase)) on = false;
                    else { Error(lineNo, name + " should be on or off"); return; }
                    if (name == "enabled") BreaksEnabled = on;
                    else if (name == "allow_skip") BreakAllowSkip = on;
                    else BreakPictures = on;
                    return;
                case "every":
                    if (int.TryParse(value, out n) && n >= 1 && n <= 240) BreakEveryMinutes = n;
                    else Error(lineNo, "every must be 1 to 240 minutes");
                    return;
                case "length":
                    if (int.TryParse(value, out n) && n >= 5 && n <= 600) BreakLengthSeconds = n;
                    else Error(lineNo, "length must be 5 to 600 seconds");
                    return;
                case "warn":
                    if (int.TryParse(value, out n) && n >= 0 && n <= 120) BreakWarnSeconds = n;
                    else Error(lineNo, "warn must be 0 to 120 seconds");
                    return;
            }
            Error(lineNo, string.Format("unknown eye-break setting '{0}'", name));
        }

        private void ParseWallpaper(int lineNo, string line)
        {
            string name, value;
            if (!NameValue(line, out name, out value)) { Error(lineNo, "expected name = value"); return; }
            if (name.Equals("every", StringComparison.OrdinalIgnoreCase))
            {
                int n;
                if (int.TryParse(value, out n) && n >= 0 && n <= 7 * 24 * 60) WallpaperMinutes = n;
                else Error(lineNo, "every must be a number of minutes (0 = off)");
                return;
            }
            if (!IsMonitorName(name)) { Error(lineNo, string.Format("'{0}' should be every, or Monitor 1, Monitor 2, ... (left to right)", name)); return; }
            WallpaperFolders[name] = value.Trim('"');
        }

        public InfoList FindList(string name)
        {
            foreach (InfoList l in Lists)
            {
                if (string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)) return l;
            }
            return null;
        }

        private static int CompareByLine(string a, string b)
        {
            return LineOf(a).CompareTo(LineOf(b));
        }

        private static int LineOf(string error)
        {
            // "line 12: ..."
            int n = 0;
            for (int i = 5; i < error.Length && char.IsDigit(error[i]); i++) n = n * 10 + (error[i] - '0');
            return n;
        }

        // "Fn + I = ScrollLock", or a heading line without '='.
        private void ParseListRow(int lineNo, string line, InfoList list)
        {
            InfoRow row = new InfoRow();
            int eq = -1;
            for (int i = 1; i < line.Length && eq < 0; i++)
            {
                if (line[i] != '=') continue;
                // Skip the "=" key itself ("Fn + =" or "Fn+="): the last non-space before it is '+'.
                int j = i - 1;
                while (j >= 0 && (line[j] == ' ' || line[j] == '\t')) j--;
                if (j >= 0 && line[j] != '+') eq = i;
            }
            if (eq < 0)
            {
                row.Text = line;
            }
            else
            {
                row.Keys = line.Substring(0, eq).Trim();
                row.Text = line.Substring(eq + 1).Trim();
                if (row.Text.Length == 0) { Error(lineNo, "missing text after '='"); return; }
            }
            list.Rows.Add(row);
        }

        private void Error(int line, string message)
        {
            Errors.Add(string.Format("line {0}: {1}", line, message));
        }

        // Splits "value ; comment" at the first ';' that follows a space or tab.
        internal static void SplitComment(string s, out string value, out string comment)
        {
            for (int i = 1; i < s.Length; i++)
            {
                if (s[i] == ';' && (s[i - 1] == ' ' || s[i - 1] == '\t'))
                {
                    value = s.Substring(0, i).Trim();
                    comment = s.Substring(i + 1).Trim();
                    return;
                }
            }
            value = s.Trim();
            comment = "";
        }

        private void ParseSetting(int lineNo, string line)
        {
            int eq = line.IndexOf('=');
            if (eq <= 0) { Error(lineNo, "expected name = value"); return; }
            string name = line.Substring(0, eq).Trim().ToLowerInvariant();
            string value, comment;
            SplitComment(line.Substring(eq + 1), out value, out comment);

            switch (name)
            {
                case "numlock": NumLock = ParseLock(lineNo, value, NumLock); break;
                case "capslock": CapsLock = ParseLock(lineNo, value, CapsLock); break;
                case "scrolllock": ScrollLock = ParseLock(lineNo, value, ScrollLock); break;
                case "caps_tap_ms":
                    int ms;
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out ms) && ms >= 0 && ms <= 10000) CapsTapMs = ms;
                    else Error(lineNo, "caps_tap_ms must be a number of milliseconds (0 = no limit)");
                    break;
                case "daily_stats":
                    CountKeys = value.Equals("keys", StringComparison.OrdinalIgnoreCase);
                    CountStats = CountKeys || value.Equals("on", StringComparison.OrdinalIgnoreCase);
                    if (!CountStats && !value.Equals("off", StringComparison.OrdinalIgnoreCase)) Error(lineNo, "daily_stats should be on, off, or keys (on, with a count of each key too)");
                    break;
                case "topmost_border":
                    int rgb;
                    if (value.Equals("off", StringComparison.OrdinalIgnoreCase)) TopmostBorder = -1;
                    else if (value.Length == 7 && value[0] == '#'
                        && int.TryParse(value.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb)) TopmostBorder = rgb;
                    else Error(lineNo, "topmost_border must be a colour like #F59E0B, or off");
                    break;
                default:
                    Error(lineNo, string.Format("unknown setting '{0}'", name));
                    break;
            }
        }

        private LockMode ParseLock(int lineNo, string value, LockMode current)
        {
            switch (value.ToLowerInvariant())
            {
                case "on": return LockMode.On;
                case "off": return LockMode.Off;
                case "free": return LockMode.Free;
            }
            Error(lineNo, string.Format("'{0}' should be on, off or free", value));
            return current;
        }

        private void ParseKey(int lineNo, string line, HashSet<string> seenCombos, string app)
        {
            // The combo ends at the first '=' that isn't the "=" key itself (as in "Caps+= = ...").
            int eq = -1;
            for (int i = 1; i < line.Length; i++)
            {
                if (line[i] == '=' && line[i - 1] != '+') { eq = i; break; }
            }
            if (eq < 0) { Error(lineNo, "expected combo = action"); return; }

            string comboText = line.Substring(0, eq).Trim();
            string command, description;
            SplitComment(line.Substring(eq + 1), out command, out description);
            if (command.Length == 0) { Error(lineNo, "missing action after '='"); return; }

            int vk, mods, chordVk;
            string err = KeyNames.TryParseChord(comboText, true, out vk, out mods, out chordVk);
            if (err != null) { Error(lineNo, err); return; }

            Binding b = ParseAction(lineNo, command);
            if (b == null) return;
            b.Vk = vk;
            b.Mods = mods;
            b.ChordVk = chordVk;
            b.App = app;
            b.Combo = KeyNames.Describe(vk, mods, chordVk);
            b.Description = description.Length > 0 ? description : (b.Args.Length > 0 ? b.Action + " " + b.Args : b.Action);

            if (app != null && vk == VK.Capital && mods == 0) { Error(lineNo, "the CapsLock tap can only be set in [keys], not for one app"); return; }
            string key = (app ?? "") + "|" + chordVk + "|" + KeyMap.MakeKey(vk, mods);
            if (!seenCombos.Add(key))
            {
                Error(lineNo, string.Format("{0} is already used above{1}; this line is ignored", b.Combo, app != null ? " for " + app : ""));
                return;
            }
            Bindings.Add(b);
        }

        // "action arguments". Null (and an error) if there's something wrong with it.
        private Binding ParseAction(int lineNo, string command)
        {
            Binding b = new Binding();
            b.Action = command;
            b.Args = "";
            b.Line = lineNo;
            int sp = IndexOfWhitespace(command);
            if (sp > 0)
            {
                b.Action = command.Substring(0, sp);
                b.Args = command.Substring(sp).Trim();
            }
            b.Action = b.Action.ToLowerInvariant();
            b.Def = Actions.Get(b.Action);
            if (b.Def == null) { Error(lineNo, string.Format("unknown action '{0}'", b.Action)); return null; }
            string err = b.Def.Validate == null ? null : b.Def.Validate(b);
            if (err == null) return b;
            Error(lineNo, string.Format("{0}: {1}", b.Action, err));
            return null;
        }

        private void ParseStep(int lineNo, string line, Scene scene)
        {
            string command, comment;
            SplitComment(line, out command, out comment);
            Binding b = ParseAction(lineNo, command);
            if (b == null) return;
            if (Array.IndexOf(SuperHotKey.Scenes.NotInScenes, b.Action) >= 0) Error(lineNo, string.Format("{0} can't be part of a scene", b.Action));
            else scene.Steps.Add(b);
        }

        private void ParseSnippet(int lineNo, string line, HashSet<string> seenTriggers)
        {
            // "trigger" = text
            if (line[0] != '"') { Error(lineNo, "a snippet line looks like  \";trigger\" = text"); return; }
            int close = line.IndexOf('"', 1);
            if (close < 0) { Error(lineNo, "missing closing quote"); return; }
            string trigger = line.Substring(1, close - 1);
            string rest = line.Substring(close + 1).TrimStart();
            if (rest.Length == 0 || rest[0] != '=') { Error(lineNo, "expected '=' after the trigger"); return; }
            string text = rest.Substring(1).Trim();

            if (trigger.Length < 2) { Error(lineNo, "a trigger needs at least 2 characters"); return; }
            if (trigger.Length > MaxTriggerLength) { Error(lineNo, string.Format("a trigger can be at most {0} characters", MaxTriggerLength)); return; }
            foreach (char ch in trigger)
            {
                if (char.IsWhiteSpace(ch)) { Error(lineNo, "a trigger can't contain spaces"); return; }
            }
            if (text.Length == 0) { Error(lineNo, "missing text after '='"); return; }
            if (!seenTriggers.Add(trigger)) { Error(lineNo, string.Format("trigger \"{0}\" is already used above", trigger)); return; }

            Snippet s = new Snippet();
            s.Trigger = trigger;
            s.Text = text;
            s.Line = lineNo;
            Snippets.Add(s);
        }

        private static int IndexOfWhitespace(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == ' ' || s[i] == '\t') return i;
            }
            return -1;
        }

        // Splits arguments on spaces, keeping "quoted parts" together (quotes removed).
        public static List<string> SplitArgs(string s)
        {
            List<string> list = new List<string>();
            StringBuilder cur = new StringBuilder();
            bool inQuotes = false, any = false;
            foreach (char ch in s)
            {
                if (ch == '"') { inQuotes = !inQuotes; any = true; continue; }
                if (!inQuotes && (ch == ' ' || ch == '\t'))
                {
                    if (any) { list.Add(cur.ToString()); cur.Length = 0; any = false; }
                    continue;
                }
                cur.Append(ch);
                any = true;
            }
            if (any) list.Add(cur.ToString());
            return list;
        }
    }

    // Text with placeholders: {date:FORMAT} (also {date}), {enter}, {tab}.
    // Expands to plain text where '\n' means Enter and '\t' means Tab.
    internal static class TextTemplate
    {
        public static string Expand(string template, DateTime now)
        {
            StringBuilder sb = new StringBuilder();
            int i = 0;
            while (i < template.Length)
            {
                char ch = template[i];
                if (ch == '{')
                {
                    int close = template.IndexOf('}', i + 1);
                    if (close > i)
                    {
                        string token = template.Substring(i + 1, close - i - 1);
                        string lower = token.ToLowerInvariant();
                        string replacement = null;
                        if (lower == "enter") replacement = "\n";
                        else if (lower == "tab") replacement = "\t";
                        else if (lower == "date") replacement = now.ToString("yyyy-MM-dd", CultureInfo.CurrentCulture);
                        else if (lower.StartsWith("date:"))
                        {
                            try { replacement = now.ToString(token.Substring(5), CultureInfo.CurrentCulture); }
                            catch (FormatException) { replacement = null; }
                        }
                        if (replacement != null)
                        {
                            sb.Append(replacement);
                            i = close + 1;
                            continue;
                        }
                    }
                }
                sb.Append(ch);
                i++;
            }
            return sb.ToString();
        }
    }
}
