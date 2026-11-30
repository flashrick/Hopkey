using System.Runtime.InteropServices;
using Hopkey.Core.Config;
using Hopkey.Core.Native;
using Hopkey.Core.Util;
using Microsoft.Win32;

namespace Hopkey.App.Hooks;

/// <summary>
/// Decides whether the foreground window is a game (or fullscreen), so launcher hotkeys stay out of the way.
/// Signals: the user's own program list; Windows' game list (Game Bar's GameConfigStore); store/engine path rules;
/// exclusive D3D fullscreen; any top-level window that covers its whole monitor (borderless fullscreen).
/// Called on the UI thread; per-process results are cached.
/// </summary>
public sealed class GameGuard
{
    private volatile bool _games = true, _fullscreen = true;
    private volatile string[] _listed = Array.Empty<string>();

    private readonly object _lock = new();
    private readonly Dictionary<uint, (string? Path, bool IsGame)> _byPid = new();
    private HashSet<string>? _windowsGames;
    private long _windowsGamesAt;

    public void Apply(HotkeySettings s)
    {
        _games = s.DisableInGames;
        _fullscreen = s.DisableInFullscreen;
        _listed = s.DisabledProcesses.ToArray();
    }

    public bool Enabled => _games || _fullscreen || _listed.Length > 0;

    /// <summary>True when launcher hotkeys should be ignored for this foreground window.</summary>
    public bool ShouldBlock(IntPtr fg, out string reason)
    {
        reason = "";
        if (!Enabled || fg == IntPtr.Zero) return false;
        var root = User32.GetAncestor(fg, User32.GA_ROOT);
        if (root != IntPtr.Zero) fg = root;
        if (IsShellWindow(fg)) return false;

        uint pid = User32.GetProcessId(fg);
        if (pid == 0 || pid == (uint)Environment.ProcessId) return false;
        var (path, isGame) = Lookup(pid);

        if (_listed.Length > 0 && GameHeuristics.IsListed(path == null ? null : Path.GetFileName(path), _listed))
        { reason = "listed"; return true; }
        if (_games && isGame) { reason = "game"; return true; }
        if (_fullscreen && IsFullscreen(fg)) { reason = "fullscreen"; return true; }
        return false;
    }

    public bool ShouldBlockForeground(out string reason) => ShouldBlock(User32.GetForegroundWindow(), out reason);

    private (string? Path, bool IsGame) Lookup(uint pid)
    {
        lock (_lock)
        {
            if (_byPid.TryGetValue(pid, out var hit)) return hit;
        }
        var path = Kernel32.GetProcessImagePath(pid);
        bool game = path != null && (GameHeuristics.IsGamePath(path) || IsWindowsKnownGame(path));
        lock (_lock)
        {
            if (_byPid.Count > 256) _byPid.Clear(); // pids get reused; keep the cache small and fresh
            _byPid[pid] = (path, game);
        }
        return (path, game);
    }

    /// <summary>Exe paths Windows has matched as games (Game Bar / Game Mode). Re-read every 10 minutes.</summary>
    private bool IsWindowsKnownGame(string path)
    {
        long now = Environment.TickCount64;
        var set = _windowsGames;
        if (set == null || now - _windowsGamesAt > 10 * 60_000)
        {
            set = LoadWindowsGames();
            _windowsGames = set;
            _windowsGamesAt = now;
        }
        return set.Contains(path);
    }

    private static HashSet<string> LoadWindowsGames()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children");
            if (root == null) return set;
            foreach (var name in root.GetSubKeyNames())
            {
                using var k = root.OpenSubKey(name);
                if (k?.GetValue("MatchedExeFullPath") is string p && p.Length > 0) set.Add(p);
            }
        }
        catch (Exception ex) { Logger.Warn($"Reading GameConfigStore failed: {ex.Message}"); }
        return set;
    }

    private static bool IsShellWindow(IntPtr hwnd)
    {
        if (hwnd == User32.GetShellWindow() || hwnd == User32.GetDesktopWindow()) return true;
        var cls = User32.GetClassName(hwnd);
        return cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
    }

    private static bool IsFullscreen(IntPtr hwnd)
    {
        // Exclusive fullscreen (D3D) — the foreground window rect can be stale for these.
        if (SHQueryUserNotificationState(out int state) == 0 && state == QUNS_RUNNING_D3D_FULL_SCREEN) return true;
        if (!User32.GetWindowRect(hwnd, out var r)) return false;
        // A normal maximized window also covers the monitor when the taskbar auto-hides: not fullscreen.
        long style = User32.GetWindowLongPtr(hwnd, User32.GWL_STYLE).ToInt64();
        if (User32.IsZoomed(hwnd) && (style & (User32.WS_CAPTION | User32.WS_THICKFRAME)) != 0) return false;
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!User32.GetMonitorInfo(User32.MonitorFromWindow(hwnd, User32.MONITOR_DEFAULTTONEAREST), ref mi)) return false;
        return GameHeuristics.CoversMonitor(r, mi.rcMonitor);
    }

    private const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);
}
