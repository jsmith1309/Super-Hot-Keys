using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace SuperHotKey
{
    // How far the pointer went, in micrometres, from the monitors' real sizes. Hook thread only.
    internal sealed class PointerMeter
    {
        private readonly PointerMap.Screen[] screens;
        private int current;

        public PointerMeter(PointerMap.Screen[] screens)
        {
            this.screens = screens;
        }

        // x, y: where the mouse sends it, which can be outside all monitors: it stops at the edge then.
        // A step onto another monitor doesn't count: their pixels differ, and smooth crossing shifts it.
        public long Step(int fromX, int fromY, int x, int y)
        {
            if (!PointerMap.Inside(screens[current].At, fromX, fromY))
            {
                int at = On(fromX, fromY);
                if (at < 0) return 0;
                current = at;
            }
            Native.RECT r = screens[current].At;
            if (!PointerMap.Inside(r, x, y))
            {
                if (On(x, y) >= 0) return 0;
                x = Math.Max(r.Left, Math.Min(r.Right - 1, x));
                y = Math.Max(r.Top, Math.Min(r.Bottom - 1, y));
            }
            double dx = x - fromX, dy = y - fromY;
            return (long)(Math.Sqrt(dx * dx + dy * dy) * 1000 / screens[current].PerMm + 0.5);
        }

        private int On(int x, int y)
        {
            for (int i = 0; i < screens.Length; i++)
            {
                if (PointerMap.Inside(screens[i].At, x, y)) return i;
            }
            return -1;
        }
    }

    // Daily stats: how far the pointer travelled, how many keys were pressed, how many eye breaks were
    // taken. Only totals per day, in daily-stats.csv beside the program (KeyCounts has the count of each
    // key, if asked for). The hooks add to the counters from their own threads; everything else is on the UI thread.
    internal static class DailyStats
    {
        internal sealed class Day
        {
            public DateTime Date;
            public double Metres;
            public long Keys;
            public int Breaks, Skipped;

            public bool Empty { get { return Metres < 0.05 && Keys == 0 && Breaks == 0 && Skipped == 0; } }

            public void Add(Day d)
            {
                Metres += d.Metres;
                Keys += d.Keys;
                Breaks += d.Breaks;
                Skipped += d.Skipped;
            }

            public string Line()
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:yyyy-MM-dd},{1:0.0},{2},{3},{4}", Date, Metres, Keys, Breaks, Skipped);
            }

            // Null if it isn't a day.
            public static Day Parse(string line)
            {
                string[] p = line.Split(',');
                Day d = new Day();
                if (p.Length != 5
                    || !DateTime.TryParseExact(p[0].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d.Date)
                    || !double.TryParse(p[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out d.Metres)
                    || !long.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out d.Keys)
                    || !int.TryParse(p[3], NumberStyles.None, CultureInfo.InvariantCulture, out d.Breaks)
                    || !int.TryParse(p[4], NumberStyles.None, CultureInfo.InvariantCulture, out d.Skipped)) return null;
                return d;
            }
        }

        private const string Heading = "date,pointer_metres,key_presses,breaks_taken,breaks_skipped";
        private const int SaveEveryMs = 60000;

        internal static string PathName = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "daily-stats.csv");

        private static volatile bool on;
        private static long micrometres;    // since the last Collect
        private static int keys;

        private static Day today = new Day();
        private static List<string> others; // the file's other lines, kept as they are; null = not read yet
        private static bool unsaved, complained;
        private static int savedAt;

        public static bool On
        {
            get { return on; }
        }

        // ---- counting: any thread ----

        public static void Moved(long um)
        {
            if (on) Interlocked.Add(ref micrometres, um);
        }

        public static void KeyPressed(int vk)
        {
            if (!on) return;
            Interlocked.Increment(ref keys);
            KeyCounts.Pressed(vk);
        }

        // ---- UI thread ----

        public static void Break(bool taken)
        {
            if (!on) return;
            if (taken) today.Breaks++; else today.Skipped++;
            unsaved = true;
        }

        public static void Apply(Config c)
        {
            if (on && (!c.CountStats || c.CountKeys != KeyCounts.On)) Save(DateTime.Now);
            KeyCounts.Apply(c.CountStats && c.CountKeys);
            if (c.CountStats == on) return;
            on = c.CountStats;
            if (!on) return;
            others = null;
            today = new Day();
            today.Date = DateTime.Today;
            Read();
        }

        // Every second.
        public static void Tick(DateTime now)
        {
            if (!on) return;
            Collect(now);
            if ((unsaved || KeyCounts.Unsaved) && unchecked(Environment.TickCount - savedAt) >= SaveEveryMs) Write();
        }

        public static void Save(DateTime now)
        {
            if (!on) return;
            Collect(now);
            if (unsaved || KeyCounts.Unsaved) Write();
        }

        // Takes over what the hooks counted, and starts a new day after midnight.
        internal static void Collect(DateTime now)
        {
            KeyCounts.Collect(now);
            long um = Interlocked.Exchange(ref micrometres, 0);
            int k = Interlocked.Exchange(ref keys, 0);
            if (um != 0 || k != 0) unsaved = true;
            today.Metres += um / 1e6;
            today.Keys += k;
            if (others == null) Read();
            if (others == null || now.Date == today.Date) return;
            if (!today.Empty) others.Add(today.Line());
            today = new Day();
            today.Date = now.Date;
            TakeToday();    // the clock was set back
        }

        private static void Read()
        {
            List<string> lines = new List<string>();
            try
            {
                if (File.Exists(PathName))
                {
                    foreach (string line in File.ReadAllLines(PathName, Encoding.UTF8))
                    {
                        if (line.Trim().Length > 0 && line != Heading) lines.Add(line);
                    }
                }
            }
            catch (IOException e) { Complain(e); return; }              // tried again: nothing is written before it's read
            catch (UnauthorizedAccessException e) { Complain(e); return; }
            others = lines;
            TakeToday();
        }

        private static void TakeToday()
        {
            for (int i = others.Count - 1; i >= 0; i--)
            {
                Day d = Day.Parse(others[i]);
                if (d == null || d.Date != today.Date) continue;
                today.Add(d);
                others.RemoveAt(i);
            }
        }

        private static void Write()
        {
            savedAt = Environment.TickCount;
            KeyCounts.Write();
            if (others == null || !unsaved) return;
            StringBuilder s = new StringBuilder(Heading + "\r\n");
            foreach (string line in others) s.Append(line).Append("\r\n");
            if (!today.Empty) s.Append(today.Line()).Append("\r\n");
            if (Replace(PathName, s.ToString())) unsaved = false;
        }

        // The old file stays whole if the PC stops halfway.
        internal static bool Replace(string path, string text)
        {
            string fresh = path + ".new";
            try
            {
                File.WriteAllText(fresh, text, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(fresh, path, null);
                else File.Move(fresh, path);
                complained = false;
                return true;
            }
            catch (IOException e) { Complain(e); }
            catch (UnauthorizedAccessException e) { Complain(e); }
            return false;
        }

        internal static void Complain(Exception e)
        {
            if (!complained) Log.Write("daily stats: " + e.Message + " (it tries again)");
            complained = true;
        }

        // What the shortcut shows.
        public static InfoList Table(DateTime now)
        {
            Collect(now);
            List<Day> days = new List<Day>();
            if (others != null)
            {
                foreach (string line in others)
                {
                    Day d = Day.Parse(line);
                    if (d != null) days.Add(d);
                }
            }
            days.Sort(delegate(Day a, Day b) { return b.Date.CompareTo(a.Date); });

            InfoList list = new InfoList();
            list.Name = "Today";
            AddTotals(list, today);
            List<Day> week = days.FindAll(delegate(Day d) { return d.Date < now.Date && d.Date >= now.Date.AddDays(-7); });
            if (week.Count > 0) AddRow(list, "The last 7 days", null);
            foreach (Day d in week) AddRow(list, d.Date.ToString("ddd d MMM"), string.Format("{0}, {1:N0} keys, {2} {3}", Distance(d.Metres), d.Keys, d.Breaks, d.Breaks == 1 ? "break" : "breaks"));
            if (days.Count > 0)
            {
                Day all = new Day();
                all.Add(today);
                foreach (Day d in days) all.Add(d);
                AddRow(list, "Since " + days[days.Count - 1].Date.ToString("d MMM yyyy"), null);
                AddTotals(list, all);
            }
            return list;
        }

        private static void AddTotals(InfoList list, Day d)
        {
            AddRow(list, "Pointer travelled", Distance(d.Metres));
            AddRow(list, "Keys pressed", d.Keys.ToString("N0"));
            AddRow(list, "Eye breaks", d.Breaks + " taken" + (d.Skipped > 0 ? ", " + d.Skipped + " skipped" : ""));
        }

        internal static void AddRow(InfoList list, string text, string value)
        {
            InfoRow row = new InfoRow();
            row.Text = text;
            row.Keys = value;
            list.Rows.Add(row);
        }

        internal static string Distance(double metres)
        {
            if (metres < 9.95) return metres.ToString("0.0") + " m";
            return metres < 999.5 ? metres.ToString("0") + " m" : (metres / 1000).ToString("N2") + " km";
        }
    }
}
