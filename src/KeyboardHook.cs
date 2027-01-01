using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace SuperHotKey
{
    // The low-level keyboard hook. It runs on its own thread with its own message loop, so
    // the UI thread can wait on the clipboard or show menus without delaying any key.
    //
    // The callback only decides: swallow the key or let it through, and which action to queue.
    // Windows removes a hook that takes longer than about a second, so nothing slow happens here.
    internal sealed class KeyboardHook
    {
        private readonly IHost host;
        private Native.LowLevelKeyboardProc proc; // kept in a field so the GC doesn't free it
        private IntPtr hook;
        private Thread thread;
        private uint threadId;
        private readonly ManualResetEvent ready = new ManualResetEvent(false);

        private volatile KeyMap map;
        private volatile bool paused;
        private volatile bool forgetHeld;    // set from the UI thread: see ForgetHeldKeys

        // ---- state below is only touched on the hook thread ----
        private readonly bool[] down = new bool[256];          // physically held keys
        private readonly Binding[] active = new Binding[256];  // shortcut whose key-down we swallowed
        private readonly bool[] swallowUp = new bool[256];     // swallow this key's next key-up
        private bool capsDown, capsUsed;
        private int chordVk;                 // first key of a chord being held ("Caps+A" of Caps+A+H), or 0
        private int chordMods;
        private bool chordUsed;              // a second key was pressed while it was held
        private Binding chordOwn;            // what the first key does on its own (runs on release if unused)
        private string chordApp;
        private int appNamesTick;
        private readonly System.Collections.Generic.Dictionary<uint, string> appNames = new System.Collections.Generic.Dictionary<uint, string>();
        private uint capsDownTime;
        private uint lastEventTime;
        private IntPtr watch;                // the timer of WatchHeldKeys, or 0
        internal Func<bool> KeysOutOfReach = OutOfReach.Now; // replaced in tests
        private readonly StringBuilder typed = new StringBuilder(); // recent characters, for snippets
        private IntPtr typedWindow;
        private readonly byte[] keyState = new byte[256];
        private readonly char[] charBuf = new char[8];

        private static readonly int[] modifierKeys = { VK.LCtrl, VK.RCtrl, VK.LAlt, VK.RAlt, VK.LWin, VK.RWin, VK.LShift, VK.RShift };

        public KeyboardHook(IHost host)
        {
            this.host = host;
        }

        public KeyMap Map
        {
            get { return map; }
            set { map = value; }
        }

        public bool Paused
        {
            get { return paused; }
            set { paused = value; }
        }

        // Is any key held? Windows can't say: it doesn't know about the keys we keep from it.
        // Can stay true after a release the hook didn't see, so don't wait for it for ever.
        public bool AnyHeld()
        {
            return Array.IndexOf(down, true) >= 0;
        }

        // When a key last went down or up, in the time of Environment.TickCount.
        public int LastKey()
        {
            return unchecked((int)lastEventTime);
        }

        // Keys were released where the hook doesn't see them (lock screen, UAC prompt, admin window), so
        // what looked held no longer counts.
        public void ForgetHeldKeys()
        {
            forgetHeld = true;
        }

        public void Start()
        {
            thread = new Thread(Run);
            thread.Name = "Keyboard hook";
            thread.IsBackground = true;
            thread.Priority = ThreadPriority.AboveNormal;
            thread.Start();
            ready.WaitOne();
            if (hook == IntPtr.Zero) throw new InvalidOperationException("Could not install the keyboard hook.");
        }

        public void Stop()
        {
            if (thread == null) return;
            Native.PostThreadMessage(threadId, Native.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            thread.Join(2000);
            thread = null;
        }

        private void Run()
        {
            threadId = Native.GetCurrentThreadId();
            proc = Callback;
            hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, proc, Native.GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) Log.Write("SetWindowsHookEx failed, error " + Marshal.GetLastWin32Error());
            ready.Set();
            if (hook == IntPtr.Zero) return;

            Loop();
            Native.UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        }

        internal void Loop()
        {
            Native.MSG msg;
            while (Native.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.message == Native.WM_TIMER && watch != IntPtr.Zero)
                {
                    if (KeysOutOfReach())
                    {
                        ForgetHeldKeys();
                        Native.KillTimer(IntPtr.Zero, watch);
                        watch = IntPtr.Zero;
                    }
                    continue;
                }
                Native.TranslateMessage(ref msg);
                Native.DispatchMessage(ref msg);
            }
        }

        // While something is held, looks ten times a second whether the keyboard has gone where its
        // release wouldn't be seen. Otherwise a CapsLock let go over an admin window would seem held
        // afterwards, and typing would run shortcuts.
        internal void WatchHeldKeys()
        {
            bool held = capsDown || chordVk != 0 || Array.Exists(active, delegate(Binding b) { return b != null; });
            if (held && watch == IntPtr.Zero) watch = Native.SetTimer(IntPtr.Zero, IntPtr.Zero, 100, IntPtr.Zero);
            else if (!held && watch != IntPtr.Zero)
            {
                Native.KillTimer(IntPtr.Zero, watch);
                watch = IntPtr.Zero;
            }
        }

        private IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                Native.KBDLLHOOKSTRUCT k = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                // Ignore injected keys: our own, and those other programs send.
                if ((k.flags & Native.LLKHF_INJECTED) == 0)
                {
                    bool swallow = false;
                    try
                    {
                        swallow = Handle((int)(k.vkCode & 0xFF), (k.flags & Native.LLKHF_UP) != 0, k);
                    }
                    catch (Exception e)
                    {
                        Log.Write("Hook error: " + e);
                    }
                    WatchHeldKeys();
                    if (swallow) return new IntPtr(1);
                }
            }
            return Native.CallNextHookEx(hook, nCode, wParam, lParam);
        }

        // Returns true to swallow the key.
        internal bool Handle(int vk, bool up, Native.KBDLLHOOKSTRUCT k)
        {
            KeyMap m = map;
            if (m == null) return false;

            if (forgetHeld)
            {
                forgetHeld = false;
                for (int i = 0; i < active.Length; i++)
                {
                    Binding held = active[i];
                    active[i] = null;
                    if (held != null) Fire(held, Phase.Up); // e.g. let go of the mouse button
                }
                Array.Clear(down, 0, down.Length);
                // These always reach Windows, so it knows which are still held.
                foreach (int m2 in modifierKeys) down[m2] = Input.IsDown(m2);
                Array.Clear(swallowUp, 0, swallowUp.Length);
                ForgetCaps();
            }
            // Some programs (remote desktop, virtual machines) also keep keys to themselves. A held key
            // repeats, so after 30 s of silence CapsLock must have been released.
            else if (unchecked(k.time - lastEventTime) > 30000 && (capsDown || chordVk != 0)) ForgetCaps();
            lastEventTime = k.time;

            bool repeat = !up && down[vk];
            down[vk] = !up;
            if (!up && !repeat) DailyStats.KeyPressed(vk); // only adds to counts

            if (KeyNames.IsModifierKey(vk))
            {
                Input.ReleasedByUs[vk] = false;
                if (!up && !repeat && capsDown) capsUsed = true;
                // Win on its own would open the Start menu over an eye break.
                if (!up && !repeat && EyeBreaks.Blocking && (vk == VK.LWin || vk == VK.RWin)) host.Post(Input.Mask);
                return false; // modifiers always pass through
            }

            // During an eye break nothing typed reaches other apps. Key releases still go through
            // (and still end held shortcuts, such as the ` mouse button).
            if (!up && EyeBreaks.Blocking)
            {
                // Still held when the break ends: keep it from the apps until it's released.
                if (!repeat) swallowUp[vk] = true;
                return true;
            }

            if (up) return HandleUp(m, vk, k);

            if (repeat)
            {
                Binding a = active[vk];
                if (a != null)
                {
                    if (a.Def.Repeats && (!paused || a.Def.WorksWhilePaused)) Fire(a, Phase.Repeat);
                    return true;
                }
                if (swallowUp[vk]) return true;
                if (vk == VK.Capital && capsDown) return true;
                if (vk == chordVk) return true;
                if (!paused && m.Snippets.Length > 0) return TrackTyped(m, vk, k, CurrentMods(m));
                return false;
            }

            // Pressed again without a release in between: that release was missed.
            if (vk == chordVk) { chordVk = 0; chordOwn = null; }

            if (capsDown && vk != VK.Capital) capsUsed = true;
            ClearStaleModifiers();
            int mods = CurrentMods(m);
            string app = m.HasAppKeys ? ForegroundApp() : null;

            // Second key of a chord: Caps+A held, H pressed = "Caps+A+H".
            if (chordVk != 0 && vk != chordVk)
            {
                chordUsed = true;
                Binding cb = m.FindChord(chordVk, vk, chordMods, paused, chordApp);
                if (cb != null)
                {
                    active[vk] = cb;
                    if ((chordMods & (Mods.Win | Mods.Alt)) != 0) host.Post(Input.Mask);
                    Fire(cb, Phase.Down);
                    typed.Length = 0;
                    return true;
                }
            }

            // First key of a chord: wait. If no second key comes, it does its own thing on release.
            if (chordVk == 0 && m.IsChordStart(vk, mods, paused, app))
            {
                chordVk = vk;
                chordMods = mods;
                chordApp = app;
                chordUsed = false;
                chordOwn = m.Find(vk, mods, paused, app);
                typed.Length = 0;
                return true;
            }

            // With the Caps layer on, a plain CapsLock press is never a shortcut by itself:
            // "CapsLock = ..." runs when it is tapped (see HandleUp).
            bool capsLayerKey = vk == VK.Capital && m.CapsLayer && mods == 0;
            Binding b = capsLayerKey ? null : m.Find(vk, mods, paused, app);
            if (b != null)
            {
                active[vk] = b;
                if ((mods & (Mods.Win | Mods.Alt)) != 0) host.Post(Input.Mask);
                Fire(b, Phase.Down);
                typed.Length = 0;
                return true;
            }

            if (vk == VK.Capital)
            {
                if (!m.CapsLayer) { typed.Length = 0; return false; }
                capsDown = true;
                capsUsed = false;
                capsDownTime = k.time;
                return true;
            }
            if (vk == VK.NumLock && m.Config.NumLock != LockMode.Free) { swallowUp[vk] = true; return true; }
            if (vk == VK.Scroll && m.Config.ScrollLock != LockMode.Free) { swallowUp[vk] = true; return true; }

            if (!paused && m.Snippets.Length > 0) return TrackTyped(m, vk, k, mods);
            return false;
        }

        private void ForgetCaps()
        {
            capsDown = false;
            down[VK.Capital] = false;
            if (chordVk != 0) down[chordVk] = false;
            chordVk = 0;
            chordOwn = null;
        }

        private bool HandleUp(KeyMap m, int vk, Native.KBDLLHOOKSTRUCT k)
        {
            if (vk == chordVk && chordVk != 0)
            {
                chordVk = 0;
                Binding own = chordOwn;
                chordOwn = null;
                if (!chordUsed && own != null)
                {
                    if ((chordMods & (Mods.Win | Mods.Alt)) != 0) host.Post(Input.Mask);
                    Fire(own, Phase.Down);
                    Fire(own, Phase.Up);
                }
                return true;
            }
            Binding a = active[vk];
            if (a != null)
            {
                active[vk] = null;
                Fire(a, Phase.Up);
                return true;
            }
            if (vk == VK.Capital && capsDown)
            {
                capsDown = false;
                Binding tap = m.CapsTap;
                int tapMs = m.Config.CapsTapMs;
                if (tap != null && !capsUsed && !paused && (tapMs == 0 || unchecked(k.time - capsDownTime) <= (uint)tapMs))
                {
                    Fire(tap, Phase.Down);
                    Fire(tap, Phase.Up);
                }
                return true;
            }
            if (swallowUp[vk])
            {
                swallowUp[vk] = false;
                return true;
            }
            return false;
        }

        private void Fire(Binding b, Phase p)
        {
            // Not the mouse key: used all the time, it would push everything else out of the log.
            if (p == Phase.Down && b.Action != "mouse_key") Log.Trace(string.Format("{0} -> {1}", b.Combo, b.Action));
            try
            {
                b.Def.Run(host, b, p);
            }
            catch (Exception e)
            {
                Log.Write(string.Format("Action {0} (line {1}) failed: {2}", b.Action, b.Line, e));
            }
        }

        // Process name (lower case, no .exe) of the window in front. Cached per process id:
        // OpenProcess + QueryFullProcessImageName take microseconds, but the hook must stay fast.
        private string ForegroundApp()
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero) return null;
            uint pid;
            Native.GetWindowThreadProcessId(fg, out pid);
            // Process ids get reused, so don't trust the cache for long.
            if (unchecked(Environment.TickCount - appNamesTick) > 30000 || appNames.Count > 256)
            {
                appNames.Clear();
                appNamesTick = Environment.TickCount;
            }
            string name;
            if (appNames.TryGetValue(pid, out name)) return name;
            name = ProcessNames.Of(pid);
            appNames[pid] = name;
            return name;
        }

        private int CurrentMods(KeyMap m)
        {
            int mods = 0;
            if (down[VK.LCtrl] || down[VK.RCtrl]) mods |= Mods.Ctrl;
            if (down[VK.LShift] || down[VK.RShift]) mods |= Mods.Shift;
            if (down[VK.LAlt] || down[VK.RAlt]) mods |= Mods.Alt;
            if (down[VK.LWin] || down[VK.RWin]) mods |= Mods.Win;
            if (capsDown && m.CapsLayer) mods |= Mods.Caps;
            return mods;
        }

        // A modifier's key-up can be missed, for example when Win+L locks the PC and the
        // release happens on the lock screen. Then the key would look held for ever.
        // Windows' own key state settles it, unless we released the key ourselves.
        private void ClearStaleModifiers()
        {
            foreach (int vk in modifierKeys)
            {
                if (down[vk] && !Input.ReleasedByUs[vk] && !Input.IsDown(vk)) down[vk] = false;
            }
        }

        // Keeps the last characters typed and fires a snippet when they end with its trigger.
        private bool TrackTyped(KeyMap m, int vk, Native.KBDLLHOOKSTRUCT k, int mods)
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg != typedWindow)
            {
                typed.Length = 0;
                typedWindow = fg;
            }
            if ((mods & (Mods.Ctrl | Mods.Alt | Mods.Win | Mods.Caps)) != 0) { typed.Length = 0; return false; }
            if (vk == VK.Back)
            {
                if (typed.Length > 0) typed.Length--;
                return false;
            }

            char ch = ToChar(vk, k.scanCode, (mods & Mods.Shift) != 0, fg);
            if (ch == '\0') { typed.Length = 0; return false; }
            typed.Append(ch);
            if (typed.Length > 2 * Config.MaxTriggerLength) typed.Remove(0, typed.Length - Config.MaxTriggerLength);

            foreach (Snippet s in m.Snippets)
            {
                if (!EndsWith(typed, s.Trigger)) continue;
                typed.Length = 0;
                // The trigger's last key is swallowed, so the app has Length - 1 characters to delete.
                int back = s.Trigger.Length - 1;
                string template = s.Text;
                host.Post(delegate
                {
                    Input.Backspaces(back);
                    Input.TypeText(TextTemplate.Expand(template, DateTime.Now));
                });
                swallowUp[vk] = true;
                return true;
            }
            return false;
        }

        private char ToChar(int vk, uint scanCode, bool shift, IntPtr fg)
        {
            uint pid;
            uint tid = Native.GetWindowThreadProcessId(fg, out pid);
            IntPtr layout = Native.GetKeyboardLayout(tid);
            Array.Clear(keyState, 0, keyState.Length);
            if (shift)
            {
                keyState[VK.Shift] = 0x80;
                keyState[VK.LShift] = 0x80;
            }
            // Flag 4: don't change the keyboard state (keeps dead keys working).
            int n = Native.ToUnicodeEx((uint)vk, scanCode, keyState, charBuf, charBuf.Length, 4, layout);
            if (n != 1) return '\0';
            char c = charBuf[0];
            return c < ' ' ? '\0' : c;
        }

        internal static bool EndsWith(StringBuilder sb, string s)
        {
            if (sb.Length < s.Length) return false;
            int off = sb.Length - s.Length;
            for (int i = 0; i < s.Length; i++)
            {
                if (sb[off + i] != s[i]) return false;
            }
            return true;
        }
    }

    // While an admin window is in front, or a UAC prompt or the lock screen is up, Windows doesn't
    // show our hook any keys, and ignores the ones we send.
    internal static class OutOfReach
    {
        private static int ownLevel;

        public static bool Now()
        {
            IntPtr desktop = Native.OpenInputDesktop(0, false, Native.DESKTOP_READOBJECTS);
            if (desktop == IntPtr.Zero) return true; // UAC prompt or lock screen
            Native.CloseDesktop(desktop);
            return IsAbove(Native.GetForegroundWindow());
        }

        // The mouse also goes unseen over an admin window that isn't in front.
        public static bool Mouse()
        {
            Native.POINT p;
            return Now() || !Native.GetCursorPos(out p) || IsAbove(Native.WindowFromPoint(p));
        }

        private static bool IsAbove(IntPtr window)
        {
            if (window == IntPtr.Zero) return false; // just switching between windows
            uint pid;
            Native.GetWindowThreadProcessId(window, out pid);
            if (ownLevel == 0) ownLevel = Level((uint)System.Diagnostics.Process.GetCurrentProcess().Id);
            return Level(pid) > ownLevel;
        }

        // A process's integrity level: 0x2000 = normal rights, 0x3000 = admin, 0x4000 = Windows itself.
        // int.MaxValue if we aren't allowed to know (so it's above us); 0 if the process is gone.
        internal static int Level(uint pid)
        {
            IntPtr process = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (process == IntPtr.Zero) return Marshal.GetLastWin32Error() == Native.ERROR_ACCESS_DENIED ? int.MaxValue : 0;
            IntPtr token = IntPtr.Zero, info = Marshal.AllocHGlobal(256);
            try
            {
                int length;
                if (!Native.OpenProcessToken(process, Native.TOKEN_QUERY, out token)
                    || !Native.GetTokenInformation(token, Native.TokenIntegrityLevel, info, 256, out length)) return int.MaxValue;
                IntPtr sid = Marshal.ReadIntPtr(info); // its last number is the level
                byte count = Marshal.ReadByte(Native.GetSidSubAuthorityCount(sid));
                return Marshal.ReadInt32(Native.GetSidSubAuthority(sid, (uint)(count - 1)));
            }
            finally
            {
                Marshal.FreeHGlobal(info);
                if (token != IntPtr.Zero) Native.CloseHandle(token);
                Native.CloseHandle(process);
            }
        }
    }
}
