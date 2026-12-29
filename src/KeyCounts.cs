using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace SuperHotKey
{
    // daily_stats = keys: how often each key was pressed, today and in total, in key-counts.csv beside
    // the program. One number per key: neither the order nor the time of a press is kept anywhere.
    // Pressed: the keyboard hook's thread. Everything else is called by DailyStats, on the UI thread.
    internal static class KeyCounts
    {
        private const int Shown = 40;

        internal static string PathName = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "key-counts.csv");

        private static volatile bool on;
        private static readonly int[] fresh = new int[256];     // since the last Collect
        private static readonly long[] today = new long[256], total = new long[256];
        private static DateTime date, since;
        private static bool read, unsaved;

        // Keys whose name in keys.ini is a sign, or that have none there: easier to read, and no commas in the file.
        private static readonly Dictionary<int, string> names = new Dictionary<int, string>
        {
            { VK.LShift, "Left Shift" }, { VK.RShift, "Right Shift" }, { VK.LCtrl, "Left Ctrl" }, { VK.RCtrl, "Right Ctrl" },
            { VK.LAlt, "Left Alt" }, { VK.RAlt, "Right Alt" }, { VK.LWin, "Left Win" }, { VK.RWin, "Right Win" },
            { 0xC0, "Backtick" }, { 0xBD, "Minus" }, { 0xBB, "Equals" }, { 0xDB, "Left bracket" }, { 0xDD, "Right bracket" },
            { 0xDC, "Backslash" }, { 0xBA, "Semicolon" }, { 0xDE, "Quote" }, { 0xBC, "Comma" }, { 0xBE, "Period" }, { 0xBF, "Slash" }
        };

        public static bool On
        {
            get { return on; }
        }

        public static void Pressed(int vk)
        {
            if (on) Interlocked.Increment(ref fresh[vk & 0xFF]);
        }

        public static void Apply(bool count)
        {
            if (count == on) return;
            on = count;
            if (!on) return;
            Array.Clear(fresh, 0, 256);
            Array.Clear(today, 0, 256);
            Array.Clear(total, 0, 256);
            date = since = DateTime.Today;
            read = unsaved = false;
        }

        public static void Collect(DateTime now)
        {
            if (!on) return;
            if (!read) Read();
            for (int vk = 0; vk < 256; vk++)
            {
                int n = Interlocked.Exchange(ref fresh[vk], 0);
                if (n == 0) continue;
                today[vk] += n;
                total[vk] += n;
                unsaved = true;
            }
            if (now.Date == date) return;
            date = now.Date;
            Array.Clear(today, 0, 256);
            unsaved = true;
        }

        // Adds what the file has to what was counted since the start.
        private static void Read()
        {
            string[] lines;
            try
            {
                lines = File.Exists(PathName) ? File.ReadAllLines(PathName, Encoding.UTF8) : new string[0];
            }
            catch (IOException e) { DailyStats.Complain(e); return; }   // tried again: nothing is written before it's read
            catch (UnauthorizedAccessException e) { DailyStats.Complain(e); return; }
            read = true;
            if (lines.Length == 0) return;
            string[] head = lines[0].Split(',');
            DateTime day, first;
            bool sameDay = head.Length == 3 && EndsInDate(head[1], out day) && day == date;
            if (head.Length == 3 && EndsInDate(head[2], out first) && first < since) since = first;
            for (int i = 1; i < lines.Length; i++)
            {
                string[] p = lines[i].Split(',');
                int vk = p.Length == 3 ? CodeOf(p[0].Trim()) : 0;
                long a, b;
                if (vk == 0 || !long.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out a) || !long.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out b)) continue;
                if (sameDay) today[vk] += a;
                total[vk] += b;
            }
        }

        private static bool EndsInDate(string s, out DateTime d)
        {
            s = s.Trim();
            d = DateTime.MinValue;
            return s.Length > 10 && DateTime.TryParseExact(s.Substring(s.Length - 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d);
        }

        public static bool Unsaved
        {
            get { return on && unsaved; }
        }

        public static void Write()
        {
            if (!on || !read || !unsaved) return;
            StringBuilder s = new StringBuilder();
            s.AppendFormat(CultureInfo.InvariantCulture, "key,on {0:yyyy-MM-dd},since {1:yyyy-MM-dd}\r\n", date, since);
            foreach (int vk in MostFirst()) s.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},{2}\r\n", NameOf(vk), today[vk], total[vk]);
            if (DailyStats.Replace(PathName, s.ToString())) unsaved = false;
        }

        private static List<int> MostFirst()
        {
            List<int> list = new List<int>();
            for (int vk = 1; vk < 256; vk++)
            {
                if (total[vk] > 0) list.Add(vk);
            }
            list.Sort(delegate(int a, int b) { return total[a] != total[b] ? total[b].CompareTo(total[a]) : a.CompareTo(b); });
            return list;
        }

        // What the shortcut shows. Call after Collect.
        public static InfoList Table()
        {
            InfoList list = new InfoList();
            list.Name = "Keys pressed since " + since.ToString("d MMM yyyy");
            List<int> keys = MostFirst();
            long allToday = 0, all = 0;
            foreach (int vk in keys) { allToday += today[vk]; all += total[vk]; }
            DailyStats.AddRow(list, "All keys", Counts(allToday, all));
            DailyStats.AddRow(list, "Most pressed", null);
            for (int i = 0; i < keys.Count && i < Shown; i++)
            {
                int vk = keys[i];
                string sign = KeyNames.KeyName(vk);
                DailyStats.AddRow(list, NameOf(vk) + (sign.Length == 1 && sign != NameOf(vk) ? "  " + sign : ""), Counts(today[vk], total[vk]));
            }
            if (keys.Count > Shown) DailyStats.AddRow(list, (keys.Count - Shown) + " more in key-counts.csv", null);
            return list;
        }

        private static string Counts(long day, long all)
        {
            return day.ToString("N0") + " today,  " + all.ToString("N0") + " total";
        }

        internal static string NameOf(int vk)
        {
            string name;
            return names.TryGetValue(vk, out name) ? name : KeyNames.KeyName(vk);
        }

        // 0 = no such key.
        internal static int CodeOf(string name)
        {
            foreach (KeyValuePair<int, string> n in names)
            {
                if (n.Value.Equals(name, StringComparison.OrdinalIgnoreCase)) return n.Key;
            }
            int vk;
            return KeyNames.TryParseKey(name, out vk) ? vk : 0;
        }
    }
}
