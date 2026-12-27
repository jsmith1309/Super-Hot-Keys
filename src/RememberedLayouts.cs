using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace SuperHotKey
{
    // How a monitor was when it was turned off here, so it can come back the same way.
    internal sealed class Remembered
    {
        public int Width, Height, Rotation, Hertz, Bits;
        public bool Primary;
        public string Name;  // "Monitor 2": what the menu called it when it was turned off
        // Every display that was on, this one too. Keyed by the monitor's own id (its device
        // path), because Windows can renumber \\.\DISPLAY1, 2... after a restart.
        public Dictionary<string, Point> Positions = new Dictionary<string, Point>(StringComparer.OrdinalIgnoreCase);
    }

    // The monitors turned off here, by id. Kept in display-layout.ini next to the exe, so they
    // still find their place after SuperHotKey or the PC restarts. No file = none are off.
    internal static class RememberedLayouts
    {
        private static Dictionary<string, Remembered> all;

        private static string PathName
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "display-layout.ini"); }
        }

        private static Dictionary<string, Remembered> All
        {
            get
            {
                if (all == null)
                {
                    string text = "";
                    try { if (File.Exists(PathName)) text = File.ReadAllText(PathName, Encoding.UTF8); }
                    catch (Exception e) { Log.Write("Can't read display-layout.ini: " + e.Message); }
                    all = Parse(text);
                }
                return all;
            }
        }

        // Null if this monitor wasn't turned off here.
        public static Remembered Get(string id)
        {
            Remembered r;
            return All.TryGetValue(id, out r) ? r : null;
        }

        // Where every monitor was while they were all on, if one turned off here is still off
        // (`on`: the ids of those that are on now). Null if none is.
        public static Dictionary<string, Point> FullLayout(List<string> on)
        {
            Dictionary<string, Point> full = null;
            foreach (KeyValuePair<string, Remembered> p in All)
            {
                string id = p.Key;
                if (on.Exists(delegate(string x) { return string.Equals(x, id, StringComparison.OrdinalIgnoreCase); })) continue;
                if (full == null || p.Value.Positions.Count > full.Count) full = p.Value.Positions;
            }
            return full;
        }

        public static void Set(string id, Remembered r)
        {
            All[id] = r;
            Save();
        }

        public static void Remove(string id)
        {
            if (All.Remove(id)) Save();
        }

        private static void Save()
        {
            try
            {
                if (All.Count == 0) File.Delete(PathName);
                else File.WriteAllText(PathName, Format(All), Encoding.UTF8);
            }
            catch (Exception e)
            {
                // Still remembered until SuperHotKey exits.
                Log.Write("Can't save display-layout.ini: " + e.Message);
            }
        }

        public static string Format(Dictionary<string, Remembered> layouts)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("; Written by SuperHotKey: where the monitors turned off from the tray go when they come back.\r\n");
            sb.Append("; Deleted when they are all back on.\r\n");
            foreach (KeyValuePair<string, Remembered> p in layouts)
            {
                Remembered r = p.Value;
                sb.Append("\r\n[off: " + p.Key + "]\r\n");
                if (!string.IsNullOrEmpty(r.Name)) sb.Append("name = " + r.Name + "\r\n");
                sb.Append("main = " + (r.Primary ? "yes" : "no") + "\r\n");
                sb.Append("; width height rotation Hz bits\r\n");
                sb.Append("mode = " + Numbers(r.Width, r.Height, r.Rotation, r.Hertz, r.Bits) + "\r\n");
                sb.Append("; x y monitor\r\n");
                foreach (KeyValuePair<string, Point> at in r.Positions)
                    sb.Append("place = " + Numbers(at.Value.X, at.Value.Y) + " " + at.Key + "\r\n");
            }
            return sb.ToString();
        }

        private static string Numbers(params int[] n)
        {
            return string.Join(" ", Array.ConvertAll(n, delegate(int i) { return i.ToString(CultureInfo.InvariantCulture); }));
        }

        // Entries that are damaged or incomplete are left out: that monitor then goes on the far right.
        public static Dictionary<string, Remembered> Parse(string text)
        {
            Dictionary<string, Remembered> found = new Dictionary<string, Remembered>(StringComparer.OrdinalIgnoreCase);
            Remembered r = null;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("[off: ", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
                {
                    r = new Remembered();
                    found[line.Substring(6, line.Length - 7).Trim()] = r;
                    continue;
                }
                int eq = line.IndexOf('=');
                if (r == null || eq < 0 || line[0] == ';') continue;
                string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
                if (key == "name") r.Name = value.Length > 0 ? value : null;
                else if (key == "main") r.Primary = value == "yes";
                else if (key == "mode")
                {
                    int[] n = Ints(value.Split(' '), 5);
                    if (n == null) continue;
                    r.Width = n[0]; r.Height = n[1]; r.Rotation = n[2]; r.Hertz = n[3]; r.Bits = n[4];
                }
                else if (key == "place")
                {
                    string[] parts = value.Split(new char[] { ' ' }, 3);
                    int[] n = parts.Length == 3 ? Ints(parts, 2) : null;
                    if (n != null) r.Positions[parts[2]] = new Point(n[0], n[1]);
                }
            }
            foreach (string id in new List<string>(found.Keys))
            {
                Remembered x = found[id];
                if (x.Width <= 0 || x.Height <= 0 || x.Rotation < 0 || x.Rotation > 3 || !x.Positions.ContainsKey(id)) found.Remove(id);
            }
            return found;
        }

        // The first `count` parts as numbers, or null.
        private static int[] Ints(string[] parts, int count)
        {
            if (parts.Length < count) return null;
            int[] n = new int[count];
            for (int i = 0; i < count; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[i])) return null;
            }
            return n;
        }
    }
}
