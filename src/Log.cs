using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;

namespace SuperHotKey
{
    // Problems go to SuperHotKey.log next to the exe. When it gets big it becomes
    // SuperHotKey.old.log, replacing the one before.
    internal static class Log
    {
        private static readonly object gate = new object();

        public static string PathName
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SuperHotKey.log"); }
        }

        // A trail of what ran (e.g. "Caps+S -> swap_windows"), written by a background thread so
        // the keyboard hook never waits on the disk. If SuperHotKey ever crashes, the last lines
        // say what it was doing. Never includes typed text.
        private static readonly BlockingCollection<string> trail = new BlockingCollection<string>();
        private static Thread trailWriter;

        public static void Trace(string message)
        {
            if (trailWriter == null)
            {
                lock (gate)
                {
                    if (trailWriter == null)
                    {
                        trailWriter = new Thread(delegate()
                        {
                            foreach (string m in trail.GetConsumingEnumerable()) Write(m);
                        });
                        trailWriter.Name = "Log";
                        trailWriter.IsBackground = true;
                        trailWriter.Start();
                    }
                }
            }
            try { trail.Add(message); }
            catch (InvalidOperationException) { }
        }

        public static void Write(string message)
        {
            try
            {
                lock (gate)
                {
                    FileInfo fi = new FileInfo(PathName);
                    if (fi.Exists && fi.Length > 512 * 1024)
                    {
                        string old = Path.ChangeExtension(PathName, ".old.log");
                        File.Delete(old);
                        fi.MoveTo(old);
                    }
                    File.AppendAllText(PathName, string.Format("{0:yyyy-MM-dd HH:mm:ss}  {1}\r\n", DateTime.Now, message), Encoding.UTF8);
                }
            }
            catch (Exception)
            {
                // logging must never break anything
            }
        }
    }

    // Runs input work (SendInput calls) in order on one background thread.
    // The hook queues here, so a busy UI thread never delays a mouse button or a key.
    internal sealed class InputQueue
    {
        private readonly BlockingCollection<Action> queue = new BlockingCollection<Action>();
        private readonly Thread thread;

        public InputQueue()
        {
            thread = new Thread(Loop);
            thread.Name = "Input";
            thread.IsBackground = true;
            thread.Priority = ThreadPriority.AboveNormal;
            thread.Start();
        }

        private void Loop()
        {
            foreach (Action a in queue.GetConsumingEnumerable())
            {
                try
                {
                    a();
                }
                catch (Exception e)
                {
                    Log.Write("Input error: " + e);
                }
            }
        }

        public void Post(Action a)
        {
            try
            {
                queue.Add(a);
            }
            catch (InvalidOperationException)
            {
                // shutting down
            }
        }

        public void Stop()
        {
            queue.CompleteAdding();
            thread.Join(1000);
        }
    }
}
