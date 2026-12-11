using System.Reflection;
using System.Runtime.InteropServices;
using Hopkey.Core.Util;

namespace Hopkey.Core.Native;

/// <summary>
/// Launches files as the signed-in user even when Hopkey runs elevated: the request is handed to the desktop's
/// Explorer (IShellDispatch2.ShellExecute through the desktop folder view), so the new process gets Explorer's
/// normal, non-elevated token. Not elevated → plain ShellExecuteEx. Call on an STA thread (the UI thread).
/// </summary>
public static class UnelevatedShell
{
    private const int SWC_DESKTOP = 8, SWFO_NEEDDISPATCH = 1, SVGIO_BACKGROUND = 0, SW_SHOWNORMAL = 1;
    private static readonly Guid CLSID_ShellWindows = new("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
    private static readonly Guid SID_STopLevelBrowser = new("4C96BE40-915C-11CF-99D3-00AA004AE837");
    private static readonly Guid IID_IShellBrowser = new("000214E2-0000-0000-C000-000000000046");
    private static readonly Guid IID_IDispatch = new("00020400-0000-0000-C000-000000000046");

    /// <summary>Tests only: force the Explorer hand-off even when not elevated.</summary>
    internal static bool ForceExplorer;

    /// <summary>
    /// Open <paramref name="file"/> (document, program, folder, URL) without elevation. If Hopkey is elevated and the
    /// desktop shell can't take the request (no Explorer shell), falls back to a direct, elevated launch.
    /// Throws <see cref="System.ComponentModel.Win32Exception"/> like <see cref="Shell32.ShellExecute"/> on the direct path.
    /// </summary>
    public static bool Open(string file, string? args = null, string? dir = null)
    {
        if (!ElevationHelper.IsSelfElevated && !ForceExplorer) return Shell32.ShellExecute(file, args, null, dir);
        if (TryViaExplorer(file, args, dir, out var why)) return true;
        Logger.Warn($"Non-elevated launch unavailable ({why}); starting elevated: {file}");
        return Shell32.ShellExecute(file, args, null, dir);
    }

    internal static bool TryViaExplorer(string file, string? args, string? dir, out string? failure, bool hidden = false)
    {
        failure = null;
        object? windows = null, desktop = null, view = null, folderView = null, app = null;
        IShellBrowser? browser = null;
        try
        {
            var type = Type.GetTypeFromCLSID(CLSID_ShellWindows, throwOnError: false);
            if (type == null) { failure = "ShellWindows not registered"; return false; }
            windows = Activator.CreateInstance(type);
            object? loc = null, root = null;
            desktop = ((IShellWindows)windows!).FindWindowSW(ref loc, ref root, SWC_DESKTOP, out int desktopHwnd, SWFO_NEEDDISPATCH);
            if (desktop == null) { failure = "no desktop window"; return false; }
            if (!hidden) PassForegroundRights(desktopHwnd);
            var sid = SID_STopLevelBrowser;
            var iid = IID_IShellBrowser;
            ((IServiceProvider)desktop).QueryService(ref sid, ref iid, out var b);
            browser = (IShellBrowser)b;
            view = browser.QueryActiveShellView();
            var idisp = IID_IDispatch;
            folderView = ((IShellView)view).GetItemObject(SVGIO_BACKGROUND, ref idisp);
            app = folderView.GetType().InvokeMember("Application", BindingFlags.GetProperty, null, folderView, null);
            if (app == null) { failure = "no Shell.Application"; return false; }
            app.GetType().InvokeMember("ShellExecute", BindingFlags.InvokeMethod, null, app,
                new object[] { file, args ?? "", dir ?? "", "", hidden ? 0 : SW_SHOWNORMAL });
            return true;
        }
        catch (Exception ex)
        {
            failure = ex.GetType().Name + ": " + ex.Message;
            return false;
        }
        finally
        {
            foreach (var o in new[] { app, folderView, view, browser, desktop, windows })
                if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o);
        }
    }

    /// <summary>
    /// Explorer, not Hopkey, starts the process, and Explorer isn't the foreground process, so Windows' foreground lock
    /// would keep the new window behind (taskbar flash only). While Hopkey still owns the foreground, hand the right on:
    /// to Explorer itself, and to any process (ASFW_ANY) so the program Explorer starts may activate its first window.
    /// Windows revokes the grant on the user's next input, so it can't be abused later.
    /// </summary>
    private static void PassForegroundRights(int desktopHwnd)
    {
        const int ASFW_ANY = -1;
        if (desktopHwnd != 0)
        {
            User32.GetWindowThreadProcessId((IntPtr)desktopHwnd, out uint pid);
            if (pid != 0) User32.AllowSetForegroundWindow((int)pid);
        }
        User32.AllowSetForegroundWindow(ASFW_ANY);
    }

    // ------------------------------------------------------------------ COM interfaces (vtable order matters)

    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IShellWindows
    {
        void _Count(); void _Item(); void _NewEnum(); void _Register(); void _RegisterPending(); void _Revoke();
        void _OnNavigate(); void _OnActivated();
        [return: MarshalAs(UnmanagedType.IDispatch)]
        object FindWindowSW([In, MarshalAs(UnmanagedType.Struct)] ref object? pvarLoc, [In, MarshalAs(UnmanagedType.Struct)] ref object? pvarLocRoot,
            int swClass, out int phwnd, int swfwOptions);
    }

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IServiceProvider
    {
        void QueryService(ref Guid guidService, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object ppvObject);
    }

    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellBrowser
    {
        void _GetWindow(); void _ContextSensitiveHelp(); void _InsertMenusSB(); void _SetMenuSB(); void _RemoveMenusSB();
        void _SetStatusTextSB(); void _EnableModelessSB(); void _TranslateAcceleratorSB(); void _BrowseObject();
        void _GetViewStateStream(); void _GetControlWindow(); void _SendControlMsg();
        [return: MarshalAs(UnmanagedType.Interface)]
        object QueryActiveShellView();
    }

    [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellView
    {
        void _GetWindow(); void _ContextSensitiveHelp(); void _TranslateAccelerator(); void _EnableModeless(); void _UIActivate();
        void _Refresh(); void _CreateViewWindow(); void _DestroyViewWindow(); void _GetCurrentInfo(); void _AddPropertySheetPages();
        void _SaveViewState(); void _SelectItem();
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object GetItemObject(uint uItem, ref Guid riid);
    }
}
