using System.Drawing;
using System.Drawing.Drawing2D;
using Hopkey.App.Infrastructure;
using WinForms = System.Windows.Forms;

namespace Hopkey.App.Tray;

/// <summary>Tray icon + menu. Uses the embedded app icon; the paused state is a grayscale copy.</summary>
public sealed class TrayIconService : IDisposable
{
    private readonly WinForms.NotifyIcon _icon;
    private readonly Icon _normal;
    private readonly Icon _paused;
    private readonly WinForms.ToolStripMenuItem _pauseItem;
    private readonly WinForms.ToolStripMenuItem _searchItem;
    private readonly WinForms.ToolStripMenuItem _favoritesItem;
    private readonly WinForms.ToolStripMenuItem _ballItem;
    private bool _ballOn;
    private readonly WinForms.ToolStripMenuItem _settingsItem;
    private readonly WinForms.ToolStripMenuItem _guideItem;
    private readonly WinForms.ToolStripMenuItem _rebuildItem;
    private readonly WinForms.ToolStripMenuItem _adminItem;
    private readonly WinForms.ToolStripMenuItem _exitItem;
    private readonly WinForms.ToolStripMenuItem _updateItem;
    private readonly WinForms.ToolStripSeparator _updateSeparator;
    private string? _updateTag;
    private Action? _balloonClick;
    private readonly WinForms.ContextMenuStrip _menu;

    public event Action? SearchRequested;
    public event Action? FavoritesRequested;
    public event Action? BallToggled;
    public event Action? SettingsRequested;
    public event Action? GuideRequested;
    public event Action? RebuildRequested;
    public event Action? PauseToggled;
    public event Action? ElevateRequested;
    public event Action? ExitRequested;
    public event Action? UpdateRequested;

    public TrayIconService(bool elevated)
    {
        _normal = LoadAppIcon(WinForms.SystemInformation.SmallIconSize);
        _paused = CreateGrayscale(_normal);
        var menu = _menu = new WinForms.ContextMenuStrip();
        // Tag = Segoe Fluent Icons glyph, rendered as the item image by TrayMenuRenderer.
        _searchItem = new WinForms.ToolStripMenuItem("", null, (_, _) => SearchRequested?.Invoke()) { Tag = "" };
        _favoritesItem = new WinForms.ToolStripMenuItem("", null, (_, _) => FavoritesRequested?.Invoke()) { Tag = "" };
        _ballItem = new WinForms.ToolStripMenuItem("", null, (_, _) => BallToggled?.Invoke()) { Tag = "" };
        _settingsItem = new WinForms.ToolStripMenuItem("", null, (_, _) => SettingsRequested?.Invoke()) { Tag = "" };
        _guideItem = new WinForms.ToolStripMenuItem("", null, (_, _) => GuideRequested?.Invoke()) { Tag = "" }; // Lightbulb
        _rebuildItem = new WinForms.ToolStripMenuItem("", null, (_, _) => RebuildRequested?.Invoke()) { Tag = "" };
        _pauseItem = new WinForms.ToolStripMenuItem("", null, (_, _) => PauseToggled?.Invoke()) { Tag = "" };
        _adminItem = new WinForms.ToolStripMenuItem("", null, (_, _) => ElevateRequested?.Invoke()) { Visible = !elevated, Tag = "" };
        _exitItem = new WinForms.ToolStripMenuItem("", null, (_, _) => ExitRequested?.Invoke()) { Tag = "" };
        // Shown only while a newer release is available. Tag: Download glyph.
        _updateItem = new WinForms.ToolStripMenuItem("", null, (_, _) => UpdateRequested?.Invoke()) { Tag = "", Visible = false };
        _updateSeparator = new WinForms.ToolStripSeparator { Visible = false };
        menu.Items.AddRange(new WinForms.ToolStripItem[]
        {
            _updateItem, _updateSeparator, _searchItem, _favoritesItem, _ballItem, _settingsItem, _guideItem, new WinForms.ToolStripSeparator(), _rebuildItem, _pauseItem, _adminItem,
            new WinForms.ToolStripSeparator(), _exitItem,
        });
        menu.Opening += (_, _) => TrayMenuRenderer.ApplyChrome(menu);
        ThemeManager.ThemeChanged += OnThemeChanged;
        _icon = new WinForms.NotifyIcon { Icon = _normal, ContextMenuStrip = menu, Visible = true };
        _icon.MouseClick += (_, e) => { if (e.Button == WinForms.MouseButtons.Left) SearchRequested?.Invoke(); };
        _icon.DoubleClick += (_, _) => SettingsRequested?.Invoke();
        _icon.BalloonTipClicked += (_, _) => { var a = _balloonClick; _balloonClick = null; a?.Invoke(); };
        _icon.BalloonTipClosed += (_, _) => _balloonClick = null;
        UpdateTexts(false);
    }

    public void UpdateTexts(bool paused)
    {
        _searchItem.Text = LocalizationManager.T("Search");
        _settingsItem.Text = LocalizationManager.T("Settings");
        _favoritesItem.Text = LocalizationManager.T("Tray.Favorites");
        _ballItem.Text = LocalizationManager.T(_ballOn ? "Tray.HideBall" : "Tray.ShowBall");
        _ballItem.Tag = _ballOn ? "" : ""; // Hide / RedEye
        _guideItem.Text = LocalizationManager.T("Tray.Guide");
        _rebuildItem.Text = LocalizationManager.T("RebuildIndex");
        _pauseItem.Text = LocalizationManager.T(paused ? "Resume" : "Pause");
        _pauseItem.Tag = paused ? "" : "";
        _adminItem.Text = LocalizationManager.T("Tray.RunAsAdmin");
        _exitItem.Text = LocalizationManager.T("Exit");
        _updateItem.Text = _updateTag == null ? "" : LocalizationManager.F("Tray.Update", _updateTag);
        var tip = LocalizationManager.T("Tray.Tooltip") + (paused ? " (" + LocalizationManager.T("Paused") + ")" : "");
        _icon.Text = tip.Length > 63 ? tip[..63] : tip;
        _icon.Icon = paused ? _paused : _normal;
        TrayMenuRenderer.Apply(_menu);
    }

    /// <summary>The floating ball was turned on/off: switch the menu item's text and glyph.</summary>
    public void SetBallState(bool on)
    {
        if (_ballOn == on && !string.IsNullOrEmpty(_ballItem.Text)) return;
        _ballOn = on;
        _ballItem.Text = LocalizationManager.T(on ? "Tray.HideBall" : "Tray.ShowBall");
        _ballItem.Tag = on ? "" : "";
        TrayMenuRenderer.Apply(_menu);
    }

    private void OnThemeChanged() => TrayMenuRenderer.Apply(_menu);

    /// <summary>Show or hide the "Update to vX" menu item.</summary>
    public void SetUpdate(string? tag)
    {
        _updateTag = tag;
        _updateItem.Visible = _updateSeparator.Visible = tag != null;
        _updateItem.Text = tag == null ? "" : LocalizationManager.F("Tray.Update", tag);
        TrayMenuRenderer.Apply(_menu);
    }

    public void ShowBalloon(string text, bool warning = false, Action? onClick = null)
    {
        _balloonClick = onClick;
        _icon.BalloonTipTitle = "Hopkey";
        _icon.BalloonTipText = text;
        _icon.BalloonTipIcon = warning ? WinForms.ToolTipIcon.Warning : WinForms.ToolTipIcon.Info;
        _icon.ShowBalloonTip(4000);
    }

    /// <summary>Loads the embedded app icon (Assets/hopkey.ico) at the closest available size.</summary>
    public static Icon LoadAppIcon(Size size)
    {
        using var stream = typeof(TrayIconService).Assembly.GetManifestResourceStream("Hopkey.App.Assets.hopkey.ico")
            ?? throw new InvalidOperationException("Embedded resource Assets/hopkey.ico is missing.");
        return new Icon(stream, size);
    }

    /// <summary>Desaturated, slightly faded copy of an icon (used for the paused state).</summary>
    private static Icon CreateGrayscale(Icon source)
    {
        using var src = source.ToBitmap();
        using var bmp = new Bitmap(src.Width, src.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            var m = new System.Drawing.Imaging.ColorMatrix(new[]
            {
                new[] { 0.30f, 0.30f, 0.30f, 0, 0 },
                new[] { 0.59f, 0.59f, 0.59f, 0, 0 },
                new[] { 0.11f, 0.11f, 0.11f, 0, 0 },
                new[] { 0f, 0, 0, 0.85f, 0 },
                new[] { 0f, 0, 0, 0, 1 },
            });
            using var attrs = new System.Drawing.Imaging.ImageAttributes();
            attrs.SetColorMatrix(m);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, attrs);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    public void Dispose()
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
        _icon.Visible = false;
        _icon.Dispose();
    }
}
