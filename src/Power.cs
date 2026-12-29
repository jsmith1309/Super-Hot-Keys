using System;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace SuperHotKey
{
    // Sleep, screens off, and keeping the PC awake. UI thread.
    internal static class Power
    {
        private const int QuietMs = 500;        // no key held and no input for this long before the screens go off
        private const int WaitMs = 5000;        // but don't wait longer than this
        private const int BackMs = 20000;       // input over this long: you're back
        private const int KnockMs = 60000;      // no more input for this long: the mouse was only knocked

        private enum Hold { None, Dark, Lit }   // Lit: there was input since, but are you back?

        // Replaced in tests.
        internal static Func<bool> KeysHeld = delegate { return false; };   // set by TrayApp
        internal static Func<int> Clock = delegate { return Environment.TickCount; };
        internal static Func<int> LastInput = ReadLastInput;
        internal static Action TurnOff = PostTurnOff;
        internal static Action Suspend = StartSuspend;
        internal static Func<uint, uint> SetState = Native.SetThreadExecutionState;

        internal static Func<int> LastKey = delegate { return 0; };         // set by TrayApp
        internal static Func<Point> Pointer = delegate { return System.Windows.Forms.Cursor.Position; };

        private static readonly Guid DisplayState = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
        private static IntPtr owner;            // a window of ours

        private static System.Windows.Forms.Timer timer;
        private static bool keepAwake;
        private static Hold hold;
        private static Action pending;
        private static int asked, heldAt, darkAt, litAt, startedAt;
        private static bool marked;             // for the log: what turns the screens on again
        private static int markedAt;
        private static Point markedPointer;

        // Windows tells this window when the screens go off and on.
        public static void Attach(IntPtr window)
        {
            owner = window;
            Guid g = DisplayState;
            if (Native.RegisterPowerSettingNotification(window, ref g, 0) == IntPtr.Zero)
                Log.Write("Can't follow the screens going off and on, error " + Marshal.GetLastWin32Error());
        }

        public static void SettingChanged(IntPtr data)
        {
            Native.POWERBROADCAST_SETTING s = (Native.POWERBROADCAST_SETTING)Marshal.PtrToStructure(data, typeof(Native.POWERBROADCAST_SETTING));
            if (s.PowerSetting == DisplayState) ScreensChanged(s.Data != 0);
        }

        internal static void ScreensChanged(bool on)
        {
            if (!on)
            {
                // By Windows' own timer, after the mouse was knocked. ScreensOff has marked it already.
                if (hold != Hold.None && !marked) Mark();
                return;
            }
            if (!marked) return;
            marked = false;
            Log.Write(string.Format(CultureInfo.InvariantCulture, "screens on again after {0:0.0} s: {1}", unchecked(Clock() - markedAt) / 1000.0, Cause()));
        }

        private static void Mark()
        {
            marked = true;
            markedAt = Clock();
            markedPointer = Pointer();
        }

        internal static string Cause()
        {
            if (unchecked(LastKey() - markedAt) > 0) return "a key was pressed";
            Point p = Pointer();
            int distance = Math.Max(Math.Abs(p.X - markedPointer.X), Math.Abs(p.Y - markedPointer.Y));
            if (distance > 0) return string.Format("the mouse moved ({0} px)", distance);
            return unchecked(LastInput() - markedAt) > 0 ? "other input, such as a click" : "no key or mouse, something else turned them on";
        }


        // Caps+A.
        public static bool KeepAwake
        {
            set { keepAwake = value; Apply(); }
        }

        internal static bool Holding { get { return hold != Hold.None; } }

        // Turned off with Caps+Z, and no input since: nothing should turn them on, and your eyes are resting.
        public static bool Dark { get { return hold == Hold.Dark; } }

        public static void ScreensOff()
        {
            WhenQuiet(delegate
            {
                if (hold == Hold.None) startedAt = Clock();
                hold = Hold.Dark;
                Apply();                        // first, so that the PC can't fall asleep in between
                darkAt = Clock();
                Mark();
                Log.Write("screens off, PC stays awake");
                TurnOff();
            });
        }

        public static void Sleep()
        {
            WhenQuiet(delegate { marked = false; hold = Hold.None; Apply(); Suspend(); });
        }

        public static void Stop()
        {
            if (timer != null) timer.Stop();
            pending = null;
            marked = false;
            hold = Hold.None;
            keepAwake = false;
            Apply();
        }

        // Letting go of the shortcut is input too: it would wake the screens or the PC straight away.
        private static void WhenQuiet(Action work)
        {
            pending = work;
            asked = heldAt = Clock();
            if (timer == null)
            {
                timer = new System.Windows.Forms.Timer();
                timer.Tick += delegate { Step(); };
            }
            timer.Interval = 50;
            timer.Start();
        }

        internal static void Step()
        {
            int now = Clock(), input = LastInput();
            if (pending != null)
            {
                if (KeysHeld()) heldAt = now;
                bool quiet = unchecked(now - heldAt) >= QuietMs && unchecked(now - input) >= QuietMs;
                if (!quiet && unchecked(now - asked) < WaitMs) return;
                Action work = pending;
                pending = null;
                work();
            }
            else if (hold == Hold.Dark && unchecked(input - darkAt) > 0)
            {
                hold = Hold.Lit;
                litAt = input;
            }
            else if (hold == Hold.Lit)
            {
                if (unchecked(input - litAt) >= BackMs)
                {
                    hold = Hold.None;
                    Apply();
                    Log.Write(string.Format("screens off: you're back, after {0} min", unchecked(now - startedAt) / 60000));
                }
                else if (unchecked(now - input) >= KnockMs)
                {
                    hold = Hold.Dark;
                    darkAt = now;
                }
            }
            if (timer == null) return;
            if (hold == Hold.None) timer.Stop();
            else timer.Interval = 1000;
        }

        // While the screens are off only the PC is kept awake: asking for the screens too, as Caps+A does,
        // would turn them on again, or keep them on after the mouse was knocked.
        private static void Apply()
        {
            uint flags = Native.ES_CONTINUOUS;
            if (keepAwake || Holding) flags |= Native.ES_SYSTEM_REQUIRED;
            if (keepAwake && !Holding) flags |= Native.ES_DISPLAY_REQUIRED;
            SetState(flags);
        }

        // To our own window only. Sent to all windows, a busy one could turn the screens off again much later.
        private static void PostTurnOff()
        {
            Native.PostMessage(owner, Native.WM_SYSCOMMAND, new IntPtr(Native.SC_MONITORPOWER), new IntPtr(2));
        }

        // On a worker thread: SetSuspendState only returns after the PC wakes up.
        private static void StartSuspend()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (!Native.SetSuspendState(false, false, false))
                    Log.Write("SetSuspendState failed, error " + Marshal.GetLastWin32Error());
            });
        }

        private static int ReadLastInput()
        {
            Native.LASTINPUTINFO li = new Native.LASTINPUTINFO();
            li.cbSize = (uint)Marshal.SizeOf(typeof(Native.LASTINPUTINFO));
            return Native.GetLastInputInfo(ref li) ? unchecked((int)li.dwTime) : Environment.TickCount;
        }
    }
}
