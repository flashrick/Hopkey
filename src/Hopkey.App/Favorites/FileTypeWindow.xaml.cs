using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Hopkey.App.Infrastructure;
using Hopkey.Core.Native;

namespace Hopkey.App.Favorites;

/// <summary>
/// Type filter beside the favorites panel. WS_EX_NOACTIVATE and nothing focusable, so clicking or scrolling it keeps
/// keyboard focus (and activation) in the panel. Wheel: one notch = one type, stopping at the ends.
/// </summary>
public partial class FileTypeWindow : Window
{
    private readonly FavoritesPanelViewModel _vm;
    private int _wheel;

    public FileTypeWindow(FavoritesPanelViewModel vm)
    {
        _vm = vm;
        DataContext = vm;
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            long ex = User32.GetWindowLongPtr(hwnd, User32.GWL_EXSTYLE).ToInt64();
            ex |= User32.WS_EX_TOOLWINDOW | User32.WS_EX_NOACTIVATE;
            User32.SetWindowLongPtr(hwnd, User32.GWL_EXSTYLE, new IntPtr(ex));
            Dwmapi.SetRoundCorners(hwnd);
            Dwmapi.EnableShadow(hwnd);
            if (!Dwmapi.IsWin11) BorderThickness = new Thickness(1);
            ThemeManager.ApplyWindowChrome(this);
        };
    }

    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    private void OnItemClick(object sender, MouseButtonEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is FileTypeItemViewModel t) _vm.SelectType(t.Category);
        e.Handled = true;
    }

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        // Precision touchpads send small deltas: accumulate to a full notch.
        if (Math.Sign(_wheel) != Math.Sign(e.Delta)) _wheel = 0;
        _wheel += e.Delta;
        while (Math.Abs(_wheel) >= 120)
        {
            int step = _wheel > 0 ? -1 : 1; // wheel up = previous type
            _wheel -= Math.Sign(_wheel) * 120;
            _vm.CycleType(step, wrap: false);
        }
        ScrollSelectedIntoView();
    }

    public void ScrollSelectedIntoView()
    {
        int i = _vm.Types.ToList().FindIndex(t => t.IsSelected);
        if (i < 0) return;
        double rowTop = i * 34, rowBottom = rowTop + 34;
        if (rowTop < Scroller.VerticalOffset) Scroller.ScrollToVerticalOffset(rowTop);
        else if (rowBottom > Scroller.VerticalOffset + Scroller.ViewportHeight) Scroller.ScrollToVerticalOffset(rowBottom - Scroller.ViewportHeight);
    }
}
