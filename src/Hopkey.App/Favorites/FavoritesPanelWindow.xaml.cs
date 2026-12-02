using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Hopkey.App.Infrastructure;
using Hopkey.App.Launcher;
using Hopkey.Core.Native;
using Hopkey.Core.Search;
using Hopkey.Core.Util;

namespace Hopkey.App.Favorites;

/// <summary>
/// The favorites panel: centred on the cursor's monitor, with the file-type window attached to its left (right when
/// there's no room). Hides on click-away like the launcher. Single click on a tile opens it.
/// </summary>
public partial class FavoritesPanelWindow : Window
{
    private readonly FavoritesPanelViewModel _vm;
    private readonly ActionExecutor _executor;
    private readonly Func<SearchResult, bool> _isInHistory;
    private readonly Func<SearchResult, bool> _isHiddenFromHistory;
    private readonly FileTypeWindow _types;
    private IntPtr _hwnd;
    private bool _visible;
    private int _suppressHide;
    private long _showStart;

    public event Action? SettingsRequested;
    public event Action<int, int>? GridSizeRequested;
    /// <summary>Favorites may have changed (action menu): reload.</summary>
    public event Action? ReloadRequested;

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    public bool IsShown => _visible;

    public FavoritesPanelWindow(FavoritesPanelViewModel vm, ActionExecutor executor,
        Func<SearchResult, bool> isInHistory, Func<SearchResult, bool> isHiddenFromHistory)
    {
        _vm = vm;
        _executor = executor;
        _isInHistory = isInHistory;
        _isHiddenFromHistory = isHiddenFromHistory;
        DataContext = vm;
        InitializeComponent();
        _types = new FileTypeWindow(vm);

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            long ex = User32.GetWindowLongPtr(_hwnd, User32.GWL_EXSTYLE).ToInt64();
            ex |= User32.WS_EX_TOOLWINDOW;
            User32.SetWindowLongPtr(_hwnd, User32.GWL_EXSTYLE, new IntPtr(ex));
            Dwmapi.SetRoundCorners(_hwnd);
            Dwmapi.EnableShadow(_hwnd);
            if (!Dwmapi.IsWin11) BorderThickness = new Thickness(1);
            ThemeManager.ApplyWindowChrome(this);
        };
        Deactivated += (_, _) =>
        {
            if (!_visible || _suppressHide > 0) return;
            // Windows may hand the foreground back right after a hook-triggered show: take it back once.
            if (System.Diagnostics.Stopwatch.GetElapsedTime(_showStart).TotalMilliseconds < 300)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (_visible) { ForegroundHelper.Activate(_hwnd); Activate(); FilterBox.Focus(); } });
                return;
            }
            HidePanel();
        };
        PreviewKeyDown += OnPreviewKeyDown;
        vm.PropertyChanged += OnVmChanged;
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(FavoritesPanelViewModel.SelectedIndex):
                if (_vm.Selected != null) TileList.ScrollIntoView(_vm.Selected);
                break;
            case nameof(FavoritesPanelViewModel.WindowWidth):
            case nameof(FavoritesPanelViewModel.WindowHeight):
                if (_visible) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, Position);
                break;
        }
    }

    // ------------------------------------------------------------------ show / hide

    private static readonly DoubleAnimation s_fade = Frozen(new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(110))
        { EasingFunction = Frozen(new CubicEase { EasingMode = EasingMode.EaseOut }) });
    private static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }

    public void Toggle()
    {
        if (_visible) HidePanel(); else ShowPanel();
    }

    public void ShowPanel()
    {
        _showStart = PerfLog.Start();
        new WindowInteropHelper(this).EnsureHandle();
        if (!IsVisible) Show();
        Position();
        _visible = true;
        if (!_types.IsVisible && !_vm.IsEmpty)
        {
            _types.Owner = this;
            _types.Show();
            Position();
        }
        else if (_vm.IsEmpty) _types.Hide();
        _types.ScrollSelectedIntoView();
        if (SystemParameters.ClientAreaAnimation) Root.BeginAnimation(OpacityProperty, s_fade);
        ForegroundHelper.Activate(_hwnd);
        Activate();
        FilterBox.Focus();
        Keyboard.Focus(FilterBox);
        GetScroller()?.ScrollToTop();
    }

    public void HidePanel()
    {
        if (!_visible) return;
        _visible = false;
        _types.Hide();
        Hide();
    }

    /// <summary>Another process's window came to the foreground (WinEvent backstop for click-away).</summary>
    public void OnExternalForeground(IntPtr hwnd)
    {
        if (!_visible || _suppressHide > 0 || hwnd == _hwnd) return;
        if (System.Diagnostics.Stopwatch.GetElapsedTime(_showStart).TotalMilliseconds < 300) return;
        HidePanel();
    }

    /// <summary>Centre on the cursor's monitor; the type window goes left of the panel, or right if there's no room.</summary>
    private void Position()
    {
        User32.GetCursorPos(out var p);
        var monitor = User32.MonitorFromPoint(p, User32.MONITOR_DEFAULTTONEAREST);
        var work = User32.GetMonitorWorkArea(monitor);
        double scale = GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0 ? dpi / 96.0 : 1.0;
        // Shrink the grid if it can't fit 90% of the work area (big grid on a small or high-scale screen).
        // Width includes the 148+8 type window beside the panel.
        int cols = _vm.Columns, rows = _vm.Rows;
        while (cols > 3 && (cols * FavoritesPanelViewModel.TileWidth + 20 + 156) * scale > work.Width * 0.9) cols--;
        while (rows > 2 && (rows * FavoritesPanelViewModel.TileHeight + 94) * scale > work.Height * 0.9) rows--;
        if (cols != _vm.Columns || rows != _vm.Rows) _vm.SetGrid(cols, rows);

        int w = (int)Math.Round(_vm.WindowWidth * scale), h = (int)Math.Round(_vm.WindowHeight * scale);
        int x = work.Left + (work.Width - w) / 2;
        int y = work.Top + (work.Height - h) / 2;
        User32.SetWindowPos(_hwnd, User32.HWND_TOPMOST, x, y, 0, 0, User32.SWP_NOSIZE | User32.SWP_NOACTIVATE);

        if (_types.IsVisible)
        {
            _types.MaxHeight = _vm.WindowHeight;
            int tw = (int)Math.Round(_types.Width * scale), gap = (int)Math.Round(8 * scale);
            int tx = x - gap - tw;
            if (tx < work.Left) tx = x + w + gap;
            User32.SetWindowPos(_types.Handle, User32.HWND_TOPMOST, tx, y, 0, 0, User32.SWP_NOSIZE | User32.SWP_NOACTIVATE);
        }
    }

    private ScrollViewer? GetScroller()
    {
        if (VisualTreeHelper.GetChildrenCount(TileList) == 0) return null;
        return (VisualTreeHelper.GetChild(TileList, 0) as Border)?.Child as ScrollViewer;
    }

    // ------------------------------------------------------------------ keyboard

    private void OnFilterTextChanged(object sender, TextChangedEventArgs e) =>
        FilterPlaceholder.Visibility = string.IsNullOrEmpty(FilterBox.Text) ? Visibility.Visible : Visibility.Collapsed;

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var mods = Keyboard.Modifiers;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        bool ctrl = mods.HasFlag(ModifierKeys.Control);
        switch (key)
        {
            case Key.Left: _vm.Move(-1); break;
            case Key.Right: _vm.Move(1); break;
            case Key.Up: _vm.Move(-_vm.Columns); break;
            case Key.Down: _vm.Move(_vm.Columns); break;
            case Key.PageUp: _vm.Move(-_vm.PageSize); break;
            case Key.PageDown: _vm.Move(_vm.PageSize); break;
            case Key.Home when ctrl || FilterBox.Text.Length == 0: _vm.SelectEdge(true); break;
            case Key.End when ctrl || FilterBox.Text.Length == 0: _vm.SelectEdge(false); break;
            case Key.Enter:
                if (_vm.Selected is { } t) Open(t, ctrl ? ResultActionKind.OpenFolder : ResultActionKind.Open);
                break;
            case Key.Tab when ctrl:
                _vm.CycleType(mods.HasFlag(ModifierKeys.Shift) ? -1 : 1, wrap: true);
                _types.ScrollSelectedIntoView();
                break;
            case Key.Escape:
                if (_vm.HasFilter) _vm.Filter = "";
                else HidePanel();
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    // ------------------------------------------------------------------ mouse

    private FavoriteTileViewModel? TileFromEvent(RoutedEventArgs e)
    {
        var d = e.OriginalSource as DependencyObject;
        while (d != null && d is not ListBoxItem) d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        return (d as ListBoxItem)?.DataContext as FavoriteTileViewModel;
    }

    private void OnTileClick(object sender, MouseButtonEventArgs e)
    {
        if (TileFromEvent(e) is not { } t) return;
        e.Handled = true;
        Open(t, Keyboard.Modifiers.HasFlag(ModifierKeys.Control) ? ResultActionKind.OpenFolder : ResultActionKind.Open);
    }

    /// <summary>Scroll by whole rows: one notch = one row.</summary>
    private void OnTileWheel(object sender, MouseWheelEventArgs e)
    {
        if (GetScroller() is not { } sv) return;
        e.Handled = true;
        sv.ScrollToVerticalOffset(sv.VerticalOffset - Math.Sign(e.Delta) * FavoritesPanelViewModel.TileHeight);
    }

    private void OnTileRightClick(object sender, MouseButtonEventArgs e)
    {
        if (TileFromEvent(e) is not { } t) return;
        e.Handled = true;
        _vm.SelectedIndex = _vm.Tiles.IndexOf(t);
        var r = t.ToResult();
        var actions = ResultActions.For(r, isFavorite: true, _isInHistory(r), _isHiddenFromHistory(r));
        var menu = NewMenu();
        foreach (var a in actions)
        {
            var mi = MenuItem(a.Name, a.Glyph);
            var kind = a.Kind;
            mi.Click += (_, _) => Open(t, kind);
            menu.Items.Add(mi);
        }
        OpenMenu(menu, null);
    }

    // ------------------------------------------------------------------ header buttons

    private void OnGridButton(object sender, RoutedEventArgs e)
    {
        var menu = NewMenu();
        foreach (var (c, r) in new[] { (4, 3), (5, 3), (5, 4), (6, 4) })
        {
            var mi = MenuItem($"{c} × {r}", "");
            mi.IsChecked = c == _vm.Columns && r == _vm.Rows;
            mi.Click += (_, _) => GridSizeRequested?.Invoke(c, r);
            menu.Items.Add(mi);
        }
        menu.Items.Add(new Separator());
        var custom = MenuItem(LocalizationManager.T("Fav.Custom"), "");
        custom.Click += (_, _) => { HidePanel(); SettingsRequested?.Invoke(); };
        menu.Items.Add(custom);
        OpenMenu(menu, GridButton);
    }

    private void OnSettingsButton(object sender, RoutedEventArgs e)
    {
        HidePanel();
        SettingsRequested?.Invoke();
    }

    private ContextMenu NewMenu()
    {
        var menu = new ContextMenu { Style = (Style)FindResource("Hk.ContextMenu") };
        menu.Resources[typeof(MenuItem)] = FindResource("Hk.MenuItem");
        return menu;
    }

    private MenuItem MenuItem(string header, string glyph) => new()
    {
        Header = header, Style = (Style)FindResource("Hk.MenuItem"),
        Icon = new TextBlock { Text = glyph, FontSize = 14, VerticalAlignment = VerticalAlignment.Center }
            .WithResource(TextBlock.FontFamilyProperty, "Font.Icon").WithResource(TextBlock.ForegroundProperty, "Brush.Accent"),
    };

    /// <summary>Menus are separate popups: don't treat focus moving into them as a click-away.</summary>
    private void OpenMenu(ContextMenu menu, UIElement? target)
    {
        _suppressHide++;
        menu.Closed += (_, _) =>
        {
            _suppressHide--;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                if (!_visible) return;
                if (!IsActive) { ForegroundHelper.Activate(_hwnd); Activate(); }
                FilterBox.Focus();
            });
        };
        menu.PlacementTarget = target ?? this;
        menu.Placement = target != null ? PlacementMode.Bottom : PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    // ------------------------------------------------------------------ actions

    private void Open(FavoriteTileViewModel t, ResultActionKind kind)
    {
        var r = t.ToResult();
        bool hide;
        _suppressHide++;
        try
        {
            if (t.Missing && kind is ResultActionKind.Open or ResultActionKind.OpenFolder)
            {
                _vm.ShowMessage(LocalizationManager.T("Fav.Missing") + ": " + t.Path);
                return;
            }
            hide = _executor.Execute(r, kind, null, this);
        }
        catch (Exception ex)
        {
            Logger.Warn($"Favorites panel action {kind} failed for {t.Path}", ex);
            _vm.ShowMessage(ex.Message);
            return;
        }
        finally { _suppressHide--; }

        if (hide) { HidePanel(); return; }
        if (kind is ResultActionKind.ToggleFavorite or ResultActionKind.ExcludeFolder or ResultActionKind.Delete)
            ReloadRequested?.Invoke();
        if (kind is ResultActionKind.CopyPath or ResultActionKind.CopyFile) HidePanel();
        else if (_visible) { ForegroundHelper.Activate(_hwnd); Activate(); FilterBox.Focus(); }
    }
}
