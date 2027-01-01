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
            Run("monitor back in its place", MonitorReturns);
            Run("saved monitor layout", SavedLayout);
            Run("monitors switched off", SwitchedOffMonitors);
            Run("monitor numbers", MonitorNumbers);
            Run("keys.ini editing", IniEditing);
            Run("display and wallpaper settings", DisplaySettings);
            Run("eye breaks", EyeBreakTests);
            Run("keys held and missed", HeldKeys);
            Run("snap slots", SnapSlots);
            Run("app rules", AppRuleTests);
            Run("window layouts", LayoutTests);
            Run("always open here", RuleHereTests);
            Run("quick notes", NoteTests);
            Run("daily stats", StatsTests);
            Run("key counts", KeyCountTests);
            Run("scenes", SceneTests);
            Run("the taskbar's room", TaskbarTests);
            Run("smooth crossing", CrossingTests);
            Run("mouse connection lost", HookWatchTests);
            Run("sleep and screens off", PowerTests);
            Run("full-screen games and videos", FullScreenTests);
            Run("dimming the other monitor", DimTests);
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
            Eq("It\u2019s O\u2019neil\u2019s 3rd And 21st Day", TextTools.Title("it\u2019s o\u2019neil\u2019s 3RD and 21st day"), "title: curly apostrophes, 3rd");
            Eq("It's Fine", TextTools.Title("it's fine"), "title: straight apostrophe");
            Eq("\u00C9cole. \"Oui.\" Non", TextTools.Sentence("\u00E9cole. \"oui.\" non"), "sentence: accents and quotes");
            Eq("  \u201CHello\u201D", TextTools.Sentence("  \u201Chello\u201D"), "sentence: spaces and a quote first");
            Eq("One\r\ntwo\r\n\r\nThree", TextTools.Sentence("one\r\ntwo\r\n\r\nthree"), "sentence: new paragraph, but not every line");
            Eq("3 items", TextTools.Sentence("3 items"), "sentence: starts with a number");
            if (System.Globalization.CultureInfo.CurrentCulture.TwoLetterISOLanguageName == "en")
                Eq("So I think I'm in, i.e. Yes", TextTools.Sentence("so i think i'm in, i.e. yes"), "sentence: the word I");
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
            True(fnList != null && fnList.Rows.Count >= 20, "keys.ini: Fn keys list");
            True(fnList != null && fnList.Rows.Exists(delegate(InfoRow r) { return r.Keys == "Fn + I" && r.Text.StartsWith("ScrollLock"); }), "keys.ini: Fn + I is ScrollLock");
            True(fnList != null && fnList.Rows.Exists(delegate(InfoRow r) { return r.Keys == "Fn + \\"; }), "keys.ini: backslash row parsed");
            True(c.Bindings.Exists(delegate(Binding b) { return b.Combo == "Caps+F" && b.Action == "show_list"; }), "keys.ini: Caps+F shows the Fn keys list");
            InfoList win = c.FindList("Windows shortcuts");
            True(win != null && win.Rows.Count >= 30, "keys.ini: Windows shortcuts list");
            True(c.Bindings.Exists(delegate(Binding b) { return b.Combo == "Caps+A+H" && (int)b.Data == 30; }), "keys.ini: Caps+A+H = 30 minutes awake");
            True(c.Bindings.Exists(delegate(Binding b) { return b.Combo == "Caps+Shift+V" && b.Action == "paste_menu"; }), "keys.ini: paste menu");
            Eq(0xF59E0B, c.TopmostBorder, "keys.ini: border colour");
            Eq(14, c.Bindings.FindAll(delegate(Binding b) { return b.Action == "snap"; }).Count, "keys.ini: snap positions");
            Eq(6, c.Bindings.FindAll(delegate(Binding b) { return b.Action == "layout"; }).Count, "keys.ini: window layouts");
            Eq("screens_off", c.Bindings.Find(delegate(Binding b) { return b.Combo == "Caps+Z"; }).Action, "keys.ini: Caps+Z");
            Eq("Win+Shift+F12", string.Join(" ", c.Bindings.FindAll(delegate(Binding b) { return b.Action == "sleep"; }).ConvertAll(delegate(Binding b) { return b.Combo; }).ToArray()), "keys.ini: sleep");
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
            // The example from the request: remove hard returns + remove blank lines + numbered list.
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
            List<int> offOnly = MonitorControl.VcpValues("(prot(monitor)type(LCD)model(MODEL-B)vcp(02 04 D6(01 05) DF)mswhql(1))", "D6");
            True(offOnly != null && offOnly.Count == 2 && offOnly[0] == 1 && offOnly[1] == 5, "a monitor listing power modes 01 05");
            List<int> standby = MonitorControl.VcpValues("vcp(10 12 D6(01 04 05) DF E0(00 01))", "d6");
            True(standby != null && standby.Contains(4), "a monitor listing standby (04)");
            True(MonitorControl.VcpValues("vcp(10 12)", "D6") == null, "no D6 listed");

            byte[] edid = new byte[128];
            int o = 72; edid[o + 3] = 0xFC;
            byte[] name = System.Text.Encoding.ASCII.GetBytes("MODEL-A\n     ");
            Array.Copy(name, 0, edid, o + 5, name.Length);
            Eq("MODEL-A", Displays.EdidName(edid), "EDID model name");
            Eq(null, Displays.EdidName(new byte[10]), "short EDID");
        }

        private static Dictionary<string, System.Drawing.Point> At(params object[] nameXY)
        {
            Dictionary<string, System.Drawing.Point> d = new Dictionary<string, System.Drawing.Point>();
            for (int i = 0; i < nameXY.Length; i += 3) d[(string)nameXY[i]] = new System.Drawing.Point((int)nameXY[i + 1], (int)nameXY[i + 2]);
            return d;
        }

        private static void MonitorReturns()
        {
            // The main display (left) was off, so the right one had become main at 0,0.
            Dictionary<string, System.Drawing.Point> p = DisplayLayout.PlacesWithReturned("A", true, At("A", 0, 0, "B", 3840, 0), At("B", 0, 0));
            Eq(new System.Drawing.Point(0, 0), p["A"], "main display is back at 0,0");
            Eq(new System.Drawing.Point(3840, 0), p["B"], "the other one is on its right again");

            // The second display was off: the main one never moved.
            p = DisplayLayout.PlacesWithReturned("B", false, At("A", 0, 0, "B", 3840, 200), At("A", 0, 0));
            Eq(new System.Drawing.Point(0, 0), p["A"], "main display stays");
            Eq(new System.Drawing.Point(3840, 200), p["B"], "second display back where it was");

            // Main display on the right, the other to its left (negative position).
            p = DisplayLayout.PlacesWithReturned("A", true, At("A", 0, 0, "B", -1080, -100), At("B", 0, 0));
            Eq(new System.Drawing.Point(0, 0), p["A"], "right-hand main display back at 0,0");
            Eq(new System.Drawing.Point(-1080, -100), p["B"], "the other one is on its left again");

            // Three displays, the main one off: both others keep their places.
            p = DisplayLayout.PlacesWithReturned("A", true, At("A", 0, 0, "B", 3840, 0, "C", 4920, 0), At("B", 0, 0, "C", 1080, 0));
            Eq(new System.Drawing.Point(3840, 0), p["B"], "three displays: second");
            Eq(new System.Drawing.Point(4920, 0), p["C"], "three displays: third");

            True(DisplayLayout.PlacesWithReturned("A", true, At("A", 0, 0, "B", 3840, 0), At("C", 0, 0)) == null, "no neighbour from before: null");
        }

        // Monitors that are showing the output start with '*'.
        private static DisplayOutput Out(string device, bool attached, params string[] monitors)
        {
            DisplayOutput o = new DisplayOutput();
            o.DeviceName = device;
            o.Attached = attached;
            foreach (string m in monitors)
            {
                o.Monitors.Add(m.TrimStart('*'));
                if (m[0] == '*') o.Active.Add(m.TrimStart('*'));
            }
            return o;
        }

        private static string Off(params DisplayOutput[] outputs)
        {
            List<string> s = new List<string>();
            foreach (KeyValuePair<string, string> p in Displays.SwitchedOff(new List<DisplayOutput>(outputs))) s.Add(p.Key + " on " + p.Value);
            return string.Join(", ", s.ToArray());
        }

        private static void SwitchedOffMonitors()
        {
            // As Windows really lists it: B is off, and appears under every output, first on the busy one.
            DisplayOutput busy = Out("D1", true, "B", "*A");
            Eq("A", busy.Monitor, "the active monitor, not the first one listed");
            Eq("B on D2", Off(busy, Out("D2", false, "B"), Out("D3", false, "B"), Out("D4", false, "B")), "one monitor off: listed once");
            Eq("", Off(Out("D1", true, "*A"), Out("D2", true, "*B"), Out("D3", false), Out("D4", false)), "all on: none listed");
            Eq("", Off(Out("D1", true, "*A"), Out("D2", true, "*B"), Out("D3", false, "a", "B")), "a monitor that's on is never listed");
            Eq("B on D2, C on D3", Off(Out("D1", true, "B", "C", "*A"), Out("D2", false, "B", "C"), Out("D3", false, "B", "C"), Out("D4", false, "B", "C")), "two off: an output each");
            Eq("", Off(Out("D1", true, "*A", "*B"), Out("D2", false, "A", "B")), "same picture on both: both are on");
            Eq(null, Out("D1", true).Monitor, "no monitor known");
        }

        private static Native.RECT Rect(int left, int top, int right, int bottom)
        {
            Native.RECT r = new Native.RECT();
            r.Left = left; r.Top = top; r.Right = right; r.Bottom = bottom;
            return r;
        }

        private static string Slot(string text, Native.RECT work)
        {
            SnapSlot s = SnapSlot.Parse(text);
            if (s == null) return "none";
            Native.RECT r = s.In(work);
            return string.Format("{0},{1} {2}x{3}", r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
        }

        private static void PowerTests()
        {
            Func<bool> oldKeys = Power.KeysHeld; Func<int> oldClock = Power.Clock, oldInput = Power.LastInput;
            Func<int> oldKey = Power.LastKey; Func<System.Drawing.Point> oldPointer = Power.Pointer; int key = int.MaxValue - 4000; System.Drawing.Point at = new System.Drawing.Point(100, 100);
            Action oldOff = Power.TurnOff, oldSuspend = Power.Suspend; Func<uint, uint> oldState = Power.SetState;
            Action<bool> oldListen = Power.Listen; bool listening = false;
            // The clock starts just before it wraps round, as it does after 25 days without a restart.
            int now = int.MaxValue - 3000, input = now; bool held = true; string done = ""; uint state = 0;
            const uint Pc = Native.ES_CONTINUOUS | Native.ES_SYSTEM_REQUIRED, Both = Pc | Native.ES_DISPLAY_REQUIRED;
            Action<int> wait = delegate(int ms) { for (int t = 0; t < ms; t += 50) { unchecked { now += 50; } Power.Step(); } };
            Action<int> use = delegate(int ms) { for (int t = 0; t < ms; t += 50) { unchecked { now += 50; } input = now; Power.Step(); } };
            try
            {
                Power.KeysHeld = delegate { return held; };
                Power.Clock = delegate { return now; };
                Power.LastInput = delegate { return input; };
                Power.LastKey = delegate { return key; };
                Power.Pointer = delegate { return at; };
                Power.TurnOff = delegate { done += "off(" + (state == Pc) + ") "; };
                Power.Suspend = delegate { done += "sleep "; };
                Power.SetState = delegate(uint f) { state = f; return 0; };
                Power.Listen = delegate(bool on) { listening = on; };

                Power.ScreensOff();
                wait(2000);
                Eq("", done, "keys still held: not yet");
                held = false; input = now;
                wait(400);
                Eq("", done, "just released: not yet");
                wait(200);
                Eq("off(True) ", done, "then off, with the PC already kept awake");
                wait(3 * 3600000);
                True(Power.Holding && state == Pc, "three hours later: still awake");
                True(Power.Dark, "no eye breaks while the screens are off");
                use(1000);
                True(!Power.Dark, "but once they're on again");
                wait(30000);
                True(Power.Holding, "mouse knocked: still awake");
                wait(3600000);
                use(500);
                True(Power.Holding && state == Pc, "knocked again an hour later: still awake");
                use(21000);
                True(!Power.Holding && state == Native.ES_CONTINUOUS, "you're back: normal again");
                Eq("off(True) ", done, "turned off once");

                // With keep awake on, the screens may go off too; afterwards it's as before.
                Power.KeepAwake = true;
                Eq(Both, state, "keep awake: PC and screens");
                Power.ScreensOff();
                wait(1000);
                Eq(Pc, state, "screens off: only the PC");
                use(22000);
                Eq(Both, state, "back: keep awake as before");
                Power.ScreensOff();
                wait(1000);
                Power.KeepAwake = false;
                Eq(Pc, state, "its timer ends while the screens are off: the PC stays awake");

                done = "";
                Power.Sleep();
                held = true;
                wait(4900);
                Eq("", done, "sleep waits for the keys too");
                wait(200);
                Eq("sleep ", done, "but not for ever");
                True(!Power.Holding && state == Native.ES_CONTINUOUS, "asked to sleep: nothing keeps it awake");
                held = false;
                Power.ScreensOff();
                Power.Sleep();
                wait(1000);
                Eq("sleep sleep ", done, "the last one asked for wins");

                // For the log: what turned the screens on.
                Power.ScreensOff();
                wait(1000);
                Eq("no key or mouse, something else turned them on", Power.Cause(), "nothing touched");
                wait(50); input = now;
                Eq("other input, such as a click", Power.Cause(), "a click");
                at = new System.Drawing.Point(97, 101);
                Eq("the mouse moved (3 px)", Power.Cause(), "the mouse");
                key = now;
                Eq("a key was pressed", Power.Cause(), "a key");

                // A wireless mouse that goes to sleep sends a last report without anything in it. That turns
                // the screens on, so they're turned off again.
                Power.Stop();
                True(!listening, "the mouse isn't followed otherwise");
                Action off = delegate { done = ""; Power.ScreensOff(); wait(1000); wait(300000); };
                Action empty = delegate { input = now; Power.MouseReport(true); Power.ScreensChanged(true); };
                off();
                True(listening, "but it is while the screens are off");
                empty();
                Eq("the mouse sent an empty signal", Power.Cause(), "in the log");
                wait(4000);
                Eq("off(True) ", done, "first Windows has to find all monitors again");
                wait(2000);
                Eq("off(True) off(True) ", done, "then off again");
                True(Power.Dark && state == Pc, "as if nothing had happened");
                empty(); wait(6000);
                empty(); wait(6000);
                Eq("off(True) off(True) off(True) off(True) ", done, "three times");
                empty(); wait(6000);
                Eq("off(True) off(True) off(True) off(True) ", done, "but it doesn't go on for ever");
                Action<string, Action> stays = delegate(string what, Action act)
                {
                    off(); empty(); wait(2000); act(); wait(10000);
                    Eq("off(True) ", done, "they stay on: " + what);
                };
                stays("the mouse is used", delegate { input = now; Power.MouseReport(false); });
                True(!listening, "no need to follow it any more");
                stays("used, then empty again", delegate { input = now; Power.MouseReport(false); Power.MouseReport(true); });
                stays("a key", delegate { input = key = now; });
                stays("touch or a pen", delegate { input = now; });
                off(); input = now; Power.ScreensChanged(true); wait(10000);
                Eq("off(True) ", done, "they stay on: nothing from the mouse at all");
                off(); empty(); wait(2000); Power.Stop(); wait(10000);
                Eq("off(True) ", done, "closing the program: not turned off any more");
                Power.ScreensOff(); wait(1000); use(22000);
                True(!listening && !Power.Holding, "you're back: the mouse isn't followed any more");
            }
            finally
            {
                Power.Stop();
                Power.KeysHeld = oldKeys; Power.Clock = oldClock; Power.LastInput = oldInput; Power.LastKey = oldKey; Power.Pointer = oldPointer;
                Power.TurnOff = oldOff; Power.Suspend = oldSuspend; Power.SetState = oldState; Power.Listen = oldListen;
            }
        }

        private static string Go(PointerMap m, int fromX, int fromY, int x, int y)
        {
            int toX, toY;
            return m.Cross(fromX, fromY, x, y, out toX, out toY) ? toX + "," + toY : "-";
        }

        private static string Room(Native.RECT screen, Native.RECT work, Native.RECT bar)
        {
            Native.RECT r;
            return TaskbarSpace.Missing(screen, work, bar, out r) ? Corners(r) : "-";
        }

        private static void KeyCountTests()
        {
            for (int vk = 1; vk < 256; vk++)
            {
                string n = KeyCounts.NameOf(vk);
                if (n.Contains(",") || vk < 255 && KeyCounts.CodeOf(n) != vk) True(false, "key " + vk + " can't be read back from its name, " + n);
            }
            Eq("Comma, Left Shift, E, Space", string.Join(", ", new[] { KeyCounts.NameOf(0xBC), KeyCounts.NameOf(VK.LShift), KeyCounts.NameOf('E'), KeyCounts.NameOf(0x20) }), "names");

            Config on = Config.Parse("[settings]\ndaily_stats = on\n"), each = Config.Parse("[settings]\ndaily_stats = keys\n[keys]\nCaps+U = stats\nCaps+Shift+U = stats keys\nCaps+Y = stats all\n");
            True(on.CountStats && !on.CountKeys && each.CountStats && each.CountKeys, "each key only if asked for");
            Config plain = Config.Parse("[settings]\ncapslock = off\n");
            True(!new Config().CountStats && !new Config().CountKeys && !plain.CountStats && !plain.CountKeys, "without the setting, nothing is counted");
            True(each.Errors.Count == 1 && each.Bindings.Count == 2, "stats and stats keys");

            string keptStats = DailyStats.PathName, kept = KeyCounts.PathName, dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "shk-keys-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            DateTime day = DateTime.Today;
            Func<int, string> d = delegate(int n) { return day.AddDays(n).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); };
            Action<string> type = delegate(string s) { foreach (char ch in s) DailyStats.KeyPressed(ch == ',' ? 0xBC : ch); };
            try
            {
                DailyStats.PathName = System.IO.Path.Combine(dir, "days.csv");
                string file = KeyCounts.PathName = System.IO.Path.Combine(dir, "keys.csv");
                DailyStats.Apply(on);
                type("ABC");
                DailyStats.Save(day);
                True(!System.IO.File.Exists(file), "with on: which keys isn't kept");

                DailyStats.Apply(each);
                type("BANANA,");
                DailyStats.Save(day);
                string first = System.IO.File.ReadAllText(file);
                Eq("key,on " + d(0) + ",since " + d(0) + "\r\nA,3,3\r\nN,2,2\r\nB,1,1\r\nComma,1,1\r\n", first, "a count for each key");
                DailyStats.Apply(on);
                DailyStats.Apply(each);
                type("NAABAN,");
                DailyStats.Save(day);
                Eq(first.Replace("A,3,3", "A,6,6").Replace("N,2,2", "N,4,4").Replace("B,1,1\r\nComma,1,1", "B,2,2\r\nComma,2,2"), System.IO.File.ReadAllText(file), "adds up; the order of typing makes no difference");
                True(System.IO.File.ReadAllText(DailyStats.PathName).EndsWith(d(0) + ",0.0,17,0,0\r\n"), "and all keys together, as before");

                DailyStats.Save(day.AddDays(1));
                type("N");
                DailyStats.Save(day.AddDays(1));
                Eq("key,on " + d(1) + ",since " + d(0) + "\r\nA,0,6\r\nN,1,5\r\nB,0,2\r\nComma,0,2\r\n", System.IO.File.ReadAllText(file), "a new day");
                InfoList t = KeyCounts.Table();
                Eq("All keys=1 today,  15 total; Most pressed=; A=0 today,  6 total; N=1 today,  5 total; B=0 today,  2 total; Comma  ,=0 today,  2 total", string.Join("; ", t.Rows.ConvertAll(delegate(InfoRow r) { return r.Text + "=" + r.Keys; }).ToArray()), "what it shows");

                for (int vk = 0x30; vk < 0x70; vk++) DailyStats.KeyPressed(vk);
                DailyStats.Save(day.AddDays(1));
                t = KeyCounts.Table();
                True(t.Rows.Count == 43 && t.Rows[42].Keys == null && t.Rows[42].Text.EndsWith(" more in key-counts.csv"), "the 40 most pressed");

                // An old file, in use at the start.
                DailyStats.Apply(new Config());
                System.IO.File.WriteAllText(file, "key,on " + d(-3) + ",since " + d(-9) + "\r\nSpace,50,900\r\nnonsense\r\n");
                using (new System.IO.FileStream(file, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.None))
                {
                    DailyStats.Apply(each);
                    type("  ");
                    DailyStats.Save(day);
                }
                DailyStats.Save(day);
                Eq("key,on " + d(0) + ",since " + d(-9) + "\r\nSpace,2,902\r\n", System.IO.File.ReadAllText(file), "goes on from an older day, nothing lost");
            }
            finally
            {
                DailyStats.Apply(new Config());
                DailyStats.PathName = keptStats;
                KeyCounts.PathName = kept;
                System.IO.Directory.Delete(dir, true);
            }
        }

        private static void StatsTests()
        {
            // The way, in micrometres: 1 mm = 4 pixels on the first monitor, 2 on the second.
            PointerMeter m = new PointerMeter(new[] { PointerMap.Make("Monitor 1", Rect(0, 0, 2000, 1000), 500, 250, 1, 0), PointerMap.Make("Monitor 2", Rect(2000, 0, 3000, 500), 500, 250, 1, 0) });
            Eq(100000L, m.Step(100, 100, 500, 100), "400 pixels = 100 mm");
            Eq(50000L, m.Step(100, 100, 220, 260), "slanting");
            Eq(100000L, m.Step(2100, 100, 2300, 100), "the other monitor has larger pixels");
            Eq(0L, m.Step(2001, 100, 1990, 100), "onto another monitor: not counted");
            Eq(250L, m.Step(1, 500, -400, 500), "to the edge, not beyond");
            Eq(0L, m.Step(0, 500, -400, 500), "pushing against it");
            Eq(0L, m.Step(-50, -50, 10, 10), "from nowhere");

            Eq("0.0 m", DailyStats.Distance(0), "nothing yet");
            Eq((214.0).ToString("0") + " m", DailyStats.Distance(214.4), "metres");
            Eq((1.5).ToString("N2") + " km", DailyStats.Distance(1500), "kilometres");

            Config c = Config.Parse("[settings]\ndaily_stats = on\n[keys]\nCaps+U = stats\n");
            True(c.CountStats && c.Errors.Count == 0 && !new Config().CountStats, "a setting, off by default");
            Eq(1, Config.Parse("[settings]\ndaily_stats = maybe\n").Errors.Count, "a wrong value is reported");

            string kept = DailyStats.PathName, file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "shk-stats-" + Guid.NewGuid().ToString("N") + ".csv");
            const string Head = "date,pointer_metres,key_presses,breaks_taken,breaks_skipped\r\n";
            DateTime day = DateTime.Today;
            Func<int, string> d = delegate(int n) { return day.AddDays(n).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); };
            try
            {
                DailyStats.PathName = file;
                DailyStats.KeyPressed('A');
                DailyStats.Apply(c);
                DailyStats.Save(day);
                True(!System.IO.File.Exists(file), "off: nothing was counted, and nothing is written");

                System.IO.File.WriteAllText(file, Head + d(-30) + ",1000.0,10,1,0\r\nmy own remark\r\n" + d(-1) + ",20.5,2,0,1\r\n" + d(0) + ",5.0,7,1,0\r\n");
                DailyStats.Apply(new Config());
                DailyStats.Apply(c);
                DailyStats.Moved(2500000);
                for (int i = 0; i < 3; i++) DailyStats.KeyPressed('A');
                DailyStats.Break(true);
                DailyStats.Break(false);
                DailyStats.Save(day.AddHours(1));
                string before = Head + d(-30) + ",1000.0,10,1,0\r\nmy own remark\r\n" + d(-1) + ",20.5,2,0,1\r\n";
                Eq(before + d(0) + ",7.5,10,2,1\r\n", System.IO.File.ReadAllText(file), "added to what today had, the rest as it was");
                True(!System.IO.File.Exists(file + ".new"), "nothing left behind");

                string shown = string.Join("; ", DailyStats.Table(day.AddHours(2)).Rows.ConvertAll(delegate(InfoRow r) { return r.Text + (r.Keys == null ? "" : "=" + r.Keys); }).ToArray());
                Eq("Pointer travelled=" + (7.5).ToString("0.0") + " m; Keys pressed=10; Eye breaks=2 taken, 1 skipped; The last 7 days; " + day.AddDays(-1).ToString("ddd d MMM") + "=" + DailyStats.Distance(20.5)
                    + ", 2 keys, 0 breaks; Since " + day.AddDays(-30).ToString("d MMM yyyy") + "; Pointer travelled=" + (1.028).ToString("N2") + " km; Keys pressed=22; Eye breaks=3 taken, 2 skipped", shown, "what it shows");

                DailyStats.KeyPressed('A');
                DailyStats.Save(day.AddDays(1).AddSeconds(1));
                Eq(before + d(0) + ",7.5,11,2,1\r\n", System.IO.File.ReadAllText(file), "after midnight: yesterday is complete");
                DailyStats.KeyPressed('A');
                DailyStats.Save(day.AddDays(1).AddHours(1));
                Eq(before + d(0) + ",7.5,11,2,1\r\n" + d(1) + ",0.0,1,0,0\r\n", System.IO.File.ReadAllText(file), "a new day");
                DailyStats.Save(day);
                DailyStats.KeyPressed('A');
                DailyStats.Save(day);
                Eq(before + d(1) + ",0.0,1,0,0\r\n" + d(0) + ",7.5,12,2,1\r\n", System.IO.File.ReadAllText(file), "clock set back: goes on with that day");

                using (new System.IO.FileStream(file, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.None))
                {
                    DailyStats.Apply(new Config());
                    DailyStats.Apply(c);
                    DailyStats.KeyPressed('A');
                    DailyStats.Save(day);
                }
                DailyStats.Save(day);
                True(System.IO.File.ReadAllText(file).EndsWith(d(0) + ",7.5,13,2,1\r\n"), "the file was in use when it started: nothing lost");
            }
            finally
            {
                DailyStats.Apply(new Config());
                DailyStats.PathName = kept;
                System.IO.File.Delete(file);
            }
        }

        private static void NoteTests()
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            Eq(System.IO.Path.Combine(docs, "Quick notes.txt"), Notes.PathOf(""), "the usual file");
            Eq(System.IO.Path.Combine(docs, "My ideas.txt"), Notes.PathOf(" \"My ideas\" "), "a name");
            Eq("C:\\N\\a.md", Notes.PathOf("\"C:\\N\\a.md\""), "a full path");
            True(Notes.PathOf("a|b") == null && Notes.PathOf("a*") == null && Notes.PathOf("C:\\N\\") == null, "not a file");
            Config c = Config.Parse("[keys]\nCaps+N = note ; Add\nCaps+Shift+N = note open ; Open\nCaps+Y = note opening hours\nCaps+U = note OPEN Ideas\nCaps+E = note a?b\n");
            Eq("False Quick notes.txt, True Quick notes.txt, False opening hours.txt, True Ideas.txt", string.Join(", ", c.Bindings.ConvertAll(delegate(Binding b)
            {
                KeyValuePair<bool, string> n = (KeyValuePair<bool, string>)b.Data;
                return n.Key + " " + System.IO.Path.GetFileName(n.Value);
            }).ToArray()), "add and open");
            Eq(1, c.Errors.Count, "a wrong name is reported");

            IntPtr w = new IntPtr(7);
            True(ClipTools.JustCopied(w, w, int.MaxValue - 10, int.MinValue + 50000), "copied in this window just now (the clock wraps round)");
            True(!ClipTools.JustCopied(w, w, 1000, 61001), "too long ago");
            True(!ClipTools.JustCopied(w, new IntPtr(8), 1000, 1001) && !ClipTools.JustCopied(IntPtr.Zero, IntPtr.Zero, 0, 1), "copied in another window");

            Eq("  a\r\n\r\nb", Notes.Clean("\n \r\n  a\n\rb  \r\n\r\n"), "tidied");
            Eq("one two", Notes.Preview("one\r\ntwo"), "the message, on one line");
            True(Notes.Preview(new string('x', 200)).Length == 61, "and not too long");

            DateTime t = new DateTime(2026, 12, 9, 7, 5, 0);
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "shk-notes-" + Guid.NewGuid().ToString("N")), file = System.IO.Path.Combine(dir, "sub", "n.txt");
            try
            {
                Notes.Add(file, "\u20b9 one", t);
                Notes.Add(file, "two\r\nlines", t.AddHours(12));
                Eq("09 Dec 2026, 07:05\r\n\u20b9 one\r\n\r\n09 Dec 2026, 19:05\r\ntwo\r\nlines\r\n", System.IO.File.ReadAllText(file), "two notes, in a new folder");
                System.IO.File.WriteAllText(file, "mine, no line end", new System.Text.UnicodeEncoding(false, true));
                Notes.Add(file, "\u20b9", t);
                byte[] bytes = System.IO.File.ReadAllBytes(file);
                Eq("\uFEFFmine, no line end\r\n\r\n09 Dec 2026, 07:05\r\n\u20b9\r\n", System.Text.Encoding.Unicode.GetString(bytes), "a file in another encoding keeps it");
                System.IO.File.WriteAllText(file, "x\n", new System.Text.UTF8Encoding(true));
                Notes.Add(file, "y", t);
                Eq("x\n\r\n09 Dec 2026, 07:05\r\ny\r\n", System.IO.File.ReadAllText(file), "UTF-8 with a mark");
                bool refused = false;
                using (new System.IO.FileStream(file, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.None))
                {
                    try { Notes.Add(file, "z", t); }
                    catch (System.IO.IOException) { refused = true; }
                }
                True(refused && System.IO.File.ReadAllText(file).EndsWith("y\r\n"), "in use by another program: an error, and nothing lost");
            }
            finally
            {
                if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            }
        }

        private static void RuleHereTests()
        {
            // The words for a place.
            Native.RECT wide = Rect(0, 0, 3840, 2088), tall = Rect(3840, 0, 4920, 1872);
            Eq("half 2", SnapSlot.Describe(Rect(1920, 0, 3840, 2088), wide), "right half");
            Eq("half 2", SnapSlot.Describe(Rect(3840, 936, 4910, 1860), tall), "lower half, a few pixels short");
            Eq("two_thirds 1", SnapSlot.Describe(Rect(0, 0, 2560, 2088), wide), "two thirds");
            Eq("quarter 4", SnapSlot.Describe(Rect(1920, 1044, 3840, 2088), wide), "a corner");
            Eq("10 20.1 33.3 50", SnapSlot.Describe(Rect(384, 420, 1664, 1464), wide), "in percent");
            Eq("0 90 50 10", SnapSlot.Describe(Rect(-300, 1880, 1920, 2400), wide), "partly outside");
            Eq("95 0 5 5", SnapSlot.Describe(Rect(3830, 0, 3860, 20), wide), "hardly on it");
            Native.RECT was = Rect(4001, 333, 4777, 1207), r = SnapSlot.Parse(SnapSlot.Describe(was, tall)).In(tall);
            True(Math.Abs(r.Left - was.Left) <= 2 && Math.Abs(r.Top - was.Top) <= 2 && Math.Abs(r.Right - was.Right) <= 2 && Math.Abs(r.Bottom - was.Bottom) <= 2, "back within 2 pixels: " + Corners(r));
            True(SnapSlot.Parse("12.5 0 87.5 100") != null && SnapSlot.Parse("half 1.5") == null && SnapSlot.Parse("50 0 50.5 100") == null, "decimals only where they make sense");

            // The line in keys.ini.
            string ini = "[app_rules]\r\n; brave = a comment\r\nBrave.exe   = monitor 1 half 1   ; Left half\r\nword = monitor 2\r\n\r\n[pointer]\r\nword = x\r\n";
            Eq(ini.Replace("= monitor 1 half 1   ; Left half", "= monitor 2 full"), IniWriter.UpdateRule(ini, "brave", "monitor 2 full"), "changed, without its old comment");
            Eq(ini.Replace("word = monitor 2\r\n", ""), IniWriter.UpdateRule(ini, "word", null), "removed, only in its own section");
            Eq(ini.Replace("word = monitor 2\r\n", "word = monitor 2\r\nab player        = monitor 1 centre\r\n"), IniWriter.UpdateRule(ini, "ab player", "monitor 1 centre"), "added");
            Eq(ini, IniWriter.UpdateRule(ini, "nothing", null), "nothing to remove");
            Eq("a = b\n\n[app_rules]\nx                = monitor 1 full\n", IniWriter.UpdateRule("a = b\n", "x", "monitor 1 full"), "no section yet");

            // Pressing it, again, and later.
            string path = System.IO.Path.GetTempFileName();
            try
            {
                const string Start = "[app_rules]\nword = monitor 2 full ; Word\n";
                System.IO.File.WriteAllText(path, Start);
                RuleHost h = new RuleHost(path);
                Action<string, string, int> press = delegate(string app, string place, int now) { RuleHere.Set(h, app, place, "K", path, now); };
                int t = int.MaxValue - 5000; // the clock wraps round
                press("mail", "monitor 1 half 1", t);
                Eq("word=monitor 2 full, mail=monitor 1 half 1", h.Rules(), "a new rule");
                press("mail", "monitor 1 half 1", unchecked(t + 9000));
                Eq("word=monitor 2 full", h.Rules(), "again: undone");
                press("word", "monitor 1 third 2", unchecked(t + 20000));
                Eq("word=monitor 1 third 2", h.Rules(), "changed");
                press("word", "monitor 1 third 2", unchecked(t + 21000));
                Eq("word=monitor 2 full", h.Rules(), "undone: the one it had before");
                int reloads = h.Reloads;
                press("word", "monitor 2 full", unchecked(t + 22000));
                Eq("word=monitor 2 full", h.Rules(), "in its place already: only says so");
                Eq(reloads, h.Reloads, "and changes nothing");
                press("word", "monitor 2 full", unchecked(t + 40000));
                Eq("word=monitor 2 full", h.Rules(), "much later: asks again");
                press("mail", "monitor 1 full", unchecked(t + 41000));
                press("word", "monitor 2 full", unchecked(t + 42000));
                Eq("word=monitor 2 full, mail=monitor 1 full", h.Rules(), "another app in between: not undone");
                press("word", "monitor 2 full", unchecked(t + 43000));
                Eq("mail=monitor 1 full", h.Rules(), "twice in a row: removed");
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        private sealed class RuleHost : IHost
        {
            private readonly string path;
            private Config config;
            public int Reloads;
            public RuleHost(string path) { this.path = path; config = Config.Load(path); }
            public string Rules() { return string.Join(", ", config.AppRules.ConvertAll(delegate(AppRule r) { return r.App + "=" + r.Text; }).ToArray()); }
            public void Post(Action work) { }
            public void Ui(Action work) { }
            public void TogglePause() { }
            public void Reload() { Reloads++; config = Config.Load(path); }
            public void KeepAwake(int minutes) { }
            public void ShowPopup(System.Windows.Forms.ContextMenuStrip menu) { }
            public void ShowInfoList(string name) { }
            public Config Settings { get { return config; } }
            public void ToggleEyeBreaks() { }
        }

        private sealed class SceneHost : IHost
        {
            public Config C;
            public string Did = "";
            public void Post(Action work) { work(); }
            public void Ui(Action work) { throw new InvalidOperationException("a scene doesn't queue"); }
            public void TogglePause() { throw new InvalidOperationException("broken step"); }
            public void Reload() { }
            public void KeepAwake(int minutes) { Did += "awake " + minutes + (Scenes.Running ? "" : " alone") + "; "; }
            public void ShowPopup(System.Windows.Forms.ContextMenuStrip menu) { }
            public void ShowInfoList(string name) { Did += "list " + name + "; "; }
            public Config Settings { get { return C; } }
            public void ToggleEyeBreaks() { Did += "breaks; "; }
        }

        private static string Steps(string lines, int errors)
        {
            Config c = Config.Parse("[scene: X]\n" + lines);
            Eq(errors, c.Errors.Count, "problems in: " + lines.Replace("\n", " / "));
            return string.Join(", ", c.Scenes[0].Steps.ConvertAll(delegate(Binding b)
            {
                int[] n = b.Data as int[];
                return b.Action + "=" + (n != null ? string.Join(" ", Array.ConvertAll(n, delegate(int i) { return i.ToString(); })) : b.Data ?? "null");
            }).ToArray());
        }

        private static void SceneTests()
        {
            Config c = Config.Parse("[keys]\nCaps+F5 = scene work ; Work\nCaps+F6 = scene Nowhere\n[scene: Work]\n; a comment\nlayout open My  Work ; open too\nkeep_awake off\n[scene: WORK]\nsleep\n[scene: ]\n[scene: Empty]\n[app_rules]\n");
            Eq("line 3: scene: there is no [scene: Nowhere] section|line 8: there is already a scene called 'WORK'|line 10: a scene needs a name: [scene: Work]|line 11: the scene 'Empty' does nothing: put an action on each line below it", string.Join("|", c.Errors.ToArray()), "problems are reported");
            Eq(1, c.Bindings.Count, "the shortcut, whatever the capitals");
            Eq("open my work", c.FindScene("wOrK").Steps[0].Data.ToString(), "a step with its arguments");

            Eq("brightness=60 0 0 0 1, brightness=0 0 0 0 2, brightness=0 1 0 -1 2, brightness=30 0 1 0 0, brightness=null", Steps("brightness 60% monitor 1\nbrightness 0% Monitor 2\nbrightness - monitor 2\nbrightness 30 all\nbrightness auto\n", 0), "brightness of one monitor");
            Eq("dim_other=True, dim_other=False, dim_other=null", Steps("dim_other on\ndim_other OFF\ndim_other\n", 0), "dimming");
            Eq("keep_awake=-1, keep_awake=180, keep_awake=0", Steps("keep_awake off\nkeep_awake 180\nkeep_awake\n", 0), "keep awake");
            Eq("eye_break=0, eye_break=180, eye_break=-1, eye_break=True, eye_break=False", Steps("eye_break pause\neye_break pause 180\neye_break resume\neye_break toggle\neye_break\n", 0), "eye breaks");
            Eq("sleep=null", Steps("sleep\nbrightness 50 monitor\nbrightness 50 monitor 0\nbrightness 50 all monitor 1\ndim_other maybe\neye_break pause 0\neye_break pause x\nkeep_awake -5\nnonsense\nscene X\nreload\nremap Left\nmouse_key left\n", 12), "lines that can't work");

            // Running one: every step at once and in order, also after one that fails.
            SceneHost h = new SceneHost();
            h.C = Config.Parse("[scene: Test]\nkeep_awake 180\npause\nbrightness 35% monitor 1\nshow_list A\nkeep_awake off\nbrightness 10% monitor 9\n[list: A]\nx = y\n");
            Action<Display, int, Action<bool>> oldSend = DisplayActions.Send;
            DisplayScheduler real = DisplayScheduler.Current;
            DisplayScheduler.Current = null;
            DisplayActions.Send = delegate(Display d, int pct, Action<bool> done) { h.Did += d.Name + " " + pct + "%; "; };
            try
            {
                Scenes.Run(h, "test", "Caps+F5");
                Eq("awake 180; Monitor 1 35%; list A; awake -1; ", h.Did, "all steps");
                True(!Scenes.Running && !Scenes.Collect("x"), "over: messages show as always");
                h.Did = "";
                Scenes.Run(h, "unknown", "Caps+F5");
                Eq("", h.Did, "no such scene");
            }
            finally
            {
                DisplayActions.Send = oldSend;
                DisplayScheduler.Current = real;
            }
        }

        private static void TaskbarTests()
        {
            Native.RECT one = Rect(0, 0, 3840, 2160), two = Rect(3840, 0, 4920, 1920);
            Eq("0,0 3840,2088", Room(one, one, Rect(0, 2088, 3840, 2160)), "at the bottom");
            Eq("3840,0 4920,1872", Room(two, two, Rect(3840, 1872, 4920, 1920)), "of the second monitor");
            Eq("-", Room(two, two, Rect(0, 2088, 3840, 2160)), "the other monitor's taskbar");
            Eq("0,72 3840,2160", Room(one, one, Rect(0, 0, 3840, 72)), "at the top");
            Eq("90,0 3840,2160", Room(one, one, Rect(0, 0, 90, 2160)), "on the left");
            Eq("0,0 3750,2160", Room(one, one, Rect(3750, 0, 3840, 2160)), "on the right");
            Eq("-", Room(one, Rect(0, 0, 3840, 2088), Rect(0, 2088, 3840, 2160)), "it has its room");
            Eq("-", Room(one, Rect(0, 0, 3840, 2100), Rect(0, 2088, 3840, 2160)), "some room: someone chose that");
            Eq("100,0 3840,2088", Room(one, Rect(100, 0, 3840, 2160), Rect(0, 2088, 3840, 2160)), "room for another bar stays");
            Eq("-", Room(one, one, Rect(0, 2158, 3840, 2230)), "hidden below the edge");
            Eq("-", Room(one, one, Rect(0, 2156, 3840, 2160)), "only a thin line");
            Eq("-", Room(one, one, Rect(900, 2088, 2900, 2160)), "a dock that isn't the full width");
            Eq("-", Room(one, one, Rect(0, 1000, 3840, 2160)), "far too high");
            Config c = Config.Parse("[display]\ntaskbar_space = on\n");
            True(c.TaskbarSpace && c.Errors.Count == 0, "the setting");
            Eq(1, Config.Parse("[display]\ntaskbar_space = maybe\n").Errors.Count, "neither on nor off");
            True(!Config.Parse("").TaskbarSpace, "off by default");
        }

        // One letter per second. m: the pointer moved and the hook was told. !: moved, not told. a: the same,
        // over an admin window. c: told, but not moved (a click). Dot: nothing.
        private static string Watch(HookWatch w, string seconds, ref int now, ref int calls, ref int x)
        {
            string news = "";
            foreach (char s in seconds)
            {
                now = unchecked(now + 1005);    // timers are always a little late
                if (s == 'm' || s == '!' || s == 'a') x += 5;
                if (s == 'm' || s == 'c') calls += 20;
                HookNews n = w.Look(calls, x, 100, now, delegate { return s == 'a'; });
                news += n == HookNews.Lost ? 'L' : n == HookNews.Back ? 'B' : '-';
            }
            return news;
        }

        private static void HookWatchTests()
        {
            int now = int.MaxValue - 4000, calls = 0, x = 500;     // the clock wraps round on the way
            HookWatch w = new HookWatch();
            Eq("----------", Watch(w, ".mm..c.m..", ref now, ref calls, ref x), "all is well");
            Eq("-----", Watch(w, "!.!.m", ref now, ref calls, ref x), "a program put the pointer somewhere, twice");
            Eq("------", Watch(w, "!!m!!c", ref now, ref calls, ref x), "the count starts over");
            Eq("----------", Watch(w, "aaaaaaaaaa", ref now, ref calls, ref x), "Windows hides the mouse over admin windows");
            Eq("----L", Watch(w, "!..!!", ref now, ref calls, ref x), "moved in three looks without a word: lost");
            Eq("-B--", Watch(w, ".mmm", ref now, ref calls, ref x), "connected again, said once");

            w = new HookWatch();
            Eq("---L", Watch(w, ".!!!", ref now, ref calls, ref x), "lost");
            Eq("---------L", Watch(w, "!!!!!!!!!!", ref now, ref calls, ref x), "it didn't help: tried again after 10 s");
            Eq("-------------------L", Watch(w, new string('!', 20), ref now, ref calls, ref x), "then after 20 s");
            string hour = Watch(w, new string('!', 3600), ref now, ref calls, ref x);
            Eq(9, hour.Split('L').Length - 1, "then less and less often, at least every 10 minutes");
            Eq("B", Watch(w, "m", ref now, ref calls, ref x), "and it's noticed when it works");
            Watch(w, new string('m', 700), ref now, ref calls, ref x);
            Eq("--L", Watch(w, "!!!", ref now, ref calls, ref x), "lost another time, much later: at once");
            Eq("---------L", Watch(w, "m!!!!!!!!!", ref now, ref calls, ref x).Replace('B', '-'), "and soon after that, again after 10 s");
        }

        private static void CrossingTests()
        {
            int stopX, stopY;
            // A wide 27" monitor at 4K, and beside it the same size, upright, at 1080 x 1920.
            PointerMap.Screen wide = PointerMap.Make("Monitor 1", Rect(0, 0, 3840, 2160), 600, 340, 1.5f, 0);
            Func<double, PointerMap> pair = delegate(double level) { return new PointerMap(new[] { wide, PointerMap.Make("Monitor 2", Rect(3840, 0, 4920, 1920), 600, 340, 1, level) }); };
            PointerMap m = pair(0);
            Eq("Monitor 1 604 x 340 mm, level 0; Monitor 2 338 x 600 mm, level 0", m.ToString(), "sizes; the upright one is turned");
            Eq("3840,960", Go(m, 3839, 1080, 3840, 1080), "middle to middle");
            Eq("3839,1080", Go(m, 3840, 960, 3839, 960), "and back");
            Eq("3840,416", Go(m, 3839, 0, 3840, 0), "Monitor 1's top is 130 mm below Monitor 2's");
            Eq("3845,1503", Go(m, 3839, 2159, 3845, 2159), "the bottom strip leads somewhere now");
            Eq("3839,0", Go(m, 3840, 100, 3839, 100), "above Monitor 1: to its top");
            Eq("3839,2159", Go(m, 3840, 1900, 3839, 1900), "below it: to its bottom");
            Eq("3851,971", Go(m, 3830, 1070, 3851, 1091), "a slanted movement goes on");
            Eq("3840,1503", Go(m, 3800, 2150, 3840, 2300), "past the bottom corner");
            Eq("-", Go(m, 100, 100, 3839, 50), "stays on the monitor");
            Eq("-", Go(m, 0, 100, -5, 100), "nothing on the left");
            Eq("-", Go(m, 100, 5, 100, -5), "nothing above");
            Eq("-", Go(m, 9000, 100, 9001, 100), "pointer on no monitor");
            Eq("4919,960", Go(m, 3839, 1080, 99999, 1080), "a very fast movement stays on the screen");
            True(!m.SameScreen(100, 100) && m.SameScreen(4000, 100), "knows which monitor it's on");

            // Every pixel of the edge crosses, and comes back to where it was (Monitor 2's pixels are twice the size).
            int worst = 0;
            for (int y = 0; y < 2160; y++)
            {
                int toX, toY, backX, backY;
                if (!m.Cross(3839, y, 3840, y, out toX, out toY) || !m.Cross(toX, toY, 3839, toY, out backX, out backY)) { worst = 9999; break; }
                worst = Math.Max(worst, Math.Abs(backY - y));
            }
            True(worst <= 1, "there and back along the whole edge, off by " + worst);

            Eq("3840,1120", Go(pair(50), 3839, 1080, 3840, 1080), "Monitor 2 stands 50 mm higher: further down on it");
            Eq("3840,800", Go(pair(-50), 3839, 1080, 3840, 1080), "50 mm lower: further up");

            // The line-up tool's sums, there and back.
            foreach (double level in new[] { 0, 35.5, -80 })
            {
                PointerMap p = pair(level);
                Eq(level, p.LevelOf(0, 1080, 1, p.LevelWith(0, 1080, 1)), "level " + level, 0.2);
            }

            // Monitors above each other are left to Windows; two beside one: the one at that height.
            PointerMap.Screen a = PointerMap.Make("Monitor 1", Rect(0, 0, 1000, 1000), 300, 300, 1, 0), below = PointerMap.Make("Monitor 2", Rect(0, 1000, 1000, 2000), 300, 300, 1, 0);
            PointerMap stack = new PointerMap(new[] { a, below });
            True(!stack.Useful && m.Useful, "useful only side by side");
            Eq("-", Go(stack, 500, 999, 500, 1003), "down: left to Windows");
            PointerMap three = new PointerMap(new[] { a, PointerMap.Make("Monitor 2", Rect(1000, 0, 2000, 500), 300, 150, 1, 75), PointerMap.Make("Monitor 3", Rect(1000, 500, 2000, 1000), 300, 150, 1, -75) });
            Eq("1000,100 1000,900", Go(three, 999, 100, 1000, 100) + " " + Go(three, 999, 900, 1000, 900), "two on the right");
            Eq("-", Go(three, 1500, 499, 1500, 505), "between those two: left to Windows");
            PointerMap.Screen unknown = PointerMap.Make("Monitor 1", Rect(0, 0, 1920, 1080), 0, 0, 1, 0);
            True(Math.Abs(unknown.Tall - 285.75) < 0.01, "size unknown: from its scaling");

            // Sticky edge.
            StickyEdge s = new StickyEdge(150);
            Func<int, int, string> push = delegate(int by, int at) { return s.Push(by, at) ? "x" : "-"; };
            Eq("--x-", push(60, 1000) + push(60, 1010) + push(60, 1020) + push(60, 1030), "150 px further crosses; the next time it holds again");
            Eq("--", push(80, 1040) + push(80, 1500), "a pause starts again");
            Eq("--x", push(-80, 1510) + push(80, 1520) + push(80, 1530), "the other way starts again");
            Eq("x", push(-400, 3000), "a quick, long movement isn't stopped");
            s.Push(100, int.MaxValue - 5);
            True(s.Push(100, int.MinValue + 5), "while the clock wraps round");
            m.Cross(3839, 500, 3850, 510, out stopX, out stopY);
            Eq(11, m.Beyond(3850), "how far beyond on the right");
            m.Stop(3850, 510, out stopX, out stopY);
            Eq("3839,510", stopX + "," + stopY, "stopped at the edge, moving along it");
            True(m.SameScreen(3839, 510), "still on Monitor 1");
            m.Cross(3840, 5, 3830, -20, out stopX, out stopY);
            Eq(-10, m.Beyond(3830), "and on the left");
            m.Stop(3830, -20, out stopX, out stopY);
            Eq("3840,0", stopX + "," + stopY, "stopped in the corner");

            // The size in the monitor's own data.
            byte[] edid = new byte[128];
            int w, h;
            Displays.EdidSize(edid, out w, out h);
            Eq("0 0", w + " " + h, "no size");
            edid[21] = 60; edid[22] = 34; edid[66] = 85; edid[67] = 80; edid[68] = 0x21;
            Displays.EdidSize(edid, out w, out h);
            Eq("597 336", w + " " + h, "in millimetres");
            edid[66] = 160; edid[67] = 90; edid[68] = 0;
            Displays.EdidSize(edid, out w, out h);
            Eq("600 340", w + " " + h, "nonsense there: the centimetres");
            Displays.EdidSize(null, out w, out h);
            Eq("0 0", w + " " + h, "no data");

            // Settings.
            Config c = Config.Parse("[pointer]\nsmooth_crossing = on ; yes\nMonitor 2 = -35.5 mm\nmonitor 3 = 12\n");
            True(c.Errors.Count == 0 && c.SmoothCrossing && c.PointerLevels["Monitor 2"] == -35.5 && c.PointerLevels["Monitor 3"] == 12, "[pointer] is read");
            True(!new Config().SmoothCrossing, "off by default");
            Eq("150 0 80 0", string.Join(" ", Array.ConvertAll(new[] { "on", "off", "80", "5" }, delegate(string v) { return Config.Parse("[pointer]\nsticky_edge = " + v + "\n").StickyEdge.ToString(); })), "sticky_edge");
            Eq(1, Config.Parse("[pointer]\nsticky_edge = 5\n").Errors.Count, "too small a push is reported");
            Eq(4, Config.Parse("[pointer]\nsmooth_crossing = maybe\nMonitor 2 = high\nMonitor 2 = 5000 mm\nspeed = 3\n").Errors.Count, "mistakes are reported");
        }

        private static void Eq(double expected, double actual, string what, double tolerance)
        {
            True(Math.Abs(expected - actual) <= tolerance, what + ": " + actual);
        }

        private static LayoutWindow Win(string app, long handle, uint pid, string title)
        {
            LayoutWindow w = new LayoutWindow();
            w.App = app; w.Handle = handle; w.Pid = pid; w.Title = title; w.Monitor = 1;
            return w;
        }

        private static string Matched(List<LayoutWindow> saved, params LayoutWindow[] open)
        {
            return string.Join(" ", Array.ConvertAll(WindowLayouts.Match(saved, new List<LayoutWindow>(open)), delegate(int i) { return i.ToString(); }));
        }

        private static string Kept(string app, string commandLine)
        {
            string a;
            return (AppStart.Keep(app, commandLine, out a) ? "yes " : "no ") + a;
        }

        private static void LayoutTests()
        {
            // The shortcuts.
            Config c = Config.Parse("[keys]\nCaps+F1 = layout 1 ; Put back\nCaps+Shift+F1 = layout save 1 ; Save\nCaps+F2 = layout  My  Work\n");
            Eq(0, c.Errors.Count, "layout lines");
            Eq("1 save 1 my work", string.Join(" ", c.Bindings.ConvertAll(delegate(Binding b) { return b.Data.ToString(); }).ToArray()), "put back, save, a name");
            foreach (string bad in new[] { "", "save", "open", "a]b" })
                Eq(1, Config.Parse("[keys]\nCaps+F1 = layout " + bad + "\n").Errors.Count, "reported: layout " + bad);

            // Which open window is which.
            List<LayoutWindow> saved = new List<LayoutWindow> { Win("word", 1, 10, "a"), Win("word", 2, 10, "b"), Win("mail", 3, 11, "m") };
            Eq("1 0 2", Matched(saved, Win("word", 2, 10, "a"), Win("word", 1, 10, "b"), Win("mail", 3, 11, "x")), "still open: the very same ones, whatever their titles");
            Eq("1 0 -1", Matched(saved, Win("word", 7, 20, "b"), Win("word", 8, 20, "a")), "restarted: by title; one app closed");
            Eq("1 0 -1", Matched(saved, Win("word", 7, 20, "b"), Win("word", 8, 20, "new")), "one title changed: it gets the window that's left");
            Eq("0 -1 -1", Matched(saved, Win("word", 7, 20, "new")), "fewer windows than saved");
            Eq("0 1 -1", Matched(saved, Win("word", 7, 20, "x"), Win("word", 8, 20, "y"), Win("word", 9, 20, "z")), "more windows than saved");
            Eq("-1 -1 -1", Matched(saved, Win("other", 1, 10, "a")), "a reused window handle of another app");
            Eq("-1 -1 -1", Matched(saved), "nothing open");

            // The file: written and read back.
            LayoutWindow half = Win("notepad", 123456789012, 42, "0a1b");
            half.At = Rect(-7, 0, 1920, 2088); half.Width = 3840; half.Height = 2088; half.Slot = "half 1"; half.Active = true;
            half.Start = "C:\\100%; odd\\%3B\\note pad.exe"; half.Arguments = "--app-id=x;y";
            LayoutWindow max = Win("some app 2", 5, 6, "ff"); max.Maximized = true; max.Monitor = 2;
            LayoutWindow min = Win("mail", 7, 8, "ee"); min.Minimized = true; min.Fixed = true; min.Start = "shell:AppsFolder\\Mail_1!App";
            Dictionary<string, List<LayoutWindow>> all = new Dictionary<string, List<LayoutWindow>>();
            all["1"] = new List<LayoutWindow> { half, max, min };
            all["my work"] = new List<LayoutWindow> { max };
            string text = WindowLayouts.Format(all);
            Dictionary<string, List<LayoutWindow>> read = WindowLayouts.Parse(text);
            Eq(text, WindowLayouts.Format(read), "written and read back");
            Eq("notepad -7 1920 3840 half 1 True", string.Join(" ", new object[] { read["1"][0].App, read["1"][0].At.Left, read["1"][0].At.Right, read["1"][0].Width, read["1"][0].Slot, read["1"][0].Active }), "a window");
            Eq(1, read["MY WORK"].Count, "names without regard to case");
            Eq(half.Start + "|" + half.Arguments, read["1"][0].Start + "|" + read["1"][0].Arguments, "how to start it, with odd characters");
            Eq("True shell:AppsFolder\\Mail_1!App ", read["1"][2].Fixed + " " + read["1"][2].Start + " " + read["1"][2].Arguments, "a Store app that can't be resized");
            True(read["1"][1].Start == null && !read["1"][1].Fixed, "a layout saved by an older version");

            // What's kept of how an app was started: never documents, web addresses or how it was started this time.
            Eq("yes ", Kept("winword", "\"C:\\Office\\WINWORD.EXE\" /n \"C:\\Docs\\Private letter.docx\" /o"), "Word without the document");
            Eq("yes ", Kept("notepad", "notepad.exe C:\\notes.txt"), "Notepad without the file");
            Eq("yes ", Kept("chrome", "\"C:\\c\\chrome.exe\" --flag --single-argument https://example.com/?q=--app=x"), "a browser without the web address");
            Eq("yes ", Kept("mail", "\"C:\\m\\mail.exe\" --hidden --autostart"), "not started hidden, as when signing in");
            Eq("yes --profile-directory=\"Profile 1\"", Kept("chrome", "\"C:\\c\\chrome.exe\" --profile-directory=\"Profile 1\" --restart https://example.com"), "the browser profile");
            Eq("yes \"--profile-directory=Profile 1\" --app-id=abc", Kept("chrome", "chrome.exe \"--profile-directory=Profile 1\" --app-id=abc"), "a web app in a profile");
            Eq("yes \"F:\\My App\"", Kept("electron", "\"F:\\e\\electron.exe\" \"F:\\My App\""), "a program run by another program");
            Eq("yes F:\\app", Kept("electron", "F:\\e\\electron.exe  F:\\app "), "without quotes");
            Eq("no ", Kept("electron", "electron.exe ."), "unknown folder");
            Eq("no ", Kept("python", "python.exe C:\\a.py --password=x"), "with arguments of its own");
            Eq(1, WindowLayouts.Parse("junk\na = monitor 1; maximised\n[1]\na = monitor 1; maximised\nb = monitor 1\nc = monitor x; maximised\nd = monitor 1; at 1 2 3 of 4 5\ne = monitor 1; at 5 5 1 1 of 10 10\nf = monitor 1; at 0 0 5 5 of 0 0\ng\n")["1"].Count, "damaged lines are left out");
            string print = WindowLayouts.Fingerprint("Private title");
            True(print.Length == 12 && print == WindowLayouts.Fingerprint("Private title") && print != WindowLayouts.Fingerprint("Private titlE"), "fingerprint of a title");

            // Places: the same to the pixel, or in proportion.
            Native.RECT work = Rect(3840, 0, 4920, 1872);
            Eq("3851,13 4848,1501", Corners(SnapSlot.Exact(Rect(11, 13, 1008, 1501), 1080, 1872).In(work)), "same area: the same pixels");
            Eq("3840,0 4380,1872", Corners(SnapSlot.Exact(Rect(0, 0, 1920, 2160), 3840, 2160).In(work)), "other size: in proportion");
            Eq("two_thirds 1", SnapSlot.Parse(" Two_Thirds   1 ").Text, "a slot knows its text");
        }

        private static string Corners(Native.RECT r)
        {
            return r.Left + "," + r.Top + " " + r.Right + "," + r.Bottom;
        }

        private static void AppRuleTests()
        {
            Config c = Config.Parse("[app_rules]\nWindowsTerminal = monitor 2 full   ; comment\nWINWORD.EXE = Monitor 2  FULL\nbrave = monitor 1 half 1\nnotepad = monitor 3\ncalc = 10 0 80 100\nmspaint = centre\n");
            Eq(0, c.Errors.Count, "all fine");
            Eq("windowsterminal winword brave notepad calc mspaint", string.Join(" ", c.AppRules.ConvertAll(delegate(AppRule r) { return r.App; }).ToArray()), "names, without .exe");
            Eq("2 2 1 3 0 0", string.Join(" ", c.AppRules.ConvertAll(delegate(AppRule r) { return r.Monitor.ToString(); }).ToArray()), "monitors; 0 = the one it opens on");
            True(c.AppRules[0].Slot.Full && c.AppRules[1].Slot.Full && c.AppRules[3].Slot == null, "positions; none = as big as it opens");
            Eq("monitor 2 full", c.AppRules[1].Text, "tidied for the log");
            Native.RECT half = c.AppRules[2].Slot.In(Rect(0, 0, 3840, 2160));
            Eq("0 0 1920 2160", half.Left + " " + half.Top + " " + half.Right + " " + half.Bottom, "left half");
            foreach (string bad in new[] { "", "monitor", "monitor 0", "monitor two", "monitor -1", "2 full", "monitor 2 left", "back", "monitor 1 back", "full monitor 2", "monitor 2 half 3" })
                Eq(1, Config.Parse("[app_rules]\nbrave = " + bad + "\n").Errors.Count, "reported: " + bad);
            Eq(1, Config.Parse("[app_rules]\nbrave = full\nBrave.exe = centre\n").Errors.Count, "two rules for one app");
            Eq(1, Config.Parse("[app_rules]\nC:\\Apps\\brave.exe = full\n").Errors.Count, "a folder");
            Eq(1, Config.Parse("[app_rules]\nbrave\n").Errors.Count, "no place");

            // Which windows of an app that's already open are left alone.
            Native.POINT away = new Native.POINT(), tab = new Native.POINT();
            away.X = 3000; away.Y = 1500;
            tab.X = 500; tab.Y = 130;
            Native.RECT normal = Rect(100, 100, 1500, 1000), small = Rect(100, 100, 700, 800);
            True(AppRules.WhyNot(normal, away, 1.5f) == null, "a new window");
            True(AppRules.WhyNot(small, away, 1f) != null, "a small pop-up");
            True(AppRules.WhyNot(normal, tab, 1f) != null, "a tab dropped there");
            True(AppRules.WhyNot(Rect(100, 100, 1130, 700), away, 1.5f) != null, "small counts in this monitor's scaling");
        }

        private static void SnapSlots()
        {
            Native.RECT wide = Rect(0, 0, 3840, 2088), tall = Rect(3840, 0, 4920, 1872);
            Eq("0,0 1920x2088", Slot("half 1", wide), "wide: left half");
            Eq("1920,0 1920x2088", Slot("half 2", wide), "wide: right half");
            Eq("3840,0 1080x936", Slot("half 1", tall), "upright: top half");
            Eq("3840,936 1080x936", Slot("half 2", tall), "upright: bottom half");
            Eq("1280,0 1280x2088", Slot("third 2", wide), "wide: middle third");
            Eq("3840,1248 1080x624", Slot("third 3", tall), "upright: bottom third");
            Eq("0,0 2560x2088", Slot("two_thirds 1", wide), "wide: left two thirds");
            Eq("3840,624 1080x1248", Slot("two_thirds 2", tall), "upright: bottom two thirds");
            Eq("768,0 2304x2088", Slot("centre", wide), "wide: centred, 60% wide");
            Eq("3840,374 1080x1124", Slot("center", tall), "upright: centred, 60% tall");
            Eq("1920,0 1920x1044", Slot("quarter 2", wide), "wide: top right quarter");
            Eq("0,1044 1920x1044", Slot("Quarter  3", wide), "wide: bottom left quarter");
            Eq("3840,468 1080x468", Slot("quarter 2", tall), "upright: second strip");
            Eq("3840,0 1080x1872", Slot("full", tall), "whole screen");
            Eq("384,0 3072x2088", Slot("10 0 80 100", wide), "a place of your own");

            // A width that can't be divided evenly, on a monitor left of the main one: no gaps, no overlaps.
            Native.RECT odd = Rect(-1366, -7, 0, 721);
            foreach (string name in new[] { "half", "third", "quarter" })
            {
                int parts = name == "half" ? 2 : name == "third" ? 3 : 4;
                long area = 0;
                for (int i = 1; i <= parts; i++)
                {
                    Native.RECT r = SnapSlot.Parse(name + " " + i).In(odd);
                    area += (long)(r.Right - r.Left) * (r.Bottom - r.Top);
                    for (int j = 1; j < i; j++) Eq(0L, WindowTools.Overlap(r, SnapSlot.Parse(name + " " + j).In(odd)), name + " " + i + " doesn't overlap " + j);
                }
                Eq(1366L * 728, area, name + " fills the screen");
            }

            foreach (string bad in new[] { "", "half", "half 0", "half 3", "third 4", "quarter 5", "two_thirds 3", "full 1", "left half", "half one", "50 0 60 100", "0 0 2 100", "0 0 50", "-10 0 50 50", "0 0 2147483647 100" })
                Eq("none", Slot(bad, wide), "not a slot: '" + bad + "'");

            Config c = Config.Parse("[keys]\nCaps+1 = snap half 1 ; Left half\nCaps+0 = snap back\nCaps+2 = snap middle\n");
            Eq(2, c.Bindings.Count, "slot and back accepted");
            Eq(1, c.Errors.Count, "unknown slot reported");
            True(c.Bindings[0].Data is SnapSlot && c.Bindings[1].Data == null, "back has no slot");
        }

        private static readonly List<string> sent = new List<string>();

        private static string Sent()
        {
            string s = string.Join(" ", sent.ToArray());
            sent.Clear();
            return s;
        }

        // Two monitors, nothing sent to real ones. Day and night are the same, so the time doesn't matter.
        private static void FullScreenTests()
        {
            Eq(-1, Config.Parse("[display]\n").FullScreenBrightness, "off unless set");
            Eq(100, Config.Parse("[display]\nfull_screen = on\n").FullScreenBrightness, "on = 100%");
            Eq(80, Config.Parse("[display]\nfull_screen = 80%  ; comment\n").FullScreenBrightness, "a brightness");
            Eq(-1, Config.Parse("[display]\nfull_screen = 80%\nfull_screen = OFF\n").FullScreenBrightness, "off");
            foreach (string bad in new[] { "101%", "-5", "bright", "100% 6500K" })
                Eq(1, Config.Parse("[display]\nfull_screen = " + bad + "\n").Errors.Count, "reported: " + bad);

            Native.RECT screen = Rect(3840, 0, 4920, 1920);
            True(FullScreen.Covers(screen, screen), "exactly the monitor");
            True(FullScreen.Covers(Rect(0, 0, 4920, 2160), screen), "both monitors");
            True(!FullScreen.Covers(Rect(3840, 0, 4920, 1889), screen), "taskbar still showing");

            const string Times = "[display]\nschedule = 07:00 21:00\n";
            const string Profiles = "[display: Monitor 1]\nday = 30% 3000K\nnight = 30% 3000K\n[display: Monitor 2]\nday = 40% 4000K\nnight = 40% 4000K\n";
            Display one = new Display(), two = new Display();
            one.Handle = new IntPtr(1); one.Number = 1; one.DevicePath = "test-one";
            two.Handle = new IntPtr(2); two.Number = 2; two.DevicePath = "test-two";
            Dictionary<IntPtr, string> full = new Dictionary<IntPtr, string>();
            DisplayScheduler real = DisplayScheduler.Current;
            DisplayScheduler s = new DisplayScheduler();
            s.DisplaysNow = delegate { return new List<Display> { one, two }; };
            s.FindFullScreen = delegate { return full; };
            s.SendBrightness = delegate(Display d, int pct) { sent.Add(d.Number + ":" + pct + "%"); };
            s.SendWarmth = delegate(Display d, int k) { sent.Add(d.Number + ":" + k + "K"); };
            Action look = delegate { s.WatchFullScreen(); s.WatchFullScreen(); };

            s.Apply(Config.Parse(Times + Profiles));
            Eq("1:30% 1:3000K 2:40% 2:4000K", Sent(), "the schedule");
            full[two.Handle] = "video";
            look();
            Eq("", Sent(), "option off: nothing changes");

            s.Apply(Config.Parse(Times + "full_screen = 100%\n" + Profiles));
            Sent();
            s.WatchFullScreen();
            Eq("", Sent(), "one look isn't enough");
            s.WatchFullScreen();
            Eq("2:100% 2:6500K", Sent(), "full screen on monitor 2: only that one");
            True(s.Status().EndsWith("Paused on Monitor 2 (full screen)"), "the panel says so: " + s.Status());
            look();
            s.Tick();
            Eq("1:3000K", Sent(), "meanwhile the other one goes on as always");
            s.DisplaysChanged();
            Eq("1:30% 1:3000K", Sent(), "a game changed the resolution");
            full.Clear();
            s.WatchFullScreen();
            full[two.Handle] = "video";
            look();
            Eq("", Sent(), "a moment without it changes nothing");
            full.Clear();
            look();
            Eq("1:3000K 2:40% 2:4000K", Sent(), "over: back to the schedule");

            // Changed by hand before and during.
            s.ManualBrightness(two.Id, 55);
            s.ManualWarmth(two.Id, 5000);
            full[two.Handle] = "video";
            look();
            Eq("2:100% 2:6500K", Sent(), "after a manual change too");
            s.ManualBrightness(two.Id, 70);
            s.ManualWarmth(two.Id, 6000);
            s.Tick();
            Eq("1:3000K", Sent(), "a change during the video is left alone");
            full.Clear();
            look();
            Eq("2:55% 1:3000K 2:5000K", Sent(), "over: back to the manual values from before");

            // The option is turned off, or changed, during a video.
            full[one.Handle] = "game";
            look();
            Eq("1:100% 1:6500K", Sent(), "monitor 1");
            s.Apply(Config.Parse(Times + "full_screen = 80%\n" + Profiles));
            Eq("1:30% 1:3000K 2:5000K", Sent(), "other brightness: normal first");
            look();
            Eq("1:80% 1:6500K", Sent(), "then the new one");
            s.Apply(Config.Parse(Times + Profiles));
            Eq("1:30% 1:3000K 2:5000K", Sent(), "option off: back at once");
            look();
            Eq("", Sent(), "and it stays off");
            full.Clear();

            // No schedule, nothing changed by hand: there's nothing to turn off.
            s = new DisplayScheduler();
            s.DisplaysNow = delegate { return new List<Display> { one }; };
            s.FindFullScreen = delegate { return full; };
            s.SendBrightness = delegate(Display d, int pct) { sent.Add(d.Number + ":" + pct + "%"); };
            s.SendWarmth = delegate(Display d, int k) { sent.Add(d.Number + ":" + k + "K"); };
            s.Apply(Config.Parse("[display]\nfull_screen = 100%\n"));
            full[one.Handle] = "game";
            look();
            s.ManualBrightness(one.Id, 60);
            full.Clear();
            look();
            Eq("", Sent(), "no schedule: left alone");

            // Set by a scene: stays through a film and the evening, until something else is asked for.
            full.Clear();
            s = new DisplayScheduler();
            DateTime now = new DateTime(2026, 1, 1, 12, 0, 0);
            s.TimeNow = delegate { return now; };
            s.DisplaysNow = delegate { return new List<Display> { one, two }; };
            s.FindFullScreen = delegate { return full; };
            s.SendBrightness = delegate(Display d, int pct) { sent.Add(d.Number + ":" + pct + "%"); };
            s.SendWarmth = delegate { };
            const string DayNight = "[display]\nschedule = 07:00 21:00\nfull_screen = 50%\n[display: Monitor 1]\nday = 60%\nnight = 30%\n[display: Monitor 2]\nday = 40%\nnight = 20%\n";
            s.Apply(Config.Parse(DayNight));
            Eq("1:60% 2:40%", Sent(), "by day");
            s.HoldBrightness(one.Id, 80);
            s.ManualBrightness(two.Id, 5);
            full[one.Handle] = full[two.Handle] = "film";
            look();
            Eq("2:50%", Sent(), "full screen: the scene's brightness stays, the other changes");
            full.Clear();
            look();
            Eq("2:5%", Sent(), "and afterwards");
            now = now.AddHours(11);
            s.Tick();
            Eq("2:20%", Sent(), "night: only the one set by hand gives way");
            full[one.Handle] = "film";
            look();
            True(s.Resume(), "back to normal, still full screen");
            look();
            Eq("1:30% 2:20% 1:50%", Sent(), "the schedule, then full screen as set");
            s.HoldBrightness(one.Id, 70);
            full.Clear();
            look();
            Eq("", Sent(), "a scene chosen during a film stays after it");
            s.ManualBrightness(one.Id, 65);
            now = now.AddHours(10);
            s.Tick();
            Eq("1:60% 2:40%", Sent(), "changed by hand after the scene: the next morning changes it again");
            s.Apply(Config.Parse("[display]\nschedule = off\n"));
            True(!s.Resume(), "no schedule to go back to");
            Sent();
            s = new DisplayScheduler();
            s.DisplaysNow = delegate { return new List<Display> { one }; };
            s.FindFullScreen = delegate { return full; };
            s.SendBrightness = delegate(Display d, int pct) { sent.Add(d.Number + ":" + pct + "%"); };
            s.SendWarmth = delegate(Display d, int k) { sent.Add(d.Number + ":" + k + "K"); };
            s.Apply(Config.Parse("[display]\nfull_screen = 100%\n"));
            s.ManualBrightness(one.Id, 60);

            // Quitting during a video.
            full[one.Handle] = "game";
            look();
            Eq("1:100%", Sent(), "manual brightness without a schedule");
            s.Stop();
            Eq("1:60%", Sent(), "quit: brightness as before");
            DisplayScheduler.Current = real;
        }

        // Which monitors get dimmed; nothing is shown on the real ones.
        private static void DimTests()
        {
            Display one = new Display(), two = new Display();
            one.Handle = new IntPtr(1); one.Number = 1; one.DevicePath = "test-one";
            two.Handle = new IntPtr(2); two.Number = 2; two.DevicePath = "test-two";
            List<Display> all = new List<Display> { one, two };
            Dictionary<IntPtr, string> full = new Dictionary<IntPtr, string>();
            int looks = 0, now = int.MaxValue - 700; // the clock wraps round after 25 days
            Func<List<Display>, Dictionary<IntPtr, string>> real = DimOverlay.FindFullScreen;
            DimOverlay.FindFullScreen = delegate { looks++; return full; };
            Func<Display, int, string> dimmed = delegate(Display active, int later)
            {
                now = unchecked(now + later);
                return string.Join(" ", DimOverlay.ToDim(all, active, now).ConvertAll(delegate(Display d) { return d.Number.ToString(); }).ToArray());
            };
            try
            {
                Eq("2", dimmed(one, 0), "pointer on 1: 2 is dimmed");
                Eq("1", dimmed(two, 120), "it follows the pointer");
                full[two.Handle] = "video";
                Eq("1", dimmed(two, 120), "a video where the pointer is: the other one is dimmed as always");
                Eq("", dimmed(one, 120), "pointer leaves the video: it stays bright from the first moment");
                Eq("1", dimmed(two, 120), "and back");
                Eq("", dimmed(one, 120), "and away again");

                looks = 0;
                for (int i = 0; i < 40; i++) Eq("", dimmed(one, 120), "during the video");
                Eq(10, looks, "looks twice a second, not at every step");

                full.Clear();
                Eq("", dimmed(one, 480), "a moment without it changes nothing");
                full[two.Handle] = "video";
                Eq("", dimmed(one, 480), "and it's back");
                full.Clear();
                Eq("", dimmed(one, 1400), "over: not at once");
                Eq("2", dimmed(one, 120), "then it's dimmed again");

                full[two.Handle] = "video";
                dimmed(one, 240);
                Eq("", dimmed(one, 240), "full screen while it's dimmed: bright within half a second");
                full[one.Handle] = "game";
                Eq("", dimmed(two, 120), "both full screen: nothing is dimmed");
                Eq("", dimmed(null, 5000), "pointer on no known monitor");

                // How much darker.
                foreach (int ok in new[] { 0, 5, 50, 95, 100 })
                    Eq(ok, Config.Parse("[display]\ndim = " + ok + "%\n").DimPercent, "dim = " + ok + "%");
                foreach (string bad in new[] { "101%", "-5%", "dark", "" })
                    Eq(1, Config.Parse("[display]\ndim = " + bad + "\n").Errors.Count, "reported: dim = " + bad);
                Eq(0.0, DimOverlay.Darkness(0), "0% changes nothing");
                Eq(0.35, DimOverlay.Darkness(35), "35%");
                Eq(254, (int)(DimOverlay.Darkness(100) * 255), "100% is black, and still see-through to Windows");
            }
            finally
            {
                DimOverlay.FindFullScreen = real;
                DimOverlay.Reset();
            }
        }

        // Takes the hook's work without doing it: no real keys are sent.
        private sealed class NoHost : IHost
        {
            public void Post(Action work) { }
            public void Ui(Action work) { }
            public void TogglePause() { }
            public void Reload() { }
            public void KeepAwake(int minutes) { }
            public void ShowPopup(System.Windows.Forms.ContextMenuStrip menu) { }
            public void ShowInfoList(string name) { }
            public Config Settings { get { return new Config(); } }
            public void ToggleEyeBreaks() { }
        }

        private static KeyboardHook testHook;
        private static uint testTime;
        private static readonly List<string> fired = new List<string>();

        // Presses ('+') and releases ('-') keys, e.g. "+Caps +H -H". Returns which were kept from the
        // apps ("1" or "0" for each) and what ran.
        private static string Keys(string keys)
        {
            fired.Clear();
            StringBuilder swallowed = new StringBuilder();
            foreach (string k in keys.Split(' '))
            {
                string name = k.Substring(1);
                int vk = name == "Caps" ? VK.Capital : name == "`" ? VK.Backtick : name[0];
                Native.KBDLLHOOKSTRUCT s = new Native.KBDLLHOOKSTRUCT();
                s.vkCode = (uint)vk;
                s.time = testTime += 20;
                swallowed.Append(testHook.Handle(vk, k[0] == '-', s) ? '1' : '0');
            }
            return swallowed + (fired.Count > 0 ? " " + string.Join(" ", fired.ToArray()) : "");
        }

        // Holds keys for a while with the hook's message loop running, then presses others.
        private static string AfterHolding(string hold, bool outOfReach, string then)
        {
            string result = null;
            uint id = 0;
            System.Threading.ManualResetEvent started = new System.Threading.ManualResetEvent(false);
            testHook.KeysOutOfReach = delegate { return outOfReach; };
            System.Threading.Thread t = new System.Threading.Thread(delegate()
            {
                id = Native.GetCurrentThreadId();
                Keys(hold);
                testHook.WatchHeldKeys();
                started.Set();
                testHook.Loop();
                result = Keys(then);
                testHook.WatchHeldKeys();
            });
            t.Start();
            started.WaitOne();
            System.Threading.Thread.Sleep(350);
            Native.PostThreadMessage(id, Native.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            t.Join(5000);
            return result;
        }

        private static void HeldKeys()
        {
            Config c = Config.Parse("[keys]\n` = mouse_key left\nCaps+H = topmost\nCaps+A = reload\nCaps+A+1 = sleep\n");
            foreach (Binding b in c.Bindings)
            {
                ActionDef d = new ActionDef();
                d.Run = delegate(IHost h, Binding x, Phase p) { if (p != Phase.Repeat) fired.Add(x.Combo + (p == Phase.Up ? "-" : "+")); };
                b.Def = d;
            }
            testHook = new KeyboardHook(new NoHost());
            testHook.Map = new KeyMap(c);
            testTime = 100000;
            Eq("1111 Caps+H+ Caps+H-", Keys("+Caps +H -H -Caps"), "Caps+H");
            True(!testHook.AnyHeld(), "nothing held");
            Keys("+Caps +H -Caps");
            True(testHook.AnyHeld(), "H still held");
            Eq((int)testTime, testHook.LastKey(), "when a key was last pressed");
            Keys("-H");
            True(!testHook.AnyHeld(), "all let go");

            // CapsLock's release was missed.
            Keys("+Caps");
            testTime += 10000;
            Eq("11 Caps+H+ Caps+H-", Keys("+H -H"), "10 s later CapsLock may still be held");
            testTime += 31000;
            Eq("00", Keys("+H -H"), "after 30 s of silence it isn't: h is typed");
            Keys("+Caps");
            testHook.ForgetHeldKeys();
            Eq("00", Keys("+H -H"), "after the lock screen it isn't either");
            Keys("+`");
            testHook.ForgetHeldKeys();
            Eq("0 `-", Keys("+G"), "the mouse button held then is let go");
            Keys("-G");
            Eq("11 `+ `-", Keys("+` -`"), "and works again");

            // Released while an admin window was in front: noticed by itself, on the hook's own thread.
            Eq("00", AfterHolding("+Caps", true, "+H -H"), "CapsLock let go over an admin window: h is typed");
            Eq("0 `-", AfterHolding("+`", true, "+G"), "the mouse button too");
            Keys("-G");
            Eq("11 Caps+H+ Caps+H-", AfterHolding("+Caps", false, "+H -H"), "still held in a normal window: Caps+H");
            Keys("-Caps");
            int own = OutOfReach.Level((uint)System.Diagnostics.Process.GetCurrentProcess().Id);
            True(own >= 0x2000 && own < 0x4000, "our own rights can be read");
            True(OutOfReach.Level(4) > own, "Windows' own processes are above us");

            // The first key of a chord: its release was missed.
            Keys("+Caps +A -Caps");
            testHook.ForgetHeldKeys();
            Eq("1111 Caps+A+ Caps+A-", Keys("+Caps +A -A -Caps"), "Caps+A runs once");
            Eq("00", Keys("+A -A"), "and a types again");

            // Pressed during an eye break, still held when it ends.
            EyeBreaks.Blocking = true;
            try { Eq("11", Keys("+Caps +G"), "kept from the apps during a break"); }
            finally { EyeBreaks.Blocking = false; }
            Eq("1111", Keys("+Caps +G -G -Caps"), "and until released afterwards");
            Eq("00", Keys("+G -G"), "then typing works");
        }

        private static string Numbered(Dictionary<string, System.Drawing.Point> full, params string[] on)
        {
            return string.Join(" ", Array.ConvertAll(Displays.Numbers(new List<string>(on), full), delegate(int i) { return i.ToString(); }));
        }

        private static void MonitorNumbers()
        {
            Dictionary<string, System.Drawing.Point> two = At("A", 0, 0, "B", 3840, 0), three = At("C", 1920, 0, "A", -1080, 0, "B", 0, 0);
            Eq("1 2", Numbered(null, "A", "B"), "all on: left to right");
            Eq("2", Numbered(two, "B"), "Monitor 1 turned off: the other is still Monitor 2");
            Eq("1", Numbered(two, "a"), "Monitor 2 turned off");
            Eq("1 3", Numbered(three, "A", "C"), "the middle one of three turned off");
            Eq("1 2", Numbered(two, "new", "B"), "a new monitor takes the free number");
            Eq("1 2 3", Numbered(two, "A", "B", "new"), "or the next one");
        }

        private static void SavedLayout()
        {
            const string A = @"\\?\DISPLAY#ABC0001#5&2a1bd8c&0&UID4353#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";
            const string B = @"\\?\DISPLAY#ABC0002#5&2a1bd8c&0&UID4354#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";
            Remembered r = new Remembered();
            r.Width = 1080; r.Height = 1920; r.Rotation = 3; r.Hertz = 60; r.Bits = 32; r.Primary = true; r.Name = "Monitor 2";
            r.Positions = At(A, 0, 0, B, -3840, 120);
            Dictionary<string, Remembered> all = new Dictionary<string, Remembered>();
            all[A] = r;
            string text = RememberedLayouts.Format(all);

            Dictionary<string, Remembered> back = RememberedLayouts.Parse(text);
            Eq(1, back.Count, "one monitor saved and read");
            Remembered x = back[A.ToLowerInvariant()];
            Eq("1080 1920 3 60 32 True", string.Join(" ", new object[] { x.Width, x.Height, x.Rotation, x.Hertz, x.Bits, x.Primary }), "mode and main display");
            Eq("Monitor 2", x.Name, "its name in the menu");
            Eq(null, RememberedLayouts.Parse(text.Replace("name = Monitor 2", ""))[A].Name, "a file without the name still works");
            Eq(2, x.Positions.Count, "both positions");
            Eq(new System.Drawing.Point(0, 0), x.Positions[A], "its own position");
            Eq(new System.Drawing.Point(-3840, 120), x.Positions[B], "the other's position (negative)");

            // After a restart: the main display goes back to 0,0 with the other on its left.
            Dictionary<string, System.Drawing.Point> p = DisplayLayout.PlacesWithReturned(A, x.Primary, x.Positions, At(B, 0, 0));
            Eq(new System.Drawing.Point(-3840, 120), p[B], "places worked out from the saved file");

            Eq(0, RememberedLayouts.Parse("").Count, "empty file");
            Eq(0, RememberedLayouts.Parse("rubbish\n= 5\n[off: ]\nmode = x").Count, "damaged file");
            Eq(0, RememberedLayouts.Parse(text.Replace("mode = 1080", "mode = 0")).Count, "a size of 0 is left out");
            Eq(0, RememberedLayouts.Parse(text.Replace("place = 0 0", "place = 0")).Count, "without its own position: left out");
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

            // Written twice: the last one counts when the file is read, so that's the one to change.
            string twice = "[wallpaper]\nevery = 5\nevery = 10\n[keys]\n[wallpaper]\nevery = 15\n[snippets]\n";
            Eq(60, Config.Parse(IniWriter.Update(twice, "wallpaper", "every", "60")).WallpaperMinutes, "setting there twice: the change counts");
            string added = IniWriter.Update(twice, "wallpaper", "Monitor 1", "C:\\P");
            Eq("C:\\P", Config.Parse(added).WallpaperFolders["Monitor 1"], "section there twice: a new setting is read");
            string boxes = "[display: Monitor 1]\nday = 10%\n[display: Monitor 1]\nday = 20%\n";
            Eq(33, Config.Parse(IniWriter.Update(boxes, "display: Monitor 1", "day", "33%")).Profiles["Monitor 1"].DayBrightness, "monitor section there twice: the first counts");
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
            Eq(30, c.Profiles["Monitor 2"].NightBrightness, "name with a space");
            Eq(30, c.WallpaperMinutes, "wallpaper interval");
            Eq("D:\\Pictures\\Tall", c.WallpaperFolders["monitor 2"], "wallpaper folder, quotes removed");

            Eq(1, Config.Parse("[wallpaper]\nMonitr 1 = C:\\P\n").Errors.Count, "misspelled monitor in [wallpaper]");
            Eq(1, Config.Parse("[display: Monitor One]\nday = 50%\n").Errors.Count, "misspelled monitor section");
            string some = "[display]\nschedule = 07:00 21:00\n[display: Monitor 1]\nday = 70%\n[wallpaper]\nevery = 5\nMonitor 1 = C:\\P\n";
            Eq(Config.Parse(some).DisplaySettings(), Config.Parse(some + "[eye_breaks]\nenabled = on\n").DisplaySettings(), "other settings don't count as a display change");
            True(Config.Parse(some).DisplaySettings() != Config.Parse(some.Replace("70%", "71%")).DisplaySettings(), "a changed day setting does");
            True(Config.Parse(some).WallpaperSettings() != Config.Parse(some.Replace("every = 5", "every = 30")).WallpaperSettings(), "a changed wallpaper interval does");

            Config t = Config.Parse("[display]\nschedule = 06:30 22:00\n");
            Eq(ScheduleMode.Times, t.Schedule, "times schedule");
            Eq(390, t.DayStart, "day start");
            Eq(1320, t.NightStart, "night start");

            Eq(0, Config.Parse("[keys]\nCaps+1 = brightness + ALL\n[ = send x\n").Errors.Count, "ALL in capitals; [ as a key");
            Config s = Config.Parse("[snippets]\n\";date\" = x\n\";da\" = y\n\";mail\" = z\n");
            Eq(1, s.Errors.Count, "a trigger that can never run is reported");
            Eq(2, s.Snippets.Count, "and left out");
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
            True(!c.BreakPictures && !new Config().BreakPictures, "no pictures of the screens unless asked for");
            c = Config.Parse("[eye_breaks]\nsave_pictures = on\n");
            True(c.BreakPictures && c.Errors.Count == 0, "pictures asked for");
            c = Config.Parse("[eye_breaks]\nsave_pictures = yes\n");
            True(!c.BreakPictures && c.Errors.Count == 1, "anything but on: no pictures");
            c = Config.Parse("[eye_breaks]\nenabled = on\nevery = 25\nlength = 30\nwarn = 0\nallow_skip = on\nmessage = Blink ; and breathe\nevery = 999\n");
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
