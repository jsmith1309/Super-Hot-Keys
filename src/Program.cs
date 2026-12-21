using System;
using System.Threading;
using System.Windows.Forms;

namespace SuperHotKey
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            try { Native.SetProcessDPIAware(); }
            catch (Exception) { }

            bool created;
            using (Mutex mutex = new Mutex(true, @"Local\SuperHotKey.SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("SuperHotKey is already running. Look for its icon in the notification area.",
                        "SuperHotKey", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                {
                    Log.Write("UI error: " + e.Exception);
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
                {
                    Log.Write("Fatal error: " + e.ExceptionObject);
                };

                Log.Trace("SuperHotKey started");
                try
                {
                    Application.Run(new TrayApp());
                }
                catch (Exception e)
                {
                    Log.Write("Startup failed: " + e);
                    MessageBox.Show("SuperHotKey could not start:\r\n\r\n" + e.Message, "SuperHotKey",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                GC.KeepAlive(mutex);
            }
        }
    }
}
