using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Hopkey.App.Infrastructure;
using Hopkey.App.Launcher;
using Hopkey.Core.Config;
using Hopkey.Core.History;
using Hopkey.Core.Search;
using Hopkey.Core.Util;

namespace Hopkey.App.Favorites;

/// <summary>
/// Owns the desktop floating ball and the favorites panel: shows/hides the ball from settings, hides it while a game or
/// fullscreen app is in front, opens the panel from the ball, tray or hotkey, and adds files dropped on the ball.
/// Windows are created lazily on first use.
/// </summary>
public sealed class FavoritesPanelService
{
    private readonly SettingsStore _settings;
    private readonly HistoryStore _history;
    private readonly Func<IconCache> _icons;
    private readonly Func<ActionExecutor> _executor;
    private readonly Dispatcher _ui;
    private FloatingBallWindow? _ball;
    private FavoritesPanelWindow? _panel;
    private FavoritesPanelViewModel? _vm;
    private bool _blocked;
    private IntPtr _blockingHwnd;

    /// <summary>Open settings on the favorites page.</summary>
    public event Action? SettingsRequested;
    /// <summary>Ball shown/hidden by the user (tray text follows).</summary>
    public event Action<bool>? BallStateChanged;
    /// <summary>A short notice for the tray balloon (e.g. "added to favorites").</summary>
    public event Action<string>? Notice;

    public FavoritesPanelService(SettingsStore settings, HistoryStore history, Func<IconCache> icons, Func<ActionExecutor> executor, Dispatcher ui)
    {
        _settings = settings;
        _history = history;
        _icons = icons;
        _executor = executor;
        _ui = ui;
    }

    public bool BallEnabled => _settings.Current.FavoritesPanel.BallEnabled;

    /// <summary>Settings changed (or startup): show/hide/update the ball and the panel's grid.</summary>
    public void Apply(FavoritesPanelSettings s)
    {
        if (s.BallEnabled && !_blocked)
        {
            if (_ball == null)
            {
                _ball = new FloatingBallWindow(_settings);
                _ball.Clicked += TogglePanel;
                _ball.SettingsRequested += () => SettingsRequested?.Invoke();
                _ball.FilesDropped += AddFavorites;
            }
            _ball.ApplySettings(s);
            _ball.ShowBall();
            // The ball may have been dragged onto / off the monitor with a fullscreen window.
            if (_blockingHwnd != IntPtr.Zero && OnBallMonitor(_blockingHwnd)) { _blocked = true; _ball.Hide(); }
        }
        else _ball?.Hide();
        _vm?.SetGrid(s.Columns, s.Rows);
        BallStateChanged?.Invoke(s.BallEnabled);
    }

    public void ToggleBall() => _settings.Update(x => x.FavoritesPanel.BallEnabled = !x.FavoritesPanel.BallEnabled);

    /// <summary>
    /// Game / fullscreen app in front: the topmost ball must not cover it. Only when it's on the ball's monitor:
    /// a fullscreen video on the other screen often becomes the foreground window when a window is closed.
    /// </summary>
    public void SetBlocked(bool blocked, IntPtr window)
    {
        _blockingHwnd = blocked ? window : IntPtr.Zero;
        bool hide = blocked && OnBallMonitor(window);
        if (_blocked == hide) return;
        _blocked = hide;
        if (hide) { _ball?.Hide(); _panel?.HidePanel(); }
        else Apply(_settings.Current.FavoritesPanel);
    }

    private bool OnBallMonitor(IntPtr window)
    {
        if (window == IntPtr.Zero || _ball == null) return window != IntPtr.Zero;
        var ballHwnd = new WindowInteropHelper(_ball).Handle;
        if (ballHwnd == IntPtr.Zero) return true;
        const uint nearest = Hopkey.Core.Native.User32.MONITOR_DEFAULTTONEAREST;
        return Hopkey.Core.Native.User32.MonitorFromWindow(window, nearest) == Hopkey.Core.Native.User32.MonitorFromWindow(ballHwnd, nearest);
    }

    /// <summary>Favorites list changed elsewhere (launcher, settings): refresh an open panel.</summary>
    public void OnFavoritesChanged()
    {
        if (_panel is { IsShown: true }) Reload();
    }

    public void TogglePanel()
    {
        EnsurePanel();
        if (_panel!.IsShown) _panel.HidePanel();
        else ShowPanel();
    }

    public void ShowPanel()
    {
        EnsurePanel();
        Reload();
        _panel!.ShowPanel();
    }

    public void HidePanel() => _panel?.HidePanel();

    public void OnExternalForeground(IntPtr hwnd) => _panel?.OnExternalForeground(hwnd);

    private void Reload()
    {
        var s = _settings.Current;
        _vm!.SetGrid(s.FavoritesPanel.Columns, s.FavoritesPanel.Rows);
        // 48 DIP icons at the scale of the monitor the cursor is on (the panel opens there).
        User32Cursor.GetScale(out double scale);
        _vm.Load(s.Favorites, (int)Math.Round(48 * scale));
    }

    private void EnsurePanel()
    {
        if (_panel != null) return;
        _vm = new FavoritesPanelViewModel(_icons(), _ui);
        _panel = new FavoritesPanelWindow(_vm, _executor(),
            r => r.Path != null && _history.HasUsage(r.Path),
            r => r.Path != null && _history.IsHidden(r.Path));
        _panel.SettingsRequested += () => SettingsRequested?.Invoke();
        _panel.GridSizeRequested += (c, r) => _settings.Update(x => { x.FavoritesPanel.Columns = c; x.FavoritesPanel.Rows = r; });
        _panel.ReloadRequested += () => { if (_panel.IsShown) { Reload(); _panel.ShowPanel(); } };
    }

    private void AddFavorites(string[] paths)
    {
        var added = new List<string>();
        _settings.Update(s =>
        {
            foreach (var raw in paths)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                var p = PathUtil.TrimEndSeparator(raw);
                if (s.Favorites.Exists(f => PathUtil.Equal(f.Path, p))) continue;
                s.Favorites.Add(new FavoriteItem(p));
                added.Add(PathUtil.GetDisplayName(p));
            }
        });
        if (added.Count > 0)
            Notice?.Invoke(LocalizationManager.F("Fav.Added", added.Count == 1 ? added[0] : $"{added[0]} … (+{added.Count - 1})"));
        if (_panel is { IsShown: true }) Reload();
    }

    public void Dispose()
    {
        try { _ball?.Close(); } catch { }
        try { _panel?.Close(); } catch { }
    }
}

internal static class User32Cursor
{
    [System.Runtime.InteropServices.DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    public static void GetScale(out double scale)
    {
        Hopkey.Core.Native.User32.GetCursorPos(out var p);
        var m = Hopkey.Core.Native.User32.MonitorFromPoint(p, Hopkey.Core.Native.User32.MONITOR_DEFAULTTONEAREST);
        scale = GetDpiForMonitor(m, 0, out uint dpi, out _) == 0 ? dpi / 96.0 : 1.0;
    }
}
