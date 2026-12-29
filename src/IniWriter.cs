using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SuperHotKey
{
    // Changes one "name = value" line in keys.ini, keeping everything else (comments, order,
    // spacing) as it is. Used when a setting is chosen in the app (wallpaper folders, day and
    // night brightness), so keys.ini stays the one place where settings live.
    internal static class IniWriter
    {
        public static void Set(string path, string section, string name, string value)
        {
            string text = File.Exists(path) ? File.ReadAllText(path, new UTF8Encoding(false)) : "";
            File.WriteAllText(path, Update(text, section, name, value), new UTF8Encoding(false));
        }

        // The [app_rules] line of an app; place = null removes it.
        public static void SetRule(string path, string app, string place)
        {
            File.WriteAllText(path, UpdateRule(File.ReadAllText(path, new UTF8Encoding(false)), app, place), new UTF8Encoding(false));
        }

        // The line's comment goes too: it described the old place.
        public static string UpdateRule(string text, string app, string place)
        {
            string nl = text.Contains("\r\n") ? "\r\n" : "\n";
            List<string> lines = new List<string>(text.Replace("\r\n", "\n").Split('\n'));
            bool inside = false;
            for (int i = 0; i < lines.Count; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith("[") && t.IndexOf(']') > 0) { inside = Squash(t.Substring(1, t.IndexOf(']') - 1)) == "app_rules"; continue; }
                int eq = lines[i].IndexOf('=');
                if (!inside || eq < 0 || t[0] == ';' || t[0] == '#') continue;
                string name = lines[i].Substring(0, eq).Trim().ToLowerInvariant();
                if (name != app && name != app + ".exe") continue;
                if (place == null) lines.RemoveAt(i);
                else lines[i] = lines[i].Substring(0, eq) + "= " + place;
                return string.Join(nl, lines.ToArray());
            }
            return place == null ? text : Update(text, "app_rules", app.PadRight(16), place);
        }

        // The same, on text (tested). section is matched without regard to case or spacing,
        // e.g. "display: Monitor 1" matches "[Display:Monitor 1]".
        public static string Update(string text, string section, string name, string value)
        {
            string nl = text.Contains("\r\n") || text.Length == 0 ? "\r\n" : "\n";
            List<string> lines = new List<string>(text.Replace("\r\n", "\n").Split('\n'));
            if (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);

            string want = Squash(section);
            // The section: [start] is its header, and it runs to end (exclusive). found: the setting's line.
            // If a section or setting is there twice, the last one counts when keys.ini is read, so
            // that's the one to change; of two [display: Monitor N] sections, the first counts.
            int start = -1, end = lines.Count, found = -1;
            bool inside = false, firstOnly = want.StartsWith("display:", StringComparison.Ordinal);
            for (int i = 0; i < lines.Count; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith("[") && t.IndexOf(']') > 0)
                {
                    if (inside && end == lines.Count) end = i;
                    if (firstOnly && start >= 0) break;
                    inside = Squash(t.Substring(1, t.IndexOf(']') - 1)) == want;
                    if (inside && start < 0) start = i;
                    continue;
                }
                if (!inside || t.Length == 0 || t[0] == ';' || t[0] == '#') continue;
                int eq = t.IndexOf('=');
                if (eq > 0 && t.Substring(0, eq).Trim().Equals(name, StringComparison.OrdinalIgnoreCase)) found = i;
            }

            string newLine = string.Format("{0} = {1}", name, value);
            if (start < 0)
            {
                if (lines.Count > 0 && lines[lines.Count - 1].Trim().Length > 0) lines.Add("");
                lines.Add("[" + section + "]");
                lines.Add(newLine);
                return string.Join(nl, lines.ToArray()) + nl;
            }

            if (found >= 0)
            {
                // Keep the line's own layout and its " ; comment".
                string line = lines[found];
                int eqAt = line.IndexOf('=');
                string after = line.Substring(eqAt + 1);
                string oldValue, comment;
                Config.SplitComment(after, out oldValue, out comment);
                string lead = after.Substring(0, after.Length - after.TrimStart().Length);
                if (lead.Length == 0) lead = " ";
                lines[found] = line.Substring(0, eqAt + 1) + lead + value + (comment.Length > 0 ? "   ; " + comment : "");
                return string.Join(nl, lines.ToArray()) + nl;
            }

            // Not there yet: add it after the section's last non-blank line.
            int at = end;
            while (at > start + 1 && lines[at - 1].Trim().Length == 0) at--;
            lines.Insert(at, newLine);
            return string.Join(nl, lines.ToArray()) + nl;
        }

        private static string Squash(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s)
            {
                if (!char.IsWhiteSpace(c)) sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }
    }
}
