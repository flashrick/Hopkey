using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Hopkey.App.Infrastructure;
using Hopkey.Core.Config;
using Hopkey.Core.Native;
using WinForms = System.Windows.Forms;

namespace Hopkey.App.Favorites;

/// <summary>
/// The desktop floating ball. Always attached to the left or right edge of a monitor's work area; position is saved as
/// monitor + edge + vertical fraction so it survives DPI and resolution changes. Never takes activation.
/// Layered window (AllowsTransparency) because it is round and its opacity is adjustable.
/// </summary>
public partial class FloatingBallWindow : Window
{
    private const double BallMargin = 6;   // transparent margin between the 56 window and the 44 ball
    private const double TuckVisible = 20; // DIPs of ball left on screen when tucked
    private static readonly double[] s_opacities = { 1.0, 0.8, 0.6, 0.4 };

    private readonly SettingsStore _settings;
    private IntPtr _hwnd;
    private FavoritesPanelSettings _s; // the store's object: read only
    // Position, kept apart from _s so a drag can move the ball before the store round-trips.
    private string _monitor = "";
    private bool _onLeft;
    private double _y;

    // drag
    private bool _pressed, _dragging;
    private POINT _pressCursor;
    private RECT _pressRect;

    // tuck
    private bool _tucked;
    private readonly DispatcherTimer _tuckDelay;
    private readonly DispatcherTimer _slideTimer;
    private int _slideFrom, _slideTo;
    private long _slideStart;
    private bool _menuOpen;

    public event Action? Clicked;
    public event Action? SettingsRequested;
    public event Action<string[]>? FilesDropped;

    public FloatingBallWindow(SettingsStore settings)
    {
        _settings = settings;
        _s = settings.Current.FavoritesPanel;
        (_monitor, _onLeft, _y) = (_s.BallMonitor, _s.BallOnLeft, _s.BallY);
        InitializeComponent();
        Opacity = _s.BallOpacity;
        _tuckDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _tuckDelay.Tick += (_, _) => { _tuckDelay.Stop(); Tuck(true); };
        _slideTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
        _slideTimer.Tick += (_, _) => SlideStep();

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            long ex = User32.GetWindowLongPtr(_hwnd, User32.GWL_EXSTYLE).ToInt64();
            ex |= User32.WS_EX_TOOLWINDOW | User32.WS_EX_NOACTIVATE;
            User32.SetWindowLongPtr(_hwnd, User32.GWL_EXSTYLE, new IntPtr(ex));
        };
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { if (!_pressed) Place(animate: false); });

        Root.MouseLeftButtonDown += OnDown;
        Root.MouseMove += OnMove;
        Root.MouseLeftButtonUp += OnUp;
        Root.LostMouseCapture += (_, _) => { if (_pressed) EndPress(); };
        MouseEnter += (_, _) => OnHover(true);
        MouseLeave += (_, _) => OnHover(false);
        Root.MouseRightButtonUp += (_, e) => { ShowMenu(); e.Handled = true; };
        DragEnter += OnDragOver;
        DragOver += OnDragOver;
        Drop += OnDrop;
        UpdateToolTip();
    }

    public void UpdateToolTip()
    {
        var hk = _settings.Current.FavoritesPanel.Hotkey;
        Root.ToolTip = LocalizationManager.T("Tray.Favorites") + (string.IsNullOrEmpty(hk) ? "" : "  " + hk);
    }

    /// <summary>Settings changed (opacity, dock, position from another source).</summary>
    public void ApplySettings(FavoritesPanelSettings s)
    {
        bool moved = (s.BallMonitor, s.BallOnLeft, s.BallY) != (_monitor, _onLeft, _y);
        bool dockChanged = s.BallDockToEdge != _s.BallDockToEdge;
        _s = s;
        if (!IsMouseOver && !_menuOpen) Opacity = s.BallOpacity;
        UpdateToolTip();
        if (_pressed) return;
        if (moved) (_monitor, _onLeft, _y) = (s.BallMonitor, s.BallOnLeft, s.BallY);
        if (dockChanged)
        {
            if (!s.BallDockToEdge) _tucked = false;
            else if (!IsMouseOver && !_menuOpen) _tuckDelay.Start();
        }
        if (moved || dockChanged) Place(animate: dockChanged);
    }

    public void ShowBall()
    {
        if (!IsVisible) Show();
        Place(animate: false);
    }

    // ------------------------------------------------------------------ placement

    private WinForms.Screen CurrentScreen()
    {
        var name = _monitor;
        return WinForms.Screen.AllScreens.FirstOrDefault(x => x.DeviceName == name) ?? WinForms.Screen.PrimaryScreen!;
    }

    private double Scale => _hwnd == IntPtr.Zero ? 1 : User32.GetDpiForWindow(_hwnd) / 96.0;

    /// <summary>The window always sits fully inside the work area, flush with its edge.</summary>
    private (int X, int Y) Target()
    {
        var w = CurrentScreen().WorkingArea;
        User32.GetWindowRect(_hwnd, out var r);
        int size = Math.Max(1, r.Width);
        int y = w.Top + (int)Math.Round(_y * Math.Max(0, w.Height - size));
        return (_onLeft ? w.Left : w.Right - size, y);
    }

    private void Place(bool animate)
    {
        if (_hwnd == IntPtr.Zero || !IsVisible) return;
        if (!_slideTimer.IsEnabled)
        {
            var (x, y) = Target();
            Move(x, y);
        }
        ApplyTuck(animate);
    }

    /// <summary>
    /// Tucking slides the ball inside its own window, towards the screen edge, and the window clips it: only
    /// <see cref="TuckVisible"/> DIPs stay visible. The window never leaves the work area, so nothing shows up on a
    /// monitor that continues past that edge.
    /// </summary>
    private void ApplyTuck(bool animate)
    {
        bool tuck = _tucked && _s.BallDockToEdge && !IsMouseOver && !_pressed && !_menuOpen;
        double hidden = BallMargin + 44 - TuckVisible;
        double to = !tuck ? 0 : _onLeft ? -hidden : hidden;
        if (animate && SystemParameters.ClientAreaAnimation)
            TuckShift.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(to, TimeSpan.FromMilliseconds(150)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        else
        {
            TuckShift.BeginAnimation(TranslateTransform.XProperty, null);
            TuckShift.X = to;
        }
    }

    private void Move(int x, int y) =>
        User32.SetWindowPos(_hwnd, User32.HWND_TOPMOST, x, y, 0, 0, User32.SWP_NOSIZE | User32.SWP_NOACTIVATE);

    private void SlideStep()
    {
        double t = Math.Min(1, (Environment.TickCount64 - _slideStart) / 150.0);
        double e = 1 - Math.Pow(1 - t, 3);
        User32.GetWindowRect(_hwnd, out var r);
        Move((int)Math.Round(_slideFrom + (_slideTo - _slideFrom) * e), r.Top);
        if (t >= 1) _slideTimer.Stop();
    }

    private void Tuck(bool tuck)
    {
        if (tuck && (!_s.BallDockToEdge || IsMouseOver || _pressed || _menuOpen)) return;
        if (_tucked == tuck) return;
        _tucked = tuck;
        Place(animate: true);
    }

    // ------------------------------------------------------------------ hover / press / drag

    private static readonly DoubleAnimation s_grow = Frozen(new DoubleAnimation(1.06, TimeSpan.FromMilliseconds(120)));
    private static readonly DoubleAnimation s_shrink = Frozen(new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(120)));
    private static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }

    private void OnHover(bool over)
    {
        if (over)
        {
            _tuckDelay.Stop();
            Opacity = 1;
            Ring.Opacity = 1;
            if (SystemParameters.ClientAreaAnimation)
            {
                HoverScale.BeginAnimation(ScaleTransform.ScaleXProperty, s_grow);
                HoverScale.BeginAnimation(ScaleTransform.ScaleYProperty, s_grow);
            }
            if (_tucked) { _tucked = false; Place(animate: true); }
        }
        else
        {
            if (_pressed || _menuOpen) return;
            Opacity = _s.BallOpacity;
            Ring.Opacity = 0;
            HoverScale.BeginAnimation(ScaleTransform.ScaleXProperty, s_shrink);
            HoverScale.BeginAnimation(ScaleTransform.ScaleYProperty, s_shrink);
            if (_s.BallDockToEdge) _tuckDelay.Start();
        }
    }

    private void OnDown(object sender, MouseButtonEventArgs e)
    {
        _pressed = true;
        _dragging = false;
        User32.GetCursorPos(out _pressCursor);
        User32.GetWindowRect(_hwnd, out _pressRect);
        PressShift.Y = 2;
        Lip.Opacity = 0;
        Root.CaptureMouse();
        e.Handled = true;
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (!_pressed) return;
        User32.GetCursorPos(out var p);
        int dx = p.X - _pressCursor.X, dy = p.Y - _pressCursor.Y;
        if (!_dragging && Math.Abs(dx) + Math.Abs(dy) < 4 * Scale) return;
        if (!_dragging) { _dragging = true; PressShift.Y = 0; Lip.Opacity = 1; _slideTimer.Stop(); }
        Move(_pressRect.Left + dx, _pressRect.Top + dy);
    }

    private void OnUp(object sender, MouseButtonEventArgs e)
    {
        if (!_pressed) return;
        bool click = !_dragging;
        EndPress();
        e.Handled = true;
        if (click) Clicked?.Invoke();
    }

    private void EndPress()
    {
        _pressed = false;
        PressShift.Y = 0;
        Lip.Opacity = 1;
        if (Root.IsMouseCaptured) Root.ReleaseMouseCapture();
        if (!_dragging) return;
        _dragging = false;
        // Snap to the nearer side edge of the monitor under the ball's centre, keep the height.
        User32.GetWindowRect(_hwnd, out var r);
        var center = new System.Drawing.Point(r.Left + r.Width / 2, r.Top + r.Height / 2);
        var screen = WinForms.Screen.FromPoint(center);
        var w = screen.WorkingArea;
        bool left = center.X < w.Left + w.Width / 2;
        double y = w.Height > r.Height ? (double)(r.Top - w.Top) / (w.Height - r.Height) : 0;
        y = Math.Clamp(y, 0, 1);
        (_monitor, _onLeft, _y) = (screen.DeviceName, left, y);
        var (tx, ty) = Target();
        _slideFrom = r.Left; _slideTo = tx;
        Move(r.Left, ty);
        _slideStart = Environment.TickCount64;
        _slideTimer.Start();
        _settings.Update(x =>
        {
            x.FavoritesPanel.BallMonitor = screen.DeviceName;
            x.FavoritesPanel.BallOnLeft = left;
            x.FavoritesPanel.BallY = y;
        });
        if (!IsMouseOver) OnHover(false);
    }

    // ------------------------------------------------------------------ drop files to add favorites

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : DragDropEffects.None;
        e.Handled = true;
        if (_tucked) { _tucked = false; Place(animate: true); }
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0) FilesDropped?.Invoke(files);
        e.Handled = true;
    }

    // ------------------------------------------------------------------ right-click menu

    private void ShowMenu()
    {
        var menuStyle = (Style)FindResource("Hk.ContextMenu");
        var itemStyle = (Style)FindResource("Hk.MenuItem");
        var menu = new ContextMenu { Style = menuStyle, PlacementTarget = Root, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        menu.Resources[typeof(MenuItem)] = itemStyle;

        MenuItem Item(string key, string glyph, Action onClick, bool isChecked = false)
        {
            var mi = new MenuItem { Header = LocalizationManager.T(key), Icon = Glyph(glyph), IsChecked = isChecked, Style = itemStyle };
            mi.Click += (_, _) => onClick();
            return mi;
        }

        menu.Items.Add(Item("Ball.Open", "", () => Clicked?.Invoke()));
        menu.Items.Add(new Separator());
        var opacityHeader = new MenuItem { Header = LocalizationManager.T("Ball.Opacity"), Icon = Glyph(""), Style = itemStyle, StaysOpenOnClick = true, IsHitTestVisible = false };
        menu.Items.Add(opacityHeader);
        menu.Items.Add(OpacityRow(itemStyle, menu));
        menu.Items.Add(Item("Ball.Dock", "", () => _settings.Update(x => x.FavoritesPanel.BallDockToEdge = !x.FavoritesPanel.BallDockToEdge), _s.BallDockToEdge));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Ball.Settings", "", () => SettingsRequested?.Invoke()));
        menu.Items.Add(Item("Ball.Close", "", () => _settings.Update(x => x.FavoritesPanel.BallEnabled = false)));

        _menuOpen = true;
        _tuckDelay.Stop();
        // The ball never takes activation, so the menu can't rely on focus loss, and its mouse capture is lost when an
        // opacity chip is clicked. Close it on any mouse press outside the menu and the ball instead.
        var outside = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) };
        bool wasDown = true; // the right-click that opened it may still be held
        outside.Tick += (_, _) =>
        {
            bool down = User32.IsKeyDown(0x01) || User32.IsKeyDown(0x02) || User32.IsKeyDown(0x04); // L/R/M button
            if (down && !wasDown && !CursorOver(menu) && !CursorOver(this)) menu.IsOpen = false;
            wasDown = down;
        };
        menu.Closed += (_, _) => { outside.Stop(); _menuOpen = false; if (!IsMouseOver) OnHover(false); };
        menu.IsOpen = true;
        outside.Start();
    }

    private static bool CursorOver(Visual v)
    {
        if (PresentationSource.FromVisual(v) is not HwndSource src) return false;
        User32.GetCursorPos(out var p);
        return User32.GetWindowRect(src.Handle, out var r) && p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom;
    }

    private static TextBlock Glyph(string g) => new TextBlock
    {
        Text = g, FontSize = 14, VerticalAlignment = VerticalAlignment.Center,
    }.WithResource(TextBlock.FontFamilyProperty, "Font.Icon").WithResource(TextBlock.ForegroundProperty, "Brush.Accent");

    /// <summary>100/80/60/40% keycap chips, styled like the launcher's type-filter chips. Menu stays open.</summary>
    private MenuItem OpacityRow(Style itemStyle, ContextMenu menu)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        var chips = new List<(Border Chip, TextBlock Text, double Value)>();
        double current = _s.BallOpacity;
        void Paint()
        {
            foreach (var (chip, text, v) in chips)
            {
                bool on = Math.Abs(current - v) < 0.026;
                chip.SetResourceReference(Border.BackgroundProperty, on ? "Brush.AccentFill" : "Brush.KeyFace");
                chip.SetResourceReference(Border.BorderBrushProperty, on ? "Brush.AccentFillEdge" : "Brush.KeyEdge");
                chip.BorderThickness = on ? new Thickness(1, 2, 1, 1) : new Thickness(1, 1, 1, 2);
                text.SetResourceReference(TextBlock.ForegroundProperty, on ? "Brush.AccentText" : "Brush.SubText");
            }
        }
        foreach (var v in s_opacities)
        {
            var text = new TextBlock { Text = $"{v * 100:0}%", FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var chip = new Border { Height = 24, MinWidth = 44, CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(0, 0, 6, 0), Cursor = Cursors.Hand, Child = text };
            double value = v;
            chip.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                current = value;
                Opacity = value; // show it right away, even while the menu keeps the ball "hovered"
                _settings.Update(x => x.FavoritesPanel.BallOpacity = value);
                Paint();
                Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                {
                    if (menu.IsOpen && Mouse.Captured == null) Mouse.Capture(menu, CaptureMode.SubTree);
                });
            };
            chips.Add((chip, text, v));
            panel.Children.Add(chip);
        }
        Paint();
        return new MenuItem { Header = panel, Style = itemStyle, StaysOpenOnClick = true, Icon = new FrameworkElement() };
    }
}

internal static class ResourceRefExtensions
{
    public static T WithResource<T>(this T fe, DependencyProperty p, string key) where T : FrameworkElement
    {
        fe.SetResourceReference(p, key);
        return fe;
    }
}
