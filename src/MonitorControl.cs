using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace SuperHotKey
{
    // Pure calculations for brightness, warmth and the day/night schedule (tested).
    internal static class DisplayMath
    {
        // Red, green and blue strength (0..1) for a colour temperature, relative to 6500K
        // (= neutral: 1, 1, 1). Approximation of the black-body colour (Tanner Helland's fit).
        public static double[] Multipliers(int kelvin)
        {
            double[] k = Rgb(kelvin), n = Rgb(6500);
            return new double[] { Math.Min(1, k[0] / n[0]), Math.Min(1, k[1] / n[1]), Math.Min(1, k[2] / n[2]) };
        }

        private static double[] Rgb(int kelvin)
        {
            double t = Math.Max(1000, Math.Min(40000, kelvin)) / 100.0;
            double r, g, b;
            if (t <= 66) r = 255;
            else r = 329.698727446 * Math.Pow(t - 60, -0.1332047592);
            if (t <= 66) g = 99.4708025861 * Math.Log(t) - 161.1195681661;
            else g = 288.1221695283 * Math.Pow(t - 60, -0.0755148492);
            if (t >= 66) b = 255;
            else if (t <= 19) b = 0;
            else b = 138.5177312231 * Math.Log(t - 10) - 305.0447927307;
            return new double[] { Clamp(r), Clamp(g), Clamp(b) };
        }

        private static double Clamp(double v)
        {
            return Math.Max(0, Math.Min(255, v));
        }

        // The 3 x 256 gamma ramp Windows takes (red, then green, then blue).
        public static ushort[] Ramp(int kelvin)
        {
            double[] m = Multipliers(kelvin);
            ushort[] ramp = new ushort[768];
            for (int c = 0; c < 3; c++)
            {
                for (int i = 0; i < 256; i++)
                {
                    double v = i * 257 * m[c];
                    ramp[c * 256 + i] = (ushort)Math.Max(0, Math.Min(65535, Math.Round(v)));
                }
            }
            return ramp;
        }

        // How far into "night" we are: 0 = day, 1 = night, in between while fading.
        // The evening fade starts when night starts; the morning fade ends when day starts.
        // segment: 0 day, 1 evening fade, 2 night, 3 morning fade (manual changes last until
        // the segment changes).
        public static double NightFactor(int nowMin, int dayStart, int nightStart, int fade, out int segment)
        {
            int nightLen = Mod(dayStart - nightStart, 1440);
            int dayLen = 1440 - nightLen;
            fade = Math.Max(0, Math.Min(fade, Math.Min(nightLen, dayLen) / 2));
            int x = Mod(nowMin - nightStart, 1440); // minutes since night started
            if (x < nightLen)
            {
                if (fade > 0 && x < fade) { segment = 1; return (double)x / fade; }
                if (fade > 0 && x >= nightLen - fade) { segment = 3; return (double)(nightLen - x) / fade; }
                segment = 2;
                return 1;
            }
            segment = 0;
            return 0;
        }

        private static int Mod(int a, int m)
        {
            int r = a % m;
            return r < 0 ? r + m : r;
        }

        // Sunrise and sunset in local minutes after midnight (the "Almanac for Computers"
        // method, accurate to a few minutes). False on days the sun doesn't rise or set.
        public static bool SunTimes(DateTime date, double latitude, double longitude, double utcOffsetHours, out int riseMin, out int setMin)
        {
            double rise, set;
            bool ok = SunEvent(date, latitude, longitude, true, out rise) & SunEvent(date, latitude, longitude, false, out set);
            riseMin = (int)Math.Round(Norm(rise + utcOffsetHours, 24) * 60) % 1440;
            setMin = (int)Math.Round(Norm(set + utcOffsetHours, 24) * 60) % 1440;
            return ok;
        }

        private static bool SunEvent(DateTime date, double lat, double lon, bool rising, out double utHours)
        {
            const double Zenith = 90.833;
            int n = date.DayOfYear;
            double lngHour = lon / 15;
            double t = n + ((rising ? 6 : 18) - lngHour) / 24;
            double m = 0.9856 * t - 3.289;
            double l = Norm(m + 1.916 * Sin(m) + 0.020 * Sin(2 * m) + 282.634, 360);
            double ra = Norm(Deg(Math.Atan(0.91764 * Math.Tan(Rad(l)))), 360);
            ra += Math.Floor(l / 90) * 90 - Math.Floor(ra / 90) * 90;
            ra /= 15;
            double sinDec = 0.39782 * Sin(l);
            double cosDec = Math.Cos(Math.Asin(sinDec));
            double cosH = (Math.Cos(Rad(Zenith)) - sinDec * Sin(lat)) / (cosDec * Math.Cos(Rad(lat)));
            utHours = 0;
            if (cosH > 1 || cosH < -1) return false;
            double h = rising ? 360 - Deg(Math.Acos(cosH)) : Deg(Math.Acos(cosH));
            h /= 15;
            double localMean = h + ra - 0.06571 * t - 6.622;
            utHours = Norm(localMean - lngHour, 24);
            return true;
        }

        private static double Sin(double deg) { return Math.Sin(Rad(deg)); }
        private static double Rad(double deg) { return deg * Math.PI / 180; }
        private static double Deg(double rad) { return rad * 180 / Math.PI; }
        private static double Norm(double v, double m) { v %= m; return v < 0 ? v + m : v; }

        public static int Lerp(int a, int b, double f)
        {
            return (int)Math.Round(a + (b - a) * f);
        }
    }

    // Brightness and power over DDC/CI, and warmth via colour ramps. DDC/CI commands are slow
    // (often 50-200 ms), so they run in order on one background thread, never on the UI or
    // keyboard threads.
    internal static class MonitorControl
    {
        private static readonly BlockingCollection<Action> queue = new BlockingCollection<Action>();
        private static Thread thread;

        // worker thread only
        private static readonly Dictionary<string, Native.PHYSICAL_MONITOR[]> physical = new Dictionary<string, Native.PHYSICAL_MONITOR[]>();

        // shared, under lock. By Display.Id: numbers can move to another monitor.
        private static readonly Dictionary<string, int> brightness = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, int> pendingBrightness = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, int> warmth = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> poweredOff = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> windowsWake = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // only wake via the Windows off/on cycle

        private static void Post(Action a)
        {
            if (thread == null)
            {
                lock (queue)
                {
                    if (thread == null)
                    {
                        thread = new Thread(delegate()
                        {
                            foreach (Action w in queue.GetConsumingEnumerable())
                            {
                                try { w(); }
                                catch (Exception e) { Log.Write("Monitor control error: " + e.Message); }
                            }
                        });
                        thread.Name = "Monitors";
                        thread.IsBackground = true;
                        thread.Start();
                    }
                }
            }
            try { queue.Add(a); }
            catch (InvalidOperationException) { }
        }

        // The last known brightness (percent), or -1 if not read yet.
        public static int KnownBrightness(string id)
        {
            lock (brightness)
            {
                int b;
                return brightness.TryGetValue(id, out b) ? b : -1;
            }
        }

        public static int CurrentWarmth(string id)
        {
            lock (warmth)
            {
                int k;
                return warmth.TryGetValue(id, out k) ? k : 6500;
            }
        }

        public static bool IsPoweredOff(string id)
        {
            lock (poweredOff) return poweredOff.Contains(id);
        }

        // Reads a monitor's brightness in the background; done(percent or -1) runs on the UI thread.
        public static void ReadBrightness(Display d, Action<int> done)
        {
            Post(delegate
            {
                int pct = ReadNow(d);
                if (done != null) TrayApp.RunOnUi(delegate { done(pct); });
            });
        }

        // Sets brightness. Rapid calls (a slider being dragged) are merged: only the latest
        // value is sent. done(true if the monitor accepted it) runs on the UI thread.
        public static void SetBrightness(Display d, int pct, Action<bool> done)
        {
            pct = Math.Max(0, Math.Min(100, pct));
            lock (pendingBrightness) pendingBrightness[d.Id] = pct;
            Post(delegate
            {
                int value;
                lock (pendingBrightness)
                {
                    if (!pendingBrightness.TryGetValue(d.Id, out value)) return; // a later call already sent it
                    pendingBrightness.Remove(d.Id);
                }
                bool ok = WriteNow(d, value);
                if (done != null) TrayApp.RunOnUi(delegate { done(ok); });
            });
        }

        // Brightness up or down by delta; done(new percent, or -1) on the UI thread.
        public static void ChangeBrightness(Display d, int delta, Action<int> done)
        {
            Post(delegate
            {
                int now = KnownBrightness(d.Id);
                if (now < 0) now = ReadNow(d);
                int result = -1;
                if (now >= 0)
                {
                    int target = Math.Max(0, Math.Min(100, now + delta));
                    if (WriteNow(d, target)) result = target;
                }
                if (done != null) TrayApp.RunOnUi(delegate { done(result); });
            });
        }

        // Warmth via the display's colour ramp. 6500 = neutral.
        public static void SetWarmth(Display d, int kelvin)
        {
            lock (warmth) warmth[d.Id] = kelvin;
            string device = d.DeviceName;
            Post(delegate
            {
                IntPtr dc = Native.CreateDC("DISPLAY", device, null, IntPtr.Zero);
                if (dc == IntPtr.Zero) return;
                try
                {
                    if (!Native.SetDeviceGammaRamp(dc, DisplayMath.Ramp(kelvin)))
                        Log.Write(string.Format("{0}: Windows refused the colour change to {1}K", device, kelvin));
                }
                finally
                {
                    Native.DeleteDC(dc);
                }
            });
        }

        // Caps+O. If any monitor is asleep, wake it (wherever the pointer is: you may not see
        // it on a dark screen). Otherwise put 'other' to sleep. The monitors are asked for their
        // actual power state, so this also works after SuperHotKey was restarted.
        // done(message) runs on the UI thread.
        public static void TogglePower(List<Display> all, Display other, Action<string> done)
        {
            Post(delegate
            {
                List<Display> asleep = all.FindAll(IsAsleep);
                if (asleep.Count == 0)
                {
                    IntPtr h;
                    uint offMode = OffMode(other);
                    bool ok = PhysicalHandle(other, out h) && Native.SetVCPFeature(h, 0xD6, offMode);
                    if (ok) lock (poweredOff) poweredOff.Add(other.Id);
                    Say(done, ok ? other.Label + ": asleep (Caps+O again wakes it)" : other.Name + " didn't accept the power command");
                    return;
                }

                // Wake: the DDC/CI "on" command first, a few times (a sleeping monitor's
                // control channel can take a moment to answer).
                // Monitors already known to ignore it skip straight to the Windows way.
                List<Display> still = asleep;
                bool known = still.TrueForAll(delegate(Display d) { lock (windowsWake) return windowsWake.Contains(d.Id); });
                for (int attempt = 0; attempt < 3 && still.Count > 0 && !known; attempt++)
                {
                    foreach (Display d in still)
                    {
                        IntPtr h;
                        if (PhysicalHandle(d, out h)) Native.SetVCPFeature(h, 0xD6, 1);
                    }
                    Thread.Sleep(1500);
                    still = still.FindAll(delegate(Display d) { return PowerMode(d) != 1; });
                }
                if (still.Count == 0)
                {
                    MarkAwake(asleep);
                    Say(done, "Monitor awake");
                    return;
                }
                // Many monitors ignore "on" while asleep. What wakes them is the
                // video signal stopping and starting: have Windows switch the displays off, then
                // wake them with a tiny mouse movement. Both screens go dark for a few seconds.
                Native.PostMessage(new IntPtr(0xFFFF), Native.WM_SYSCOMMAND, new IntPtr(Native.SC_MONITORPOWER), new IntPtr(2));
                Thread.Sleep(2500);
                Input.NudgeMouse();
                Thread.Sleep(3000);
                List<Display> cycled = still;
                still = still.FindAll(delegate(Display d) { return PowerMode(d) != 1; });
                lock (windowsWake)
                {
                    foreach (Display d in cycled)
                    {
                        if (!still.Contains(d)) windowsWake.Add(d.Id);
                    }
                }
                MarkAwake(asleep.FindAll(delegate(Display d) { return !still.Contains(d); }));
                Say(done, still.Count == 0 ? "Monitor awake" : still[0].Name + " is still asleep: use its power button");
            });
        }

        private static void Say(Action<string> done, string message)
        {
            if (done != null) TrayApp.RunOnUi(delegate { done(message); });
        }

        private static void MarkAwake(List<Display> list)
        {
            lock (poweredOff)
            {
                foreach (Display d in list) poweredOff.Remove(d.Id);
            }
        }

        // Asleep: says so, or doesn't answer at all after we put it to sleep (some monitors
        // go silent while off).
        private static bool IsAsleep(Display d)
        {
            int mode = PowerMode(d);
            if (mode > 1) return true;
            if (mode == 0) lock (poweredOff) return poweredOff.Contains(d.Id);
            return false;
        }

        private static readonly Dictionary<string, uint> offModes = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);

        // The "off" power mode this monitor accepts, from its DDC/CI capabilities list:
        // 04 (standby) if listed, else 05 (off; some monitors only list 01 and 05).
        private static uint OffMode(Display d)
        {
            uint mode;
            if (offModes.TryGetValue(d.Id, out mode)) return mode;
            mode = 4;
            List<int> listed = PowerModesListed(d);
            if (listed != null && !listed.Contains(4) && listed.Contains(5)) mode = 5;
            offModes[d.Id] = mode;
            return mode;
        }

        private static List<int> PowerModesListed(Display d)
        {
            IntPtr h;
            uint len;
            if (!PhysicalHandle(d, out h) || !Native.GetCapabilitiesStringLength(h, out len) || len == 0) return null;
            byte[] buf = new byte[len];
            if (!Native.CapabilitiesRequestAndCapabilitiesReply(h, buf, len)) return null;
            return VcpValues(System.Text.Encoding.ASCII.GetString(buf), "D6");
        }

        // The values listed for one code in a capabilities string, e.g. "...D6(01 05)..." -> 1, 5.
        public static List<int> VcpValues(string caps, string code)
        {
            int i = caps.IndexOf(code + "(", StringComparison.OrdinalIgnoreCase);
            if (i < 0) return null;
            int close = caps.IndexOf(')', i);
            if (close < 0) return null;
            List<int> values = new List<int>();
            foreach (string t in caps.Substring(i + code.Length + 1, close - i - code.Length - 1).Split(' '))
            {
                int v;
                if (int.TryParse(t, System.Globalization.NumberStyles.HexNumber, null, out v)) values.Add(v);
            }
            return values;
        }

        // DDC/CI power mode: 1 = on, 2-5 = standby/suspend/off; 0 = couldn't ask.
        private static int PowerMode(Display d)
        {
            IntPtr h;
            uint cur, max;
            if (!PhysicalHandle(d, out h)) return 0;
            if (Native.GetVCPFeatureAndVCPFeatureReply(h, 0xD6, IntPtr.Zero, out cur, out max)) return (int)cur;
            return 0;
        }

        // Display layout changed: the old monitor handles are no longer valid.
        public static void Forget()
        {
            Post(delegate
            {
                foreach (Native.PHYSICAL_MONITOR[] a in physical.Values) Native.DestroyPhysicalMonitors((uint)a.Length, a);
                physical.Clear();
            });
        }

        // ---- worker thread only ----

        private static int ReadNow(Display d)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                IntPtr h;
                if (!PhysicalHandle(d, out h)) return -1;
                uint min, cur, max;
                if (Native.GetMonitorBrightness(h, out min, out cur, out max) && max > min)
                {
                    int pct = (int)Math.Round((cur - min) * 100.0 / (max - min));
                    lock (brightness) brightness[d.Id] = pct;
                    return pct;
                }
                Drop(d);
                Thread.Sleep(50);
            }
            return -1;
        }

        private static bool WriteNow(Display d, int pct)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                IntPtr h;
                if (!PhysicalHandle(d, out h)) return false;
                uint min, cur, max;
                uint value = (uint)pct;
                if (Native.GetMonitorBrightness(h, out min, out cur, out max) && max > min)
                    value = (uint)Math.Round(min + (max - min) * pct / 100.0);
                if (Native.SetMonitorBrightness(h, value))
                {
                    lock (brightness) brightness[d.Id] = pct;
                    return true;
                }
                Drop(d);
                Thread.Sleep(50);
            }
            Log.Write(string.Format("{0}: the monitor didn't accept a brightness change", d.Name));
            return false;
        }

        private static string Key(Display d)
        {
            return d.DevicePath + "|" + d.Handle.ToInt64();
        }

        // Note: these handles are small numbers, and 0 is a valid one (the first monitor got 0),
        // so "no handle" is the return value, not IntPtr.Zero.
        private static bool PhysicalHandle(Display d, out IntPtr handle)
        {
            handle = IntPtr.Zero;
            Native.PHYSICAL_MONITOR[] a;
            if (!physical.TryGetValue(Key(d), out a))
            {
                uint n;
                if (!Native.GetNumberOfPhysicalMonitorsFromHMONITOR(d.Handle, out n) || n == 0) return false;
                a = new Native.PHYSICAL_MONITOR[n];
                if (!Native.GetPhysicalMonitorsFromHMONITOR(d.Handle, n, a)) return false;
                physical[Key(d)] = a;
            }
            if (a.Length == 0) return false;
            handle = a[0].hPhysicalMonitor;
            return true;
        }

        private static void Drop(Display d)
        {
            Native.PHYSICAL_MONITOR[] a;
            if (physical.TryGetValue(Key(d), out a))
            {
                Native.DestroyPhysicalMonitors((uint)a.Length, a);
                physical.Remove(Key(d));
            }
        }
    }

    // The day/night schedule (like screen-tint apps): each monitor with a [display: Monitor N] section gets its
    // day and night brightness and warmth, fading between them. A manual change (hotkey or
    // slider) stays until the next part of the schedule begins, one by a scene until it's changed. With full_screen set, a monitor
    // showing a game or video full screen has neutral colours and that brightness meanwhile. UI thread.
    internal sealed class DisplayScheduler
    {
        public static DisplayScheduler Current;

        private Config config;
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private readonly Dictionary<string, int> segmentSeen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> brightnessManual = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> held = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // brightness set by a scene
        private readonly HashSet<string> warmthManual = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> appliedBrightness = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> desiredWarmth = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private sealed class FullState
        {
            public bool On;
            public int Different;     // looks in a row that said otherwise
            public int Before = -1;   // our brightness before; -1 = we hadn't set any, so it's left alone
            public string Name;
        }

        private readonly System.Windows.Forms.Timer watch = new System.Windows.Forms.Timer();
        private readonly Dictionary<string, FullState> fullScreen = new Dictionary<string, FullState>(StringComparer.OrdinalIgnoreCase);

        // Replaced in tests.
        internal Func<List<Display>> DisplaysNow = delegate { using (new DpiScope()) return Displays.All(); };
        internal Func<List<Display>, Dictionary<IntPtr, string>> FindFullScreen = delegate(List<Display> all) { using (new DpiScope()) return FullScreen.Find(all); };
        internal Action<Display, int> SendBrightness = delegate(Display d, int pct) { MonitorControl.SetBrightness(d, pct, null); };
        internal Action<Display, int> SendWarmth = MonitorControl.SetWarmth;
        internal Func<DateTime> TimeNow = delegate { return DateTime.Now; };

        public DisplayScheduler()
        {
            Current = this;
            timer.Interval = 10000;
            timer.Tick += delegate { Tick(); };
            watch.Interval = 1000;
            watch.Tick += delegate { WatchFullScreen(); };
        }

        public void Apply(Config c)
        {
            // Another setting changed (eye breaks, wallpaper): manual changes stay.
            bool same = config != null && config.DisplaySettings() == c.DisplaySettings();
            bool sameFull = config == null || config.FullScreenBrightness == c.FullScreenBrightness;
            config = c;
            if (!sameFull)
            {
                // Back to normal. If it's still on, the next looks apply the new brightness.
                foreach (Display d in DisplaysNow()) LeaveFullScreen(d);
            }
            if (!same)
            {
                appliedBrightness.Clear();
                segmentSeen.Clear();
                brightnessManual.Clear();
                held.Clear();
                warmthManual.Clear();
            }
            watch.Enabled = c.FullScreenBrightness >= 0;
            timer.Start();
            Tick();
        }

        // Looks once a second. Two looks in a row have to agree: no flicker while windows change places.
        internal void WatchFullScreen()
        {
            if (config == null || config.FullScreenBrightness < 0) return;
            List<Display> all = DisplaysNow();
            Dictionary<IntPtr, string> full = FindFullScreen(all);
            bool left = false;
            foreach (Display d in all)
            {
                FullState s;
                if (!fullScreen.TryGetValue(d.Id, out s)) fullScreen[d.Id] = s = new FullState();
                string program;
                if (full.TryGetValue(d.Handle, out program) == s.On) { s.Different = 0; continue; }
                if (++s.Different < 2) continue;
                if (s.On) { LeaveFullScreen(d); left = true; }
                else EnterFullScreen(d, s, program);
            }
            if (left) Tick();
        }

        private void EnterFullScreen(Display d, FullState s, string program)
        {
            s.On = true;
            s.Different = 0;
            s.Name = d.Name;
            int ours;
            if (!appliedBrightness.TryGetValue(d.Id, out ours)) ours = brightnessManual.Contains(d.Id) ? MonitorControl.KnownBrightness(d.Id) : -1;
            // A scene chose the brightness, for the film too.
            s.Before = MonitorControl.IsPoweredOff(d.Id) || held.Contains(d.Id) ? -1 : ours;
            if (s.Before >= 0 && s.Before != config.FullScreenBrightness) SendBrightness(d, config.FullScreenBrightness);
            // Once, not every tick: a game may set its own colours.
            if (desiredWarmth.ContainsKey(d.Id)) SendWarmth(d, 6500);
            Log.Write(string.Format("{0}: {1} is full screen, brightness and warmth are off", d.Name, program));
        }

        // The next tick sends the warmth, and the schedule's brightness.
        private void LeaveFullScreen(Display d)
        {
            FullState s;
            if (!fullScreen.TryGetValue(d.Id, out s) || !s.On) return;
            s.On = false;
            s.Different = 0;
            if (s.Before >= 0)
            {
                appliedBrightness.Remove(d.Id);
                DisplayProfile p;
                bool scheduled = config.Schedule != ScheduleMode.Off && config.Profiles.TryGetValue(d.Name, out p) && (p.DayBrightness >= 0 || p.NightBrightness >= 0);
                if (!scheduled || brightnessManual.Contains(d.Id))
                {
                    appliedBrightness[d.Id] = s.Before;
                    SendBrightness(d, s.Before);
                }
            }
            Log.Write(string.Format("{0}: no longer full screen, brightness and warmth are back", d.Name));
        }

        private FullState FullOn(string id)
        {
            FullState s;
            return fullScreen.TryGetValue(id, out s) && s.On ? s : null;
        }

        // Monitors were added, removed or rearranged: send every monitor its brightness again.
        public void DisplaysChanged()
        {
            appliedBrightness.Clear();
            Tick();
        }

        public void Stop()
        {
            timer.Stop();
            watch.Stop();
            // Leave the screens with neutral colours.
            foreach (Display d in DisplaysNow())
            {
                if (desiredWarmth.ContainsKey(d.Id)) SendWarmth(d, 6500);
                FullState s = FullOn(d.Id);
                if (s != null && s.Before >= 0) SendBrightness(d, s.Before);
            }
        }

        // The night factor now (0 day .. 1 night) and today's day/night start times.
        public double Factor(out int segment, out int dayStart, out int nightStart)
        {
            Config c = config;
            dayStart = c.DayStart;
            nightStart = c.NightStart;
            if (c.Schedule == ScheduleMode.Sun)
            {
                int rise, set;
                DateTime today = DateTime.Today;
                if (DisplayMath.SunTimes(today, c.Latitude, c.Longitude, TimeZoneInfo.Local.GetUtcOffset(today).TotalHours, out rise, out set))
                {
                    dayStart = rise;
                    nightStart = set;
                }
            }
            DateTime now = TimeNow();
            return DisplayMath.NightFactor(now.Hour * 60 + now.Minute, dayStart, nightStart, c.FadeMinutes, out segment);
        }

        public string Status()
        {
            List<string> full = new List<string>();
            foreach (FullState s in fullScreen.Values)
            {
                if (s.On) full.Add(s.Name);
            }
            return ScheduleStatus() + (full.Count == 0 ? "" : ".  Paused on " + string.Join(" and ", full.ToArray()) + " (full screen)");
        }

        private string ScheduleStatus()
        {
            if (config == null || config.Schedule == ScheduleMode.Off) return "Schedule: off";
            int segment, dayStart, nightStart;
            double f = Factor(out segment, out dayStart, out nightStart);
            string[] names = { "day", "evening fade", "night", "morning fade" };
            return string.Format("Now: {0}.  Day from {1}, night from {2}{3}", names[segment], Clock(dayStart), Clock(nightStart),
                config.Schedule == ScheduleMode.Sun ? " (sunrise/sunset)" : "");
        }

        private static string Clock(int min)
        {
            return string.Format("{0:00}:{1:00}", min / 60, min % 60);
        }

        // During full screen, a manual change lasts until that ends.
        public void ManualBrightness(string id, int pct)
        {
            FullState s = FullOn(id);
            if (s != null && s.Before >= 0) return;
            brightnessManual.Add(id);
            held.Remove(id);
            appliedBrightness[id] = pct;
        }

        // Set by a scene: stays, whatever the schedule or a full screen film does, until you change it.
        public void HoldBrightness(string id, int pct)
        {
            FullState s = FullOn(id);
            if (s != null) s.Before = -1;
            brightnessManual.Add(id);
            held.Add(id);
            appliedBrightness[id] = pct;
        }

        // Manual changes and scenes give way to the schedule. False if there's no schedule.
        public bool Resume()
        {
            if (config == null || config.Schedule == ScheduleMode.Off) { held.Clear(); return false; }
            foreach (FullState s in fullScreen.Values)
            {
                // If it's still full screen, the next looks notice.
                s.On = false;
                s.Different = 0;
            }
            brightnessManual.Clear();
            held.Clear();
            warmthManual.Clear();
            appliedBrightness.Clear();
            Tick();
            return true;
        }

        public void ManualWarmth(string id, int kelvin)
        {
            if (FullOn(id) != null && desiredWarmth.ContainsKey(id)) return;
            warmthManual.Add(id);
            desiredWarmth[id] = kelvin;
        }

        internal void Tick()
        {
            if (config == null) return;
            bool scheduled = config.Schedule != ScheduleMode.Off;
            int segment = 0, dayStart, nightStart;
            double f = scheduled ? Factor(out segment, out dayStart, out nightStart) : 0;

            foreach (Display d in DisplaysNow())
            {
                bool full = FullOn(d.Id) != null; // keep up with the schedule, but send nothing
                DisplayProfile p;
                if (scheduled && config.Profiles.TryGetValue(d.Name, out p))
                {
                    int seen;
                    if (!segmentSeen.TryGetValue(d.Id, out seen) || seen != segment)
                    {
                        // A new part of the schedule: manual changes give way to it.
                        segmentSeen[d.Id] = segment;
                        if (!held.Contains(d.Id)) brightnessManual.Remove(d.Id);
                        warmthManual.Remove(d.Id);
                    }
                    if (!full && !brightnessManual.Contains(d.Id) && !MonitorControl.IsPoweredOff(d.Id))
                    {
                        int day = p.DayBrightness, night = p.NightBrightness;
                        if (day < 0) day = night;
                        if (night < 0) night = day;
                        if (day >= 0)
                        {
                            int target = DisplayMath.Lerp(day, night, f);
                            int applied;
                            if (!appliedBrightness.TryGetValue(d.Id, out applied) || applied != target)
                            {
                                appliedBrightness[d.Id] = target;
                                SendBrightness(d, target);
                            }
                        }
                    }
                    if (!warmthManual.Contains(d.Id))
                        desiredWarmth[d.Id] = DisplayMath.Lerp(p.DayTemp, p.NightTemp, f);
                }
                else if (!config.Profiles.ContainsKey(d.Name) && desiredWarmth.ContainsKey(d.Id) && !warmthManual.Contains(d.Id))
                    desiredWarmth[d.Id] = 6500; // no profile any more: back to neutral colours

                // Re-apply the warmth every tick: Windows and games reset colour ramps.
                int k;
                if (!full && desiredWarmth.TryGetValue(d.Id, out k))
                {
                    SendWarmth(d, k);
                    if (k == 6500 && !(scheduled && config.Profiles.ContainsKey(d.Name))) desiredWarmth.Remove(d.Id);
                }
            }
        }
    }
}
