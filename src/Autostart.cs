using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace SuperHotKey
{
    // "Start with Windows": a SuperHotKey.lnk shortcut in the user's Startup folder.
    // It starts SuperHotKey at logon with normal (not admin) rights. The shortcut itself is
    // the setting, so the tray checkbox always shows what will actually happen at logon.
    internal static class Autostart
    {
        public static string ShortcutPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "SuperHotKey.lnk"); }
        }

        private static string ExePath
        {
            get { return Assembly.GetExecutingAssembly().Location; }
        }

        public static bool IsEnabled
        {
            get { return File.Exists(ShortcutPath); }
        }

        // True if the shortcut points at this exe (false if the exe was moved since).
        public static bool PointsHere
        {
            get
            {
                string target = ReadTarget(ShortcutPath);
                return target != null && string.Equals(Path.GetFullPath(target), Path.GetFullPath(ExePath), StringComparison.OrdinalIgnoreCase);
            }
        }

        // UI thread only (COM).
        public static void Enable()
        {
            object shell = null, link = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                link = Invoke(shell, "CreateShortcut", BindingFlags.InvokeMethod, ShortcutPath);
                Invoke(link, "TargetPath", BindingFlags.SetProperty, ExePath);
                Invoke(link, "WorkingDirectory", BindingFlags.SetProperty, Path.GetDirectoryName(ExePath));
                Invoke(link, "Description", BindingFlags.SetProperty, "SuperHotKey: keyboard shortcuts");
                Invoke(link, "Save", BindingFlags.InvokeMethod);
            }
            finally
            {
                Release(link);
                Release(shell);
            }
        }

        public static void Disable()
        {
            if (File.Exists(ShortcutPath)) File.Delete(ShortcutPath);
        }

        private static string ReadTarget(string lnk)
        {
            if (!File.Exists(lnk)) return null;
            object shell = null, link = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                link = Invoke(shell, "CreateShortcut", BindingFlags.InvokeMethod, lnk);
                return (string)Invoke(link, "TargetPath", BindingFlags.GetProperty);
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                Release(link);
                Release(shell);
            }
        }

        private static object Invoke(object target, string name, BindingFlags kind, params object[] args)
        {
            return target.GetType().InvokeMember(name, kind, null, target, args);
        }

        private static void Release(object o)
        {
            if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o);
        }
    }
}
