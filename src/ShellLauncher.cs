using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace SuperHotKey
{
    // Starts programs with the user's normal rights even when SuperHotKey runs as admin.
    //
    // SuperHotKey runs elevated so its shortcuts also work in admin windows. A program it
    // starts directly would be elevated too (Chrome warns about that, and it's unsafe), so
    // instead we ask the desktop's Explorer, which runs with normal rights, to start it:
    // ShellWindows -> desktop -> its shell view -> Shell.Application.ShellExecute.
    // UI thread only (COM, STA).
    internal static class ShellLauncher
    {
        public static readonly bool IsElevated = CheckElevated();

        private static bool CheckElevated()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception)
            {
                return false;
            }
        }

        // Returns false if Explorer couldn't be asked (e.g. Explorer isn't running).
        public static bool TryStart(string file, string arguments, int show)
        {
            object shellWindowsObj = null, desktop = null, browserObj = null, viewDisp = null, app = null;
            IShellView view = null;
            try
            {
                Type t = Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")); // ShellWindows
                shellWindowsObj = Activator.CreateInstance(t);
                IShellWindows shellWindows = (IShellWindows)shellWindowsObj;

                object loc = 0;          // CSIDL_DESKTOP
                object root = null;      // VT_EMPTY
                int hwnd;
                desktop = shellWindows.FindWindowSW(ref loc, ref root, 8 /* SWC_DESKTOP */, out hwnd, 1 /* SWFO_NEEDDISPATCH */);
                if (desktop == null) return false;

                Guid sidTopLevelBrowser = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
                Guid iidShellBrowser = typeof(IShellBrowser).GUID;
                if (((IServiceProvider)desktop).QueryService(ref sidTopLevelBrowser, ref iidShellBrowser, out browserObj) != 0 || browserObj == null)
                    return false;

                view = ((IShellBrowser)browserObj).QueryActiveShellView();
                Guid iidDispatch = new Guid("00020400-0000-0000-C000-000000000046");
                if (view.GetItemObject(0 /* SVGIO_BACKGROUND */, ref iidDispatch, out viewDisp) != 0 || viewDisp == null)
                    return false;

                // IShellFolderViewDual.Application -> IShellDispatch2.ShellExecute(file, args, dir, verb, show)
                app = viewDisp.GetType().InvokeMember("Application", BindingFlags.GetProperty, null, viewDisp, null);
                app.GetType().InvokeMember("ShellExecute", BindingFlags.InvokeMethod, null, app,
                    new object[] { file, arguments ?? "", "", "open", show });
                return true;
            }
            catch (Exception e)
            {
                Log.Write("Starting through Explorer failed: " + e.Message);
                return false;
            }
            finally
            {
                Release(app);
                Release(viewDisp);
                Release(view);
                Release(browserObj);
                Release(desktop);
                Release(shellWindowsObj);
            }
        }

        private static void Release(object o)
        {
            if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o);
        }

        // ---- COM interfaces. Only the slot order matters for the methods we never call. ----

        [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
        private interface IShellWindows
        {
            void _Count();
            void _Item();
            void _NewEnum();
            void _Register();
            void _RegisterPending();
            void _Revoke();
            void _OnNavigate();
            void _OnActivated();
            [return: MarshalAs(UnmanagedType.IDispatch)]
            object FindWindowSW(ref object pvarloc, ref object pvarlocRoot, int swClass, out int phwnd, int swfwOptions);
        }

        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IServiceProvider
        {
            [PreserveSig]
            int QueryService(ref Guid guidService, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppvObject);
        }

        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellBrowser
        {
            void _GetWindow();
            void _ContextSensitiveHelp();
            void _InsertMenusSB();
            void _SetMenuSB();
            void _RemoveMenusSB();
            void _SetStatusTextSB();
            void _EnableModelessSB();
            void _TranslateAcceleratorSB();
            void _BrowseObject();
            void _GetViewStateStream();
            void _GetControlWindow();
            void _SendControlMsg();
            IShellView QueryActiveShellView();
        }

        [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellView
        {
            void _GetWindow();
            void _ContextSensitiveHelp();
            void _TranslateAccelerator();
            void _EnableModeless();
            void _UIActivate();
            void _Refresh();
            void _CreateViewWindow();
            void _DestroyViewWindow();
            void _GetCurrentInfo();
            void _AddPropertySheetPages();
            void _SaveViewState();
            void _SelectItem();
            [PreserveSig]
            int GetItemObject(uint uItem, ref Guid riid, [MarshalAs(UnmanagedType.IDispatch)] out object ppv);
        }
    }
}
