using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace SuperHotKey
{
    // Sends keys, text and mouse buttons with SendInput. Safe to call from any thread except
    // the hook thread (the hook must return before Windows can deliver what we send).
    internal static class Input
    {
        // Marks our own events, for anyone debugging. The hook ignores every injected event anyway.
        public static readonly IntPtr Tag = new IntPtr(0x53484B);

        // Set when we release a modifier the user is still physically holding (so the hook
        // doesn't mistake the released state for a missed key-up). Cleared by the hook.
        public static readonly bool[] ReleasedByUs = new bool[256];

        private static readonly int[] modifierKeys = { VK.LCtrl, VK.RCtrl, VK.LAlt, VK.RAlt, VK.LWin, VK.RWin, VK.LShift, VK.RShift };

        private static Native.INPUT KeyInput(int vk, bool down)
        {
            Native.INPUT i = new Native.INPUT();
            i.type = Native.INPUT_KEYBOARD;
            i.u.ki.wVk = (ushort)vk;
            i.u.ki.wScan = (ushort)Native.MapVirtualKey((uint)vk, 0);
            i.u.ki.dwFlags = (down ? 0 : Native.KEYEVENTF_KEYUP) | (KeyNames.IsExtended(vk) ? Native.KEYEVENTF_EXTENDEDKEY : 0);
            i.u.ki.dwExtraInfo = Tag;
            return i;
        }

        private static Native.INPUT CharInput(char ch, bool down)
        {
            Native.INPUT i = new Native.INPUT();
            i.type = Native.INPUT_KEYBOARD;
            i.u.ki.wVk = 0;
            i.u.ki.wScan = ch;
            i.u.ki.dwFlags = Native.KEYEVENTF_UNICODE | (down ? 0 : Native.KEYEVENTF_KEYUP);
            i.u.ki.dwExtraInfo = Tag;
            return i;
        }

        private static void Send(List<Native.INPUT> list)
        {
            if (list.Count == 0) return;
            Native.INPUT[] arr = list.ToArray();
            Native.SendInput((uint)arr.Length, arr, Marshal.SizeOf(typeof(Native.INPUT)));
        }

        public static bool IsDown(int vk)
        {
            return (Native.GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        public static void Key(int vk, bool down)
        {
            List<Native.INPUT> list = new List<Native.INPUT>();
            list.Add(KeyInput(vk, down));
            Send(list);
        }

        public static void Tap(int vk)
        {
            List<Native.INPUT> list = new List<Native.INPUT>();
            list.Add(KeyInput(vk, true));
            list.Add(KeyInput(vk, false));
            Send(list);
        }

        // An unused key, pressed and released. Sent before Win or Alt is released after one of
        // our Win/Alt shortcuts, so Windows doesn't open the Start menu or the menu bar.
        public static void Mask()
        {
            Tap(VK.Mask);
        }

        // Lets go of Ctrl, Alt and Win (and Shift if asked) if the user is holding them, so
        // what we send isn't combined with them. They stay released until pressed again.
        private static void AddReleaseHeld(List<Native.INPUT> list, bool includeShift)
        {
            bool maskAdded = false;
            foreach (int vk in modifierKeys)
            {
                if (!includeShift && (vk == VK.LShift || vk == VK.RShift)) continue;
                if (!IsDown(vk)) continue;
                if (!maskAdded && (vk == VK.LAlt || vk == VK.RAlt || vk == VK.LWin || vk == VK.RWin))
                {
                    list.Add(KeyInput(VK.Mask, true));
                    list.Add(KeyInput(VK.Mask, false));
                    maskAdded = true;
                }
                list.Add(KeyInput(vk, false));
                ReleasedByUs[vk] = true;
            }
        }

        private static void AddCombo(List<Native.INPUT> list, int vk, int mods)
        {
            if ((mods & Mods.Ctrl) != 0) list.Add(KeyInput(VK.LCtrl, true));
            if ((mods & Mods.Alt) != 0) list.Add(KeyInput(VK.LAlt, true));
            if ((mods & Mods.Shift) != 0) list.Add(KeyInput(VK.LShift, true));
            if ((mods & Mods.Win) != 0) list.Add(KeyInput(VK.LWin, true));
            list.Add(KeyInput(vk, true));
            list.Add(KeyInput(vk, false));
            if ((mods & (Mods.Alt | Mods.Win)) != 0)
            {
                list.Add(KeyInput(VK.Mask, true));
                list.Add(KeyInput(VK.Mask, false));
            }
            if ((mods & Mods.Win) != 0) list.Add(KeyInput(VK.LWin, false));
            if ((mods & Mods.Shift) != 0) list.Add(KeyInput(VK.LShift, false));
            if ((mods & Mods.Alt) != 0) list.Add(KeyInput(VK.LAlt, false));
            if ((mods & Mods.Ctrl) != 0) list.Add(KeyInput(VK.LCtrl, false));
        }

        // Presses a key or combination on its own, without the modifiers the user is holding.
        public static void SendCombo(int vk, int mods)
        {
            List<Native.INPUT> list = new List<Native.INPUT>();
            AddReleaseHeld(list, true);
            AddCombo(list, vk, mods);
            Send(list);
        }

        // Ctrl+C, Ctrl+V and so on, whatever the user is holding.
        public static void CtrlTap(int vk)
        {
            List<Native.INPUT> list = new List<Native.INPUT>();
            bool ctrlHeld = IsDown(VK.LCtrl) || IsDown(VK.RCtrl);
            AddReleaseHeld(list, true);
            if (ctrlHeld) { ReleasedByUs[VK.LCtrl] = true; ReleasedByUs[VK.RCtrl] = true; }
            AddCombo(list, vk, Mods.Ctrl);
            Send(list);
        }

        // Types text exactly, whatever the keyboard layout. '\n' presses Enter, '\t' presses Tab.
        public static void TypeText(string text)
        {
            List<Native.INPUT> list = new List<Native.INPUT>();
            AddReleaseHeld(list, false);
            foreach (char ch in text)
            {
                if (ch == '\r') continue;
                if (ch == '\n') { list.Add(KeyInput(VK.Return, true)); list.Add(KeyInput(VK.Return, false)); }
                else if (ch == '\t') { list.Add(KeyInput(VK.Tab, true)); list.Add(KeyInput(VK.Tab, false)); }
                else { list.Add(CharInput(ch, true)); list.Add(CharInput(ch, false)); }
            }
            Send(list);
        }

        public static void Backspaces(int count)
        {
            List<Native.INPUT> list = new List<Native.INPUT>();
            for (int i = 0; i < count; i++)
            {
                list.Add(KeyInput(VK.Back, true));
                list.Add(KeyInput(VK.Back, false));
            }
            Send(list);
        }

        // right = false is the primary button, as the user sees it. SendInput works with the
        // physical buttons, so when "Swap primary and secondary buttons" is on in Windows'
        // mouse settings, the physical button is the other one. Checked on every click, so a
        // change of the setting takes effect at once.
        // Moves the pointer one pixel and back: counts as user input (wakes the displays).
        public static void NudgeMouse()
        {
            List<Native.INPUT> list = new List<Native.INPUT>();
            foreach (int dx in new int[] { 1, -1 })
            {
                Native.INPUT i = new Native.INPUT();
                i.type = Native.INPUT_MOUSE;
                i.u.mi.dx = dx;
                i.u.mi.dwFlags = 0x0001; // MOUSEEVENTF_MOVE (relative)
                i.u.mi.dwExtraInfo = Tag;
                list.Add(i);
            }
            Send(list);
        }

        public static void MouseButton(bool right, bool down)
        {
            if (Native.GetSystemMetrics(Native.SM_SWAPBUTTON) != 0) right = !right;
            Native.INPUT i = new Native.INPUT();
            i.type = Native.INPUT_MOUSE;
            if (right) i.u.mi.dwFlags = down ? Native.MOUSEEVENTF_RIGHTDOWN : Native.MOUSEEVENTF_RIGHTUP;
            else i.u.mi.dwFlags = down ? Native.MOUSEEVENTF_LEFTDOWN : Native.MOUSEEVENTF_LEFTUP;
            i.u.mi.dwExtraInfo = Tag;
            List<Native.INPUT> list = new List<Native.INPUT>();
            list.Add(i);
            Send(list);
        }
    }
}
