using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace SuperHotKey
{
    // [scene: NAME]: several actions run by one shortcut, one per line.
    internal sealed class Scene
    {
        public string Name;
        public int Line;
        public readonly List<Binding> Steps = new List<Binding>();
    }

    // Runs a scene. UI thread.
    internal static class Scenes
    {
        // These need a key that's held down, or change the settings the scene is read from.
        public static readonly string[] NotInScenes = { "mouse_key", "remap", "scene", "reload" };

        private static List<string> messages; // not null while a scene runs

        public static bool Running
        {
            get { return messages != null; }
        }

        // While a scene runs, its actions' messages are shown together at the end.
        public static bool Collect(string text)
        {
            if (messages == null) return false;
            messages.Add(text);
            return true;
        }

        public static void Run(IHost host, string name, string combo)
        {
            Scene scene = host.Settings.FindScene(name);
            if (scene == null || Running) return;
            List<string> said = messages = new List<string>();
            try
            {
                Direct direct = new Direct(host);
                foreach (Binding step in scene.Steps)
                {
                    Binding b = new Binding();
                    b.Action = step.Action;
                    b.Args = step.Args;
                    b.Data = step.Data;
                    b.Def = step.Def;
                    b.Combo = combo; // for messages like "press ... again"
                    try
                    {
                        b.Def.Run(direct, b, Phase.Down);
                    }
                    catch (Exception e)
                    {
                        // The other steps still run.
                        Log.Write(string.Format("scene {0}: {1} failed: {2}", scene.Name, step.Action, e));
                        messages.Add(step.Action + " failed: " + e.Message);
                    }
                }
            }
            finally
            {
                messages = null;
            }
            said.Insert(0, scene.Name);
            TrayApp.Notify(string.Join("\r\n", said.ToArray()));
        }

        // The app itself, except that work for the UI thread runs at once: one step after the other.
        private sealed class Direct : IHost
        {
            private readonly IHost host;

            public Direct(IHost host) { this.host = host; }
            public void Post(Action work) { host.Post(work); }
            public void Ui(Action work) { work(); }
            public void TogglePause() { host.TogglePause(); }
            public void Reload() { host.Reload(); }
            public void KeepAwake(int minutes) { host.KeepAwake(minutes); }
            public void ShowPopup(ContextMenuStrip menu) { host.ShowPopup(menu); }
            public void ShowInfoList(string name) { host.ShowInfoList(name); }
            public Config Settings { get { return host.Settings; } }
            public void ToggleEyeBreaks() { host.ToggleEyeBreaks(); }
        }
    }
}
