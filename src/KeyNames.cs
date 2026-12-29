using System;
using System.Collections.Generic;
using System.Globalization;

namespace SuperHotKey
{
    // Modifier bits used in combos. Caps is SuperHotKey's own modifier: CapsLock held down.
    internal static class Mods
    {
        public const int None = 0;
        public const int Ctrl = 1;
        public const int Shift = 2;
        public const int Alt = 4;
        public const int Win = 8;
        public const int Caps = 16;
    }

    // Virtual-key codes used by name in the code.
    internal static class VK
    {
        public const int Back = 0x08, Tab = 0x09, Return = 0x0D, Escape = 0x1B, Space = 0x20;
        public const int Capital = 0x14, NumLock = 0x90, Scroll = 0x91;
        public const int LShift = 0xA0, RShift = 0xA1, LCtrl = 0xA2, RCtrl = 0xA3, LAlt = 0xA4, RAlt = 0xA5;
        public const int LWin = 0x5B, RWin = 0x5C;
        public const int Shift = 0x10, Ctrl = 0x11, Alt = 0x12;
        public const int Backtick = 0xC0, Insert = 0x2D;
        public const int Mask = 0xE8; // unassigned; injected to stop Win/Alt opening the Start menu / menu bar
    }

    // Key names in keys.ini <-> virtual-key codes, and combo parsing ("Win+Shift+F12").
    internal static class KeyNames
    {
        private static readonly Dictionary<string, int> byName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, string> byCode = new Dictionary<int, string>();

        static KeyNames()
        {
            for (char c = 'A'; c <= 'Z'; c++) Add(c.ToString(), c);
            for (char c = '0'; c <= '9'; c++) Add(c.ToString(), c);
            for (int i = 1; i <= 24; i++) Add("F" + i, 0x6F + i);
            for (int i = 0; i <= 9; i++) Add("Numpad" + i, 0x60 + i);

            // The first name given for a code is the one shown in the tray list.
            Add("Esc", 0x1B); Add("Escape", 0x1B);
            Add("Enter", 0x0D); Add("Return", 0x0D);
            Add("Tab", 0x09);
            Add("Space", 0x20);
            Add("Backspace", 0x08); Add("BS", 0x08);
            Add("Delete", 0x2E); Add("Del", 0x2E);
            Add("Insert", 0x2D); Add("Ins", 0x2D);
            Add("Home", 0x24); Add("End", 0x23);
            Add("PgUp", 0x21); Add("PageUp", 0x21);
            Add("PgDn", 0x22); Add("PageDown", 0x22);
            Add("Left", 0x25); Add("Up", 0x26); Add("Right", 0x27); Add("Down", 0x28);
            Add("CapsLock", 0x14);
            Add("NumLock", 0x90);
            Add("ScrollLock", 0x91);
            Add("PrintScreen", 0x2C);
            Add("Pause", 0x13);
            Add("AppsKey", 0x5D); Add("Menu", 0x5D);
            Add("Volume_Mute", 0xAD);
            Add("Volume_Down", 0xAE);
            Add("Volume_Up", 0xAF);
            Add("Media_Next", 0xB0);
            Add("Media_Prev", 0xB1);
            Add("Media_Stop", 0xB2);
            Add("Media_Play_Pause", 0xB3);
            Add("Browser_Back", 0xA6);
            Add("Browser_Forward", 0xA7);
            Add("Browser_Refresh", 0xA8);
            Add("Browser_Home", 0xAC);
            Add("NumpadMult", 0x6A);
            Add("NumpadAdd", 0x6B);
            Add("NumpadSub", 0x6D);
            Add("NumpadDot", 0x6E);
            Add("NumpadDiv", 0x6F);
            Add("`", 0xC0); Add("Backtick", 0xC0);
            Add("-", 0xBD); Add("Minus", 0xBD);
            Add("=", 0xBB); Add("Equals", 0xBB);
            Add("[", 0xDB); Add("LBracket", 0xDB);
            Add("]", 0xDD); Add("RBracket", 0xDD);
            Add("\\", 0xDC); Add("Backslash", 0xDC);
            Add(";", 0xBA); Add("Semicolon", 0xBA);
            Add("'", 0xDE); Add("Quote", 0xDE);
            Add(",", 0xBC); Add("Comma", 0xBC);
            Add(".", 0xBE); Add("Period", 0xBE);
            Add("/", 0xBF); Add("Slash", 0xBF);
        }

        private static void Add(string name, int vk)
        {
            byName[name] = vk;
            if (!byCode.ContainsKey(vk)) byCode[vk] = name;
        }

        public static bool TryParseKey(string name, out int vk)
        {
            vk = 0;
            if (string.IsNullOrEmpty(name)) return false;
            name = name.Trim();
            if (byName.TryGetValue(name, out vk)) return true;
            // vkXX: a raw virtual-key code in hex, for keys without a name.
            if (name.Length > 2 && name.StartsWith("vk", StringComparison.OrdinalIgnoreCase))
            {
                int code;
                if (int.TryParse(name.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code)
                    && code > 0 && code < 0xFF)
                {
                    vk = code;
                    return true;
                }
            }
            return false;
        }

        public static string KeyName(int vk)
        {
            string name;
            if (byCode.TryGetValue(vk, out name)) return name;
            return string.Format("vk{0:X2}", vk);
        }

        // Parses "Win+Shift+F12". allowCaps: whether the Caps modifier may appear.
        // Returns null on success, otherwise an error message. No chords here.
        public static string TryParseCombo(string text, bool allowCaps, out int vk, out int mods)
        {
            int chordVk;
            string err = TryParseChord(text, allowCaps, out vk, out mods, out chordVk);
            if (err == null && chordVk != 0) return "only one key (plus modifiers) is allowed here";
            return err;
        }

        // Also accepts a chord: modifiers, then two keys held together, e.g. "Caps+A+H"
        // (hold CapsLock and A, then press H). chordVk is the first key (A), or 0.
        public static string TryParseChord(string text, bool allowCaps, out int vk, out int mods, out int chordVk)
        {
            vk = 0;
            mods = 0;
            chordVk = 0;
            if (text == null || text.Trim().Length == 0) return "missing key";
            text = text.Trim();

            // Modifiers come first; the rest are keys. (For the "+" key itself, use "=" or "Equals".)
            string[] parts = text.Split('+');
            int i = 0;
            for (; i < parts.Length - 1; i++)
            {
                string m = parts[i].Trim();
                int bit = ModifierBit(m);
                if (bit == 0) break;
                if (bit == Mods.Caps && !allowCaps) return "Caps can't be used here";
                if ((mods & bit) != 0) return string.Format("'{0}' appears twice", m);
                mods |= bit;
            }
            for (int j = i; j < parts.Length; j++)
            {
                if (parts[j].Trim().Length == 0)
                    return j == parts.Length - 1 ? string.Format("missing key after '+' in '{0}'", text) : string.Format("empty part in '{0}'", text);
            }

            int keys = parts.Length - i;
            if (keys > 2) return string.Format("too many keys in '{0}': use modifiers plus one key, or plus two keys for a chord", text);

            string key = parts[parts.Length - 1].Trim();
            if (!TryParseKey(key, out vk)) return string.Format("unknown key '{0}'", key);
            if (IsModifierKey(vk) || vk == VK.LWin || vk == VK.RWin) return string.Format("'{0}' is a modifier, not a key", key);

            if (keys == 2)
            {
                string first = parts[i].Trim();
                if (!TryParseKey(first, out chordVk))
                    return string.Format("unknown modifier or key '{0}' (modifiers are Ctrl, Shift, Alt, Win, Caps)", first);
                if (mods == 0) return string.Format("a chord needs a modifier too, e.g. Caps+{0}+{1}", first, key);
                if (IsModifierKey(chordVk) || chordVk == VK.LWin || chordVk == VK.RWin || chordVk == VK.Capital)
                    return string.Format("'{0}' can't start a chord", first);
                if (chordVk == vk) return "a chord needs two different keys";
            }
            return null;
        }

        private static int ModifierBit(string m)
        {
            if (m.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || m.Equals("Control", StringComparison.OrdinalIgnoreCase)) return Mods.Ctrl;
            if (m.Equals("Shift", StringComparison.OrdinalIgnoreCase)) return Mods.Shift;
            if (m.Equals("Alt", StringComparison.OrdinalIgnoreCase)) return Mods.Alt;
            if (m.Equals("Win", StringComparison.OrdinalIgnoreCase) || m.Equals("Windows", StringComparison.OrdinalIgnoreCase)) return Mods.Win;
            if (m.Equals("Caps", StringComparison.OrdinalIgnoreCase)) return Mods.Caps;
            return 0;
        }

        public static string Describe(int vk, int mods)
        {
            return Describe(vk, mods, 0);
        }

        public static string Describe(int vk, int mods, int chordVk)
        {
            string s = "";
            if ((mods & Mods.Caps) != 0) s += "Caps+";
            if ((mods & Mods.Ctrl) != 0) s += "Ctrl+";
            if ((mods & Mods.Alt) != 0) s += "Alt+";
            if ((mods & Mods.Win) != 0) s += "Win+";
            if ((mods & Mods.Shift) != 0) s += "Shift+";
            if (chordVk != 0) s += KeyName(chordVk) + "+";
            return s + KeyName(vk);
        }

        public static bool IsModifierKey(int vk)
        {
            switch (vk)
            {
                case VK.LShift: case VK.RShift: case VK.Shift:
                case VK.LCtrl: case VK.RCtrl: case VK.Ctrl:
                case VK.LAlt: case VK.RAlt: case VK.Alt:
                case VK.LWin: case VK.RWin:
                    return true;
            }
            return false;
        }

        // Keys that need KEYEVENTF_EXTENDEDKEY when injected (otherwise arrows act as numpad keys).
        public static bool IsExtended(int vk)
        {
            if (vk >= 0x21 && vk <= 0x28) return true;      // PgUp PgDn End Home arrows
            if (vk >= 0xA6 && vk <= 0xB7) return true;      // browser / volume / media
            switch (vk)
            {
                case 0x2C: case 0x2D: case 0x2E:            // PrintScreen Insert Delete
                case 0x5B: case 0x5C: case 0x5D:            // Win keys, Apps
                case 0x6F:                                  // Numpad /
                case 0x90:                                  // NumLock
                case 0xA3: case 0xA5:                       // right Ctrl, right Alt
                    return true;
            }
            return false;
        }
    }
}
