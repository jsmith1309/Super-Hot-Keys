using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace SuperHotKey.Tests
{
    // A tiny test runner: build.bat test. Covers the pure parts; the hook itself needs
    // real key presses, see the manual checklist in README.md.
    internal static class TestRunner
    {
        private static int passed, failed;

        private static int Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Run("text changes", TextChanges);
            Run("combo parsing", Combos);
            Run("settings parsing", Settings);
            Run("bundled keys.ini", BundledKeysIni);
            Run("key map lookup", Lookup);
            Run("reference lists", Lists);
            Run("chords", Chords);
            Run("app-only shortcuts", AppKeys);
            Run("paste formats", PasteFormats);
            Run("display maths", DisplayMathTests);
            Run("keys.ini editing", IniEditing);
            Run("display and wallpaper settings", DisplaySettings);
            Run("eye breaks", EyeBreakTests);
            Run("text templates", Templates);
            Run("argument splitting", ArgSplitting);
            Run("Windows API declarations", ApiDeclarations);
            Console.WriteLine();
            Console.WriteLine("{0} passed, {1} failed", passed, failed);
            return failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            Console.WriteLine("- " + name);
            try { test(); }
            catch (Exception e) { Fail("threw " + e); }
        }

        private static void Eq<T>(T expected, T actual, string what)
        {
            if (EqualityComparer<T>.Default.Equals(expected, actual)) { passed++; return; }
            Fail(string.Format("{0}: expected [{1}] got [{2}]", what, expected, actual));
        }

        private static void True(bool cond, string what)
        {
            if (cond) passed++;
            else Fail(what);
        }

        private static void Fail(string msg)
        {
            failed++;
            Console.WriteLine("    FAIL " + msg);
        }

        private static void TextChanges()
        {
            Eq("HELLO WORLD", TextTools.Upper("Hello World"), "upper");
            Eq("hello world", TextTools.Lower("Hello WORLD"), "lower");
            Eq("Hello World Again", TextTools.Title("hELLO wORLD again"), "title");
            Eq("One. Two! Three? Four", TextTools.Sentence("one. two! three? four"), "sentence");
            Eq("a\r\nb\r\nc\r\nd", TextTools.FixLinebreaks("a\nb\rc\r\nd"), "fix linebreaks");
            Eq("cba", TextTools.Reverse("abc"), "reverse");
            Eq("b\r\na", TextTools.Reverse("a\r\nb"), "reverse keeps CR LF");
            Eq("x\U0001F600a", TextTools.Reverse("a\U0001F600x"), "reverse keeps surrogate pairs");
            Eq("\u20B9a", TextTools.Reverse("a\u20B9"), "reverse rupee");
        }

        private static void Combos()
        {
            int vk, mods;
            Eq(null, KeyNames.TryParseCombo("Win+Shift+F12", true, out vk, out mods), "Win+Shift+F12 parses");
            Eq(0x7B, vk, "F12 code");
            Eq(Mods.Win | Mods.Shift, mods, "Win+Shift mods");

            Eq(null, KeyNames.TryParseCombo("`", true, out vk, out mods), "backtick parses");
            Eq(VK.Backtick, vk, "backtick code");
            Eq(0, mods, "backtick no mods");

            Eq(null, KeyNames.TryParseCombo("caps+shift+`", true, out vk, out mods), "case-insensitive");
            Eq(Mods.Caps | Mods.Shift, mods, "Caps+Shift mods");

            Eq(null, KeyNames.TryParseCombo("Ctrl+CapsLock", true, out vk, out mods), "Ctrl+CapsLock parses");
            Eq(VK.Capital, vk, "CapsLock code");

            Eq(null, KeyNames.TryParseCombo("Caps+=", true, out vk, out mods), "Caps+= parses");
            Eq(0xBB, vk, "= code");

            Eq(null, KeyNames.TryParseCombo("vkE8", true, out vk, out mods), "vkXX parses");
            Eq(0xE8, vk, "vkE8 code");

            True(KeyNames.TryParseCombo("Hyper+A", true, out vk, out mods) != null, "unknown modifier rejected");
            True(KeyNames.TryParseCombo("Ctrl+Nope", true, out vk, out mods) != null, "unknown key rejected");
            True(KeyNames.TryParseCombo("Ctrl+", true, out vk, out mods) != null, "missing key rejected");
            True(KeyNames.TryParseCombo("Ctrl+Ctrl+A", true, out vk, out mods) != null, "repeated modifier rejected");
            True(KeyNames.TryParseCombo("Caps+A", false, out vk, out mods) != null, "Caps rejected where not allowed");

            Eq("Caps+Shift+`", KeyNames.Describe(VK.Backtick, Mods.Caps | Mods.Shift), "describe");
            Eq("Ctrl+Alt+Win+Shift+Delete", KeyNames.Describe(0x2E, Mods.Ctrl | Mods.Alt | Mods.Win | Mods.Shift), "describe order");
        }

        private static void Settings()
        {
            string ini =
                "; comment\n" +
                "[settings]\n" +
                "numlock = off ; note\n" +
                "capslock = free\n" +
                "caps_tap_ms = 300\n" +
                "bogus = 1\n" +
                "[keys]\n" +
                "Alt+Q = type \u20B9 ; Rupee\n" +
                "Win+F5 = send Volume_Down\n" +
                "Win+F5 = send Volume_Up ; duplicate\n" +
                "Ctrl+J = explode\n" +
                "Ctrl+K = mouse_key middle\n" +
                "Caps+= = type plus\n" +
                "no equals sign\n" +
                "[snippets]\n" +
                "\";sig\" = Best wishes{enter}Me\n" +
                "\";sig\" = again\n" +
                "\"x\" = too short\n" +
                "nope = 1\n" +
                "[other]\n";
            Config c = Config.Parse(ini);
            Eq(LockMode.Off, c.NumLock, "numlock off");
            Eq(LockMode.Free, c.CapsLock, "capslock free");
            Eq(LockMode.Off, c.ScrollLock, "scrolllock default");
            Eq(300, c.CapsTapMs, "caps_tap_ms");

            Eq(3, c.Bindings.Count, "valid bindings");
            Eq("\u20B9", c.Bindings[0].Args, "rupee argument");
            Eq("Rupee", c.Bindings[0].Description, "description from comment");
            Eq("Alt+Q", c.Bindings[0].Combo, "combo text");
            Eq("send Volume_Down", c.Bindings[1].Description, "generated description");
            Eq(0xBB, c.Bindings[2].Vk, "Caps+= key");

            Eq(1, c.Snippets.Count, "valid snippets");
            Eq(";sig", c.Snippets[0].Trigger, "snippet trigger");
            Eq("Best wishes{enter}Me", c.Snippets[0].Text, "snippet text");

            // bogus setting, duplicate, unknown action, bad mouse_key arg, no '=', duplicate trigger,
            // short trigger, unquoted snippet, unknown section
            Eq(9, c.Errors.Count, "error count");
            True(c.Errors.Count > 0 && c.Errors[0].StartsWith("line 6:"), "errors carry line numbers");
            foreach (string e in c.Errors) Console.WriteLine("    (expected) " + e);
        }

        private static void BundledKeysIni()
        {
            string text;
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("SuperHotKey.keys.ini"))
            using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                text = r.ReadToEnd();
            Config c = Config.Parse(text);
            foreach (string e in c.Errors) Console.WriteLine("    " + e);
            Eq(0, c.Errors.Count, "keys.ini has no errors");
            True(c.Bindings.Count >= 20, "keys.ini has the day-one and extra shortcuts");
            Binding rupee = c.Bindings.Find(delegate(Binding b) { return b.Combo == "Alt+Q"; });
            True(rupee != null && rupee.Args == "\u20B9", "keys.ini types the rupee sign");
            Binding tick = c.Bindings.Find(delegate(Binding b) { return b.Combo == "`"; });
            True(tick != null && tick.Action == "mouse_key", "keys.ini: ` is the mouse key");
            Binding chrome = c.Bindings.Find(delegate(Binding b) { return b.Combo == "Win+B"; });
            True(chrome != null && ((List<string>)chrome.Data)[1].EndsWith("chrome.exe"), "keys.ini: Win+B path parsed");
            True(c.Bindings.Find(delegate(Binding b) { return b.Combo == "Win+C"; }) == null, "keys.ini: Win+C left free");
            Binding numPause = c.Bindings.Find(delegate(Binding b) { return b.Combo == "Win+NumLock"; });
            True(numPause != null && numPause.Action == "pause", "keys.ini: Win+NumLock pauses");
            KeyMap km = new KeyMap(c);
            True(km.Find(VK.NumLock, Mods.Win, true) != null, "keys.ini: Win+NumLock resumes while paused");
            True(km.Find(VK.NumLock, 0, false) == null, "keys.ini: NumLock alone is not a shortcut (stays locked on)");
            Eq(1, c.Snippets.Count, "keys.ini snippets");
            InfoList fnList = c.FindList("Fn keys Shortcuts");
            True(fnList != null && fnList.Rows.Count >= 20, "keys.ini: compact keyboard list");
            True(fnList != null && fnList.Rows.Exists(delegate(InfoRow r) { return r.Keys == "Fn + I" && r.Text.StartsWith("ScrollLock"); }), "keys.ini: keyboard Fn + I is ScrollLock");
            True(fnList != null && fnList.Rows.Exists(delegate(InfoRow r) { return r.Keys == "Fn + \\"; }), "keys.ini: keyboard backslash row parsed");
            True(c.Bindings.Exists(delegate(Binding b) { return b.Combo == "Caps+F" && b.Action == "show_list"; }), "keys.ini: Caps+F shows the keyboard list");
            InfoList win = c.FindList("Windows shortcuts");
            True(win != null && win.Rows.Count >= 30, "keys.ini: Windows shortcuts list");
            True(c.Bindings.Exists(delegate(Binding b) { return b.Combo == "Caps+A+H" && (int)b.Data == 30; }), "keys.ini: Caps+A+H = 30 minutes awake");
            True(c.Bindings.Exists(delegate(Binding b) { return b.Combo == "Caps+Shift+V" && b.Action == "paste_menu"; }), "keys.ini: paste menu");
            Eq(0xF59E0B, c.TopmostBorder, "keys.ini: border colour");
            True(c.BreakEveryMinutes >= 1 && c.BreakLengthSeconds >= 5 && c.BreakMessage.Length > 0, "keys.ini: eye-break settings read");
        }

        private static void Lookup()
        {
            Config c = Config.Parse(
                "[keys]\n" +
                "` = mouse_key left\n" +
                "Shift+` = mouse_key right\n" +
                "CapsLock = send Esc\n" +
                "Caps+H = remap Left\n" +
                "Caps+V = paste_plain\n" +
                "Win+ScrollLock = pause\n" +
                "Win+F5 = send Volume_Down\n");
            Eq(0, c.Errors.Count, "lookup config parses");
            KeyMap m = new KeyMap(c);
            True(m.CapsLayer, "Caps layer on when capslock = off");
            True(m.CapsTap != null && m.CapsTap.Action == "send", "plain CapsLock line is the tap action");
            True(m.Find(VK.Capital, 0, false) == null, "CapsLock down is not looked up as a shortcut");

            Eq("left", m.Find(VK.Backtick, 0, false).Args, "` finds left");
            Eq("right", m.Find(VK.Backtick, Mods.Shift, false).Args, "Shift+` finds right");
            True(m.Find(VK.Backtick, Mods.Ctrl, false) == null, "Ctrl+` passes through (VS Code terminal etc.)");

            True(m.Find('H', Mods.Caps, false) != null, "Caps+H");
            True(m.Find('H', Mods.Caps | Mods.Shift, false) != null, "Caps+Shift+H finds the remap (wildcard)");
            True(m.Find('V', Mods.Caps | Mods.Shift, false) == null, "Caps+Shift+V doesn't find paste_plain");
            True(m.Find('H', Mods.Shift, false) == null, "Shift+H is ordinary typing");

            True(m.Find(0x74, Mods.Win, true) == null, "paused: Win+F5 off");
            True(m.Find(VK.Scroll, Mods.Win, true) != null, "paused: Win+ScrollLock still works");

            Config free = Config.Parse("[settings]\ncapslock = free\n[keys]\nCapsLock = send Esc\n");
            KeyMap mf = new KeyMap(free);
            True(!mf.CapsLayer, "no Caps layer when capslock = free");
            True(mf.Find(VK.Capital, 0, false) != null, "capslock free: CapsLock line fires on press");
        }

        private static void Chords()
        {
            int vk, mods, chord;
            Eq(null, KeyNames.TryParseChord("Caps+A+H", true, out vk, out mods, out chord), "Caps+A+H parses");
            Eq((int)'A', chord, "chord first key");
            Eq((int)'H', vk, "chord second key");
            Eq(Mods.Caps, mods, "chord modifiers");
            Eq("Caps+A+H", KeyNames.Describe(vk, mods, chord), "chord described");
            True(KeyNames.TryParseChord("A+H", true, out vk, out mods, out chord) != null, "chord without a modifier rejected");
            True(KeyNames.TryParseChord("Caps+A+B+C", true, out vk, out mods, out chord) != null, "three keys rejected");
            True(KeyNames.TryParseChord("Caps+A+A", true, out vk, out mods, out chord) != null, "same key twice rejected");
            True(KeyNames.TryParseChord("Ctrl+CapsLock+H", true, out vk, out mods, out chord) != null, "CapsLock can't start a chord");
            True(KeyNames.TryParseCombo("Caps+A+H", true, out vk, out mods) != null, "no chords where only a combo is allowed (send)");

            Config c = Config.Parse("[keys]\nCaps+A = keep_awake\nCaps+A+H = keep_awake 30\nCaps+A+1 = keep_awake 60\nCaps+A+1 = keep_awake 90\nCaps+H = remap Left\n");
            Eq(1, c.Errors.Count, "duplicate chord reported");
            KeyMap m = new KeyMap(c);
            True(m.IsChordStart('A', Mods.Caps, false, null), "Caps+A starts a chord");
            True(!m.IsChordStart('A', 0, false, null), "plain A doesn't");
            True(!m.IsChordStart('A', Mods.Caps, true, null), "no chords while paused");
            Eq(30, (int)m.FindChord('A', 'H', Mods.Caps, false, null).Data, "Caps+A+H = 30 minutes");
            Eq(60, (int)m.FindChord('A', '1', Mods.Caps, false, null).Data, "Caps+A+1 = 60 minutes (first line wins)");
            True(m.FindChord('A', '9', Mods.Caps, false, null) == null, "Caps+A+9 not set");
            Eq(0, (int)m.Find('A', Mods.Caps, false).Data, "Caps+A on its own still toggles");
            True(m.Find('H', Mods.Caps, false).Action == "remap", "Caps+H is still the arrow key");
        }

        private static void AppKeys()
        {
            Config c = Config.Parse(
                "[keys]\nCaps+N = send Ctrl+N\nCaps+Q = send Esc\n" +
                "[keys: Chrome.exe]\nCaps+N = send Ctrl+T ; New tab\nCaps+N = send Ctrl+W\nCapsLock = send Esc\n" +
                "[keys: notepad]\nCaps+B = send Ctrl+B\n" +
                "[keys:]\n");
            Eq(3, c.Errors.Count, "app errors: duplicate, CapsLock tap, missing name");
            foreach (string e in c.Errors) Console.WriteLine("    (expected) " + e);
            KeyMap m = new KeyMap(c);
            True(m.HasAppKeys, "has app keys");
            Eq("Ctrl+T", m.Find('N', Mods.Caps, false, "chrome").Args, "Chrome's own Caps+N wins");
            Eq("Ctrl+N", m.Find('N', Mods.Caps, false, "notepad").Args, "elsewhere the general Caps+N");
            Eq("Ctrl+N", m.Find('N', Mods.Caps, false, null).Args, "no app known: general");
            Eq("Esc", m.Find('Q', Mods.Caps, false, "chrome").Args, "general lines still work in Chrome");
            True(m.Find('B', Mods.Caps, false, "chrome") == null, "Notepad's line does nothing in Chrome");
            Eq("chrome", c.Bindings.Find(delegate(Binding b) { return b.Args == "Ctrl+T"; }).App, ".exe dropped, lower case");
        }

        private static void PasteFormats()
        {
            Eq("a b\r\nc", TextTools.Trimmed("  a b  \n  c \n\n"), "trimmed");
            Eq("one two three", TextTools.OneLine(" one\r\ntwo\n\n three "), "one line");
            Eq("This is one paragraph.\r\n\r\nAnd another one.",
                TextTools.RemoveHardReturns("This is one\r\nparagraph.\r\n\r\n\r\nAnd another\none.\n"), "remove hard returns keeps paragraphs");
            Eq("a\r\nb", TextTools.RemoveBlankLines("a\n\n   \nb"), "remove blank lines");
            Eq("\u2022 apples\r\n\u2022 pears", TextTools.BulletList("- apples\n\n2. pears"), "bullet list replaces old markers");
            Eq("1. apples\r\n2. pears", TextTools.NumberedList("\u2022 apples\npears"), "numbered list");
            // The owner's example: remove hard returns + remove blank lines + numbered list.
            string pdf = "First point that was\r\nbroken over lines.\r\n\r\nSecond point,\r\nalso broken.\r\n\r\n\r\nThird.";
            Eq("1. First point that was broken over lines.\r\n2. Second point, also broken.\r\n3. Third.",
                TextTools.ApplyPasteOptions(pdf, new List<string> { "numbers", "blanklines", "hardreturns" }), "combined options, any tick order");
            Eq(pdf, TextTools.ApplyPasteOptions(pdf, new List<string>()), "no ticks = plain text");
            Eq("\u2022 HELLO WORLD", TextTools.ApplyPasteOptions("  hello\n world ", new List<string> { "bullets", "upper", "oneline" }), "clean-up, then case, then list");
            Eq("#2563EB", ColorPicker.Format(0x25, 0x63, 0xEB, ""), "colour as hex");
            Eq("rgb(37, 99, 235)", ColorPicker.Format(0x25, 0x63, 0xEB, "rgb"), "colour as rgb");
        }

        private static void DisplayMathTests()
        {
            double[] neutral = DisplayMath.Multipliers(6500);
            True(Math.Abs(neutral[0] - 1) < 1e-9 && Math.Abs(neutral[1] - 1) < 1e-9 && Math.Abs(neutral[2] - 1) < 1e-9, "6500K is neutral");
            double[] warm = DisplayMath.Multipliers(3400);
            True(warm[0] == 1 && warm[1] < 1 && warm[2] < warm[1], "3400K: full red, less green, even less blue");
            ushort[] ramp = DisplayMath.Ramp(6500);
            True(ramp[0] == 0 && ramp[255] == 65535 && ramp[256 + 128] == 128 * 257 && ramp[512 + 255] == 65535, "6500K ramp is the identity");

            int seg;
            // day from 07:00, night from 21:00, 30-minute fades
            Eq(0.0, DisplayMath.NightFactor(12 * 60, 420, 1260, 30, out seg), "noon is day");
            Eq(0, seg, "noon segment");
            Eq(0.5, DisplayMath.NightFactor(21 * 60 + 15, 420, 1260, 30, out seg), "21:15 is half way into the evening fade");
            Eq(1, seg, "evening segment");
            Eq(1.0, DisplayMath.NightFactor(2 * 60, 420, 1260, 30, out seg), "02:00 is night");
            Eq(2, seg, "night segment");
            Eq(0.5, DisplayMath.NightFactor(6 * 60 + 45, 420, 1260, 30, out seg), "06:45 is half way through the morning fade");
            Eq(3, seg, "morning segment");
            Eq(0.0, DisplayMath.NightFactor(7 * 60, 420, 1260, 30, out seg), "07:00 is day");
            Eq(1.0, DisplayMath.NightFactor(23 * 60, 420, 1260, 0, out seg), "no fade: 23:00 is night");

            int rise, set;
            True(DisplayMath.SunTimes(new DateTime(2026, 12, 21), 51.5074, -0.1278, 0, out rise, out set), "London has a sunrise");
            True(Math.Abs(rise - (8 * 60 + 4)) <= 10, "London sunrise ~08:04 on 21 Dec, got " + rise / 60 + ":" + rise % 60);
            True(Math.Abs(set - (15 * 60 + 53)) <= 10, "London sunset ~15:53 on 21 Dec, got " + set / 60 + ":" + set % 60);
            True(!DisplayMath.SunTimes(new DateTime(2026, 12, 21), 80, 0, 0, out rise, out set), "no sunrise near the North Pole in December");
            Eq(55, DisplayMath.Lerp(70, 40, 0.5), "lerp");
            List<int> offOnly = MonitorControl.VcpValues("(prot(monitor)type(LCD)model(Monitor 2)vcp(02 04 D6(01 05) DF)mswhql(1))", "D6");
            True(offOnly != null && offOnly.Count == 2 && offOnly[0] == 1 && offOnly[1] == 5, "Monitor 2 lists power modes 01 05");
            List<int> standby = MonitorControl.VcpValues("vcp(10 12 D6(01 04 05) DF E0(00 01))", "d6");
            True(standby != null && standby.Contains(4), "Monitor 1 lists standby (04)");
            True(MonitorControl.VcpValues("vcp(10 12)", "D6") == null, "no D6 listed");

            byte[] edid = new byte[128];
            int o = 72; edid[o + 3] = 0xFC;
            byte[] name = System.Text.Encoding.ASCII.GetBytes("Monitor 1\n     ");
            Array.Copy(name, 0, edid, o + 5, name.Length);
            Eq("Monitor 1", Displays.EdidName(edid), "EDID model name");
            Eq(null, Displays.EdidName(new byte[10]), "short EDID");
        }

        private static void IniEditing()
        {
            string ini = "; top\r\n[settings]\r\nnumlock = on\r\n\r\n[Wallpaper]\r\nevery = 30   ; minutes\r\nMonitor 1 = C:\\Old\r\n\r\n[keys]\r\nWin+B = app chrome x\r\n";
            string a = IniWriter.Update(ini, "wallpaper", "every", "60");
            True(a.Contains("every = 60   ; minutes"), "value replaced, comment kept");
            string b = IniWriter.Update(a, "wallpaper", "Monitor 2", "D:\\Portrait");
            True(b.Contains("Monitor 1 = C:\\Old\r\nMonitor 2 = D:\\Portrait\r\n\r\n[keys]"), "new line added at the end of its section, before the blank line");
            string c = IniWriter.Update(b, "display: Monitor 1", "day", "70% 6500K");
            True(c.EndsWith("Win+B = app chrome x\r\n\r\n[display: Monitor 1]\r\nday = 70% 6500K\r\n"), "missing section added at the end");
            string d = IniWriter.Update(c, "Display:Monitor 1", "DAY", "60% 6000K");
            True(d.Contains("DAY = 60% 6000K") || d.Contains("day = 60% 6000K"), "section and name matched ignoring case and spaces");
            True(!d.Contains("70% 6500K"), "old value gone");
            Eq(Config.Parse(d).Errors.Count, 0, "edited file still parses");
        }

        private static void DisplaySettings()
        {
            Config c = Config.Parse(
                "[display]\nschedule = 07:00 21:30\nfade_minutes = 45\ndim = 60%\nbrightness_step = 5\n" +
                "[display: Monitor 1]\nday = 70% 6500K\nnight = 3400K 40%\n" +
                "[display: Monitor 2]\nnight = 30%\nday = 9000K\n" +
                "[wallpaper]\nevery = 30\nMonitor 1 = D:\\Pictures\\Wide\nMonitor 2 = \"D:\\Pictures\\Tall\"\n" +
                "[display]\nschedule = sun 51.51 -0.13\n");
            Eq(1, c.Errors.Count, "9000K rejected");
            Eq(ScheduleMode.Sun, c.Schedule, "later schedule line wins (sun)");
            Eq(51.51, c.Latitude, "latitude");
            Eq(45, c.FadeMinutes, "fade");
            Eq(60, c.DimPercent, "dim");
            Eq(5, c.BrightnessStep, "step");
            DisplayProfile p = c.Profiles["monitor 1"];
            Eq(70, p.DayBrightness, "day brightness");
            Eq(40, p.NightBrightness, "night brightness (order doesn't matter)");
            Eq(3400, p.NightTemp, "night warmth");
            Eq(30, c.Profiles["Monitor 2"].NightBrightness, "model with a space");
            Eq(30, c.WallpaperMinutes, "wallpaper interval");
            Eq("D:\\Pictures\\Tall", c.WallpaperFolders["monitor 2"], "wallpaper folder, quotes removed");

            Config t = Config.Parse("[display]\nschedule = 06:30 22:00\n");
            Eq(ScheduleMode.Times, t.Schedule, "times schedule");
            Eq(390, t.DayStart, "day start");
            Eq(1320, t.NightStart, "night start");

            Config k = Config.Parse("[keys]\nCaps+= = brightness +\nCaps+- = brightness -10 all\nCaps+0 = brightness 50%\nCaps+9 = brightness up\n");
            Eq(1, k.Errors.Count, "bad brightness argument rejected");
            int[] plus = (int[])k.Bindings[0].Data;
            True(plus[0] == 0 && plus[1] == 1 && plus[3] == 1, "brightness + uses the step");
            int[] minus = (int[])k.Bindings[1].Data;
            True(minus[0] == -10 && minus[1] == 1 && minus[2] == 1, "brightness -10 all");
            Eq(50, ((int[])k.Bindings[2].Data)[0], "brightness 50%");
        }

        private static void EyeBreakTests()
        {
            const long M = 60000, S = 1000;
            EyeBreakSchedule s = new EyeBreakSchedule();
            Eq(BreakEvent.None, s.Tick(0, 0, false), "off: nothing");
            s.Enabled = true;                       // 20 min, 20 s, warn 10 s
            Eq(BreakEvent.None, s.Tick(0, 0, false), "turning on schedules");
            Eq(BreakState.Waiting, s.State, "waiting");
            Eq(20 * M, s.NextAt, "first break in 20 minutes");
            Eq(BreakEvent.None, s.Tick(20 * M - 11 * S, 0, false), "no warning 11 s before");
            Eq(BreakEvent.ShowWarning, s.Tick(20 * M - 10 * S, 0, false), "warning 10 s before");
            Eq(BreakEvent.None, s.Tick(20 * M - 5 * S, 0, false), "warning only once");
            Eq(BreakEvent.StartBreak, s.Tick(20 * M, 0, false), "break starts on time");
            Eq(20 * M + 20 * S, s.EndsAt, "break lasts 20 s");
            Eq(BreakEvent.None, s.Tick(20 * M + 10 * S, 400, false), "idle during a break changes nothing");
            Eq(BreakEvent.EndBreak, s.Tick(20 * M + 20 * S, 0, false), "break ends");
            Eq(40 * M + 20 * S, s.NextAt, "next break a full interval after the end");

            // Away: 5 minutes without input counts as a rest.
            Eq(BreakEvent.None, s.Tick(30 * M, 299, false), "4:59 idle is not away");
            Eq(BreakEvent.None, s.Tick(31 * M, 300, false), "5:00 idle is away");
            True(s.Away, "away");
            Eq(BreakEvent.None, s.Tick(45 * M, 900, false), "no break while away, even when due");
            Eq(BreakEvent.None, s.Tick(46 * M, 2, false), "back");
            True(!s.Away, "not away any more");
            Eq(66 * M, s.NextAt, "a full interval from coming back");

            // Locked counts as away; a warning on screen is closed.
            s.Tick(66 * M - 5 * S, 0, false);
            Eq(BreakState.Warning, s.State, "warning before locking");
            Eq(BreakEvent.CloseWarning, s.Tick(66 * M - 4 * S, 0, true), "locking closes the warning");
            Eq(BreakEvent.None, s.Tick(70 * M, 0, true), "no break while locked");
            s.Tick(80 * M, 0, false);
            Eq(100 * M, s.NextAt, "unlocked: full interval");

            // Asleep counts as away.
            s.Tick(100 * M - 5 * S, 0, false);
            Eq(BreakEvent.CloseWarning, s.Suspended(), "sleep closes the warning");
            s.Tick(200 * M, 0, false);
            Eq(220 * M, s.NextAt, "after sleep: full interval");

            // Postpone and skip.
            s.Tick(220 * M - 5 * S, 0, false);
            Eq(BreakEvent.CloseWarning, s.Postpone(220 * M - 5 * S), "postpone closes the warning");
            Eq(225 * M, s.NextAt, "postponed 5 minutes");
            Eq(BreakEvent.StartBreak, s.StartNow(221 * M), "start now");
            Eq(BreakEvent.EndBreak, s.EndNow(221 * M + 3 * S), "skip");
            Eq(241 * M + 3 * S, s.NextAt, "after a skip: full interval");

            // No warning when warn = 0; turning off clears everything.
            s.WarnSeconds = 0;
            Eq(BreakEvent.None, s.Tick(241 * M + 2 * S, 0, false), "no warning with warn = 0");
            Eq(BreakEvent.StartBreak, s.Tick(241 * M + 3 * S, 0, false), "break without warning");
            s.EndNow(241 * M + 4 * S);
            s.Enabled = false;
            s.Tick(242 * M, 0, false);
            Eq(BreakState.Off, s.State, "turned off");

            Config c = Config.Parse("[eye_breaks]\nenabled = on\nevery = 25\nlength = 30\nwarn = 0\nallow_skip = on\nmessage = Blink ; and breathe\nevery = 999\n");
            Eq(1, c.Errors.Count, "every = 999 rejected");
            True(c.BreaksEnabled && c.BreakAllowSkip, "on, skip allowed");
            Eq(25, c.BreakEveryMinutes, "every");
            Eq(30, c.BreakLengthSeconds, "length");
            Eq(0, c.BreakWarnSeconds, "warn");
            Eq("Blink ; and breathe", c.BreakMessage, "message keeps ' ;'");
        }

        private static void Lists()
        {
            Config c = Config.Parse(
                "[keys]\n" +
                "Caps+F = show_list My Board\n" +
                "Caps+X = show_list Missing\n" +
                "[list: My Board]\n" +
                "Locks\n" +
                "Fn + I = ScrollLock (Win + Fn + I pauses)\n" +
                "Fn + = = Equals key row\n" +
                "Fn+= = Also equals\n" +
                "Fn + B =\n" +
                "[list: my board]\n" +
                "[list:]\n");
            Eq(1, c.Lists.Count, "one list");
            InfoList l = c.FindList("MY BOARD");
            True(l != null, "list found by name, any case");
            Eq(4, l.Rows.Count, "rows (the empty-text row is skipped)");
            Eq(null, l.Rows[0].Keys, "line without = is a heading");
            Eq("Locks", l.Rows[0].Text, "heading text");
            Eq("Fn + I", l.Rows[1].Keys, "row keys");
            Eq("ScrollLock (Win + Fn + I pauses)", l.Rows[1].Text, "row text keeps '+' and brackets");
            Eq("Fn + =", l.Rows[2].Keys, "the = key with spaces");
            Eq("Fn+=", l.Rows[3].Keys, "the = key without spaces");
            Eq(1, c.Bindings.Count, "show_list for a missing list is dropped");
            Eq("Caps+F", c.Bindings[0].Combo, "show_list for an existing list is kept");
            // missing list, empty text, duplicate list name, list without a name
            Eq(4, c.Errors.Count, "list errors");
            True(c.Errors.Count == 4 && c.Errors[0].StartsWith("line 3:"), "errors sorted by line");
            foreach (string e in c.Errors) Console.WriteLine("    (expected) " + e);
        }

        private static void Templates()
        {
            DateTime d = new DateTime(2026, 12, 21, 9, 5, 0);
            Eq("21-12-2026", TextTemplate.Expand("{date:dd-MM-yyyy}", d), "date format");
            Eq("2026-12-21", TextTemplate.Expand("{date}", d), "default date");
            Eq("at 09:05", TextTemplate.Expand("at {date:HH:mm}", d), "time");
            Eq("a\nb\tc", TextTemplate.Expand("a{enter}b{TAB}c", d), "enter and tab");
            Eq("{unknown} {", TextTemplate.Expand("{unknown} {", d), "unknown placeholders stay");
            True(KeyboardHook.EndsWith(new StringBuilder("hello;date"), ";date"), "trigger matches at the end");
            True(!KeyboardHook.EndsWith(new StringBuilder(";dat"), ";date"), "partial trigger doesn't match");
        }

        // Regression: ToUnicodeEx was declared without CharSet.Unicode, so its char[] went to
        // Windows as a buffer half the size Windows writes into. Every key press corrupted the
        // heap, and the app crashed with 0xc0000374 after a few minutes of typing.
        private static void ApiDeclarations()
        {
            foreach (MethodInfo m in typeof(Native).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                object[] attrs = m.GetCustomAttributes(typeof(System.Runtime.InteropServices.DllImportAttribute), false);
                if (attrs.Length == 0) continue;
                bool text = false;
                foreach (ParameterInfo p in m.GetParameters())
                {
                    Type t = p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : p.ParameterType;
                    if (t == typeof(string) || t == typeof(StringBuilder) || t == typeof(char[])) text = true;
                }
                if (!text) continue;
                System.Runtime.InteropServices.DllImportAttribute d = (System.Runtime.InteropServices.DllImportAttribute)attrs[0];
                Eq(System.Runtime.InteropServices.CharSet.Unicode, d.CharSet, m.Name + " passes text, so must be CharSet.Unicode");
            }

            // Structs passed to Windows that hold text must be Unicode too.
            foreach (MethodInfo m in typeof(Native).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.GetCustomAttributes(typeof(System.Runtime.InteropServices.DllImportAttribute), false).Length == 0) continue;
                foreach (ParameterInfo p in m.GetParameters())
                {
                    Type t = p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : p.ParameterType;
                    if (t.IsArray) t = t.GetElementType();
                    if (!t.IsValueType || t.IsPrimitive || t.IsEnum) continue;
                    bool hasText = false;
                    foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        if (f.FieldType == typeof(string)) hasText = true;
                    }
                    if (hasText) Eq(System.Runtime.InteropServices.CharSet.Unicode, t.StructLayoutAttribute.CharSet, m.Name + ": struct " + t.Name + " holds text, so must be CharSet.Unicode");
                }
            }

            // Sizes Windows expects (64-bit).
            if (IntPtr.Size == 8)
            {
                Eq(40, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.INPUT)), "INPUT size");
                Eq(48, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MSG)), "MSG size");
                Eq(220, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.DEVMODE)), "DEVMODE size");
                Eq(840, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE)), "DISPLAY_DEVICE size");
                Eq(264, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.PHYSICAL_MONITOR)), "PHYSICAL_MONITOR size");
                Eq(104, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MONITORINFOEX)), "MONITORINFOEX size");
                Eq(40, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MONITORINFO)), "MONITORINFO size");
                Eq(44, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.WINDOWPLACEMENT)), "WINDOWPLACEMENT size");
                Eq(24, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.KBDLLHOOKSTRUCT)), "KBDLLHOOKSTRUCT size");
            }

            // ToUnicodeEx gives the character for a key ('a' for the A key, no Shift).
            char[] buf = new char[8];
            int n = Native.ToUnicodeEx(0x41, Native.MapVirtualKey(0x41, 0), new byte[256], buf, buf.Length, 4, Native.GetKeyboardLayout(0));
            Eq(1, n, "ToUnicodeEx returns one character for A");
            Eq('a', char.ToLowerInvariant(buf[0]), "ToUnicodeEx gives a for A");
        }

        private static void ArgSplitting()
        {
            List<string> a = Config.SplitArgs("chrome \"C:\\Program Files\\x.exe\" --new-window");
            Eq(3, a.Count, "three args");
            Eq("C:\\Program Files\\x.exe", a[1], "quoted path kept whole");
            Eq("--new-window", a[2], "trailing arg");
        }
    }
}
