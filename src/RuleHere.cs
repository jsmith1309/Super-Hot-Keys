using System;
using System.Collections.Generic;

namespace SuperHotKey
{
    // "Always open this app here": writes the [app_rules] line for the active window. UI thread.
    internal static class RuleHere
    {
        private const int UndoMs = 10000;

        // The last press, which pressing again undoes.
        private static string app, before;      // before: the rule it had, null = none
        private static int at;

        public static void Press(IHost host, string keys)
        {
            IntPtr hwnd = Native.GetForegroundWindow();
            if (hwnd == IntPtr.Zero || WindowTools.IsShellWindow(hwnd)) return;
            string name = ProcessNames.OfWindow(hwnd), place, why = null;
            using (new DpiScope())
            {
                Display d = Displays.OfWindow(Displays.All(), hwnd);
                uint pid;
                Native.GetWindowThreadProcessId(hwnd, out pid);
                if (name == null || pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id || !WindowTools.IsNormalWindow(hwnd)) why = "This isn't an app's own window";
                else if (name == "applicationframehost") why = "Rules don't work for this kind of Store app";
                else if (FullScreen.Is(hwnd, d)) why = "It's full screen: leave that first";
                place = why != null ? null : PlaceOf(hwnd, d);
            }
            if (why != null) { TrayApp.Notify(why); return; }
            Set(host, name, place, keys, TrayApp.SettingsPath, Environment.TickCount);
        }

        internal static void Set(IHost host, string name, string place, string keys, string path, int now)
        {
            AppRule rule = host.Settings.AppRules.Find(delegate(AppRule r) { return r.App == name; });
            string old = rule == null ? null : rule.Text;
            bool again = app == name && unchecked(now - at) < UndoMs;
            string said;
            if (old == place && !again)
            {
                app = name;
                before = null;
                at = now;
                TrayApp.Notify(string.Format("{0} already always opens here ({1}). Press {2} again to remove the rule", name, place, keys));
                return;
            }
            if (old == place)
            {
                if (!Write(path, name, before)) return;
                said = before == null ? name + ": rule removed" : string.Format("{0}: back to {1}", name, before);
                app = null;
            }
            else
            {
                if (!Write(path, name, place)) return;
                said = string.Format("{0} always opens here now: {1}{2}. Press {3} again to undo", name, place, old == null ? "" : " (was " + old + ")", keys);
                app = name;
                before = old;
                at = now;
            }
            host.Reload();
            Log.Write("app rule: " + said);
            TrayApp.Notify(said);
        }

        // place: null removes the rule.
        private static bool Write(string path, string name, string place)
        {
            return TrayApp.Saved(delegate { IniWriter.SetRule(path, name, place); });
        }

        // Call inside a DpiScope.
        internal static string PlaceOf(IntPtr hwnd, Display d)
        {
            string slot;
            SnapSlot s = Snapper.SlotOf(hwnd);
            if (Native.IsZoomed(hwnd)) slot = "full";
            else if (s != null && s.Text != null && !s.Full && Snapper.IsIn(hwnd, s, d)) slot = s.Text;
            else slot = SnapSlot.Describe(Snapper.FrameOf(hwnd), d.Work);
            return "monitor " + d.Number + " " + slot;
        }
    }
}
