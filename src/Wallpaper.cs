using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace SuperHotKey
{
    // A wallpaper slideshow with its own picture folder per monitor (e.g. landscape pictures for
    // a landscape screen, portrait ones for a portrait screen). Pictures are shuffled and don't repeat until a
    // folder has been gone through. UI thread (COM).
    internal static class Wallpaper
    {
        private static Config config;
        private static readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private static readonly Dictionary<string, List<string>> bags = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Random random = new Random();
        private static readonly string[] extensions = { ".jpg", ".jpeg", ".png", ".bmp" };

        private static DateTime lastChange; // UTC

        // Holds the time of the last change, so "Change every: Day" also works on a PC that's
        // switched off every evening.
        private static string StampPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wallpaper-changed.txt"); }
        }

        static Wallpaper()
        {
            timer.Interval = 30000;
            timer.Tick += delegate
            {
                DateTime now = DateTime.UtcNow;
                if (lastChange > now) lastChange = now; // the clock was set back
                if (now - lastChange >= TimeSpan.FromMinutes(config.WallpaperMinutes)) Next(false);
            };
        }

        public static void Apply(Config c)
        {
            // Another setting changed: carry on with the same shuffle and timing.
            bool same = config != null && config.WallpaperSettings() == c.WallpaperSettings();
            config = c;
            if (same) return;
            bags.Clear();
            timer.Stop();
            if (c.WallpaperMinutes > 0 && c.WallpaperFolders.Count > 0)
            {
                if (lastChange == DateTime.MinValue) lastChange = ReadStamp();
                timer.Start();
            }
        }

        private static DateTime ReadStamp()
        {
            DateTime t;
            try
            {
                if (File.Exists(StampPath) && DateTime.TryParse(File.ReadAllText(StampPath), CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t)) return t;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            WriteStamp(); // none yet: count from now
            return lastChange;
        }

        private static void WriteStamp()
        {
            lastChange = DateTime.UtcNow;
            try { File.WriteAllText(StampPath, lastChange.ToString("s", CultureInfo.InvariantCulture) + "Z"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static bool HasFolders
        {
            get { return config != null && config.WallpaperFolders.Count > 0; }
        }

        // A new picture on every monitor that has a folder. notify: say so on screen.
        public static void Next(bool notify)
        {
            if (!HasFolders)
            {
                if (notify) TrayApp.Notify("No wallpaper folders yet: right-click the tray icon > Wallpaper");
                return;
            }
            WriteStamp();
            IDesktopWallpaper dw = null;
            int changed = 0;
            try
            {
                dw = (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")));
                List<Display> displays;
                using (new DpiScope()) displays = Displays.All();
                foreach (Display d in displays)
                {
                    string folder;
                    if (!config.WallpaperFolders.TryGetValue(d.Name, out folder) || string.IsNullOrEmpty(folder)) continue;
                    string picture = Pick(d.Name, Environment.ExpandEnvironmentVariables(folder));
                    if (picture == null) continue;
                    string id = WallpaperId(dw, d);
                    if (id == null) continue;
                    dw.SetWallpaper(id, picture);
                    changed++;
                }
            }
            catch (Exception e)
            {
                Log.Write("Changing the wallpaper failed: " + e.Message);
            }
            finally
            {
                if (dw != null) Marshal.ReleaseComObject(dw);
            }
            if (notify) TrayApp.Notify(changed > 0 ? "New wallpaper" : "No pictures found in the wallpaper folders");
        }

        // Windows' own name for a monitor in the wallpaper settings is its device path.
        private static string WallpaperId(IDesktopWallpaper dw, Display d)
        {
            uint count = dw.GetMonitorDevicePathCount();
            for (uint i = 0; i < count; i++)
            {
                string id = dw.GetMonitorDevicePathAt(i);
                if (id != null && d.DevicePath != null && id.Equals(d.DevicePath, StringComparison.OrdinalIgnoreCase)) return id;
            }
            return null;
        }

        private static string Pick(string model, string folder)
        {
            List<string> bag;
            if (!bags.TryGetValue(model, out bag) || bag.Count == 0)
            {
                bag = new List<string>();
                try
                {
                    foreach (string f in Directory.GetFiles(folder))
                    {
                        if (Array.IndexOf(extensions, Path.GetExtension(f).ToLowerInvariant()) >= 0) bag.Add(f);
                    }
                }
                catch (Exception e)
                {
                    Log.Write(string.Format("Wallpaper folder for {0} can't be read: {1}", model, e.Message));
                    return null;
                }
                bags[model] = bag;
            }
            if (bag.Count == 0) return null;
            int i = random.Next(bag.Count);
            string pick = bag[i];
            bag.RemoveAt(i);
            return pick;
        }

        // Only the methods used are declared; their order must match Windows'.
        [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDesktopWallpaper
        {
            void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorID, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);
            [return: MarshalAs(UnmanagedType.LPWStr)]
            string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorID);
            [return: MarshalAs(UnmanagedType.LPWStr)]
            string GetMonitorDevicePathAt(uint monitorIndex);
            uint GetMonitorDevicePathCount();
        }
    }
}
