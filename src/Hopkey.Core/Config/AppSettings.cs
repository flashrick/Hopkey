using Hopkey.Core.Exclusion;

namespace Hopkey.Core.Config;

public enum ThemeMode { System, Light, Dark }

/// <summary>Secondary order of file/folder results within the same keyword-match tier.</summary>
public enum ResultSortMode { Relevance, ModifiedNewest, CreatedNewest, SizeLargest }

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;
    public GeneralSettings General { get; set; } = new();
    public HotkeySettings Hotkeys { get; set; } = new();
    public QuickSwitchSettings QuickSwitch { get; set; } = new();
    public IndexSettings Index { get; set; } = new();
    public ExclusionSettings Exclusion { get; set; } = new();
    public SearchSettings Search { get; set; } = new();
    public List<FavoriteItem> Favorites { get; set; } = new();
    public FavoritesPanelSettings FavoritesPanel { get; set; } = new();
    public List<WebSearchEngine> WebSearch { get; set; } = WebSearchEngine.Defaults();
    /// <summary>Null only while deserializing a settings.json written before onboarding existed (= existing user).</summary>
    public OnboardingState? Onboarding { get; set; }

    public AppSettings Clone() => SettingsStore.CloneSettings(this);
}

public sealed class GeneralSettings
{
    public bool Autostart { get; set; }
    public bool AutostartElevated { get; set; }
    public string Language { get; set; } = "zh-CN";
    public ThemeMode Theme { get; set; } = ThemeMode.System;
    public bool StartElevated { get; set; }
    /// <summary>Look for a newer release on GitHub shortly after startup and then daily; updating still needs a click.</summary>
    public bool CheckForUpdates { get; set; } = true;
}

public sealed class HotkeySettings
{
    /// <summary>"DoubleCtrl" or a combination like "Alt+Space".</summary>
    public string Launcher { get; set; } = HotkeySpec.DoubleCtrl;
    /// <summary>Secondary RegisterHotKey combination; empty = none.</summary>
    public string LauncherAlt { get; set; } = "Ctrl+Alt+Space";
    public string DialogJump { get; set; } = "Ctrl+G";
    public bool TypeToSearch { get; set; } = true;
    /// <summary>No launcher hotkey (double Ctrl or combinations) while a detected game is in the foreground.</summary>
    public bool DisableInGames { get; set; } = true;
    /// <summary>No launcher hotkey while any fullscreen window (exclusive or borderless) is in the foreground.</summary>
    public bool DisableInFullscreen { get; set; } = true;
    /// <summary>Extra programs (exe names) where launcher hotkeys are off.</summary>
    public List<string> DisabledProcesses { get; set; } = new();
}

public sealed class QuickSwitchSettings
{
    public bool Enabled { get; set; } = true;
    public bool ShowToolbar { get; set; } = true;
    public bool AutoSwitchOnOpen { get; set; }
    public int AutoSwitchMaxAgeMinutes { get; set; } = 10;
    public bool FollowExplorer { get; set; } = true;
    public bool DialogJumpHotkey { get; set; } = true;
    public List<string> DisabledProcesses { get; set; } = new();
    public List<string> AutoSwitchExcludedProcesses { get; set; } = new();
}

public sealed class IndexSettings
{
    /// <summary>Empty = all fixed drives.</summary>
    public List<string> Roots { get; set; } = new();
    public bool UseUsnWhenElevated { get; set; } = true;
    public bool IndexApps { get; set; } = true;
    public bool IndexUwpApps { get; set; }
    public int SaveIntervalMinutes { get; set; } = 10;
}

public sealed class ExclusionSettings
{
    public List<ExclusionRule> Rules { get; set; } = DefaultExclusions.Create();
    public bool ExcludeHidden { get; set; }
    public bool ExcludeSystem { get; set; } = true;
}

public sealed class SearchSettings
{
    public int MaxResults { get; set; } = 50;
    public bool Pinyin { get; set; } = true;
    public bool FullPinyin { get; set; }
    public bool UseHistoryBoost { get; set; } = true;
    /// <summary>Show file/folder details on launcher results (read lazily from disk; not stored in the index).</summary>
    public bool ShowCreated { get; set; }
    public bool ShowModified { get; set; }
    public bool ShowSize { get; set; }
    public ResultSortMode SortBy { get; set; } = ResultSortMode.Relevance;
}

/// <summary>Desktop floating ball + favorites panel (docs/FAVORITES-PANEL.md).</summary>
public sealed class FavoritesPanelSettings
{
    public const int MinColumns = 3, MaxColumns = 8, MinRows = 2, MaxRows = 6;

    public bool BallEnabled { get; set; }
    /// <summary>Ball opacity while idle, 0.2–1.</summary>
    public double BallOpacity { get; set; } = 0.8;
    /// <summary>Slide the ball mostly off the screen edge while the mouse isn't over it.</summary>
    public bool BallDockToEdge { get; set; } = true;
    /// <summary>Monitor device name the ball sits on ("" = primary).</summary>
    public string BallMonitor { get; set; } = "";
    /// <summary>Which edge of the work area the ball is attached to.</summary>
    public bool BallOnLeft { get; set; }
    /// <summary>Vertical position as a fraction of the work area height (0 = top, 1 = bottom).</summary>
    public double BallY { get; set; } = 0.4;
    /// <summary>Hotkey that toggles the panel ("" = none).</summary>
    public string Hotkey { get; set; } = "Ctrl+Alt+F";
    public int Columns { get; set; } = 5;
    public int Rows { get; set; } = 3;
}

public sealed class FavoriteItem
{
    public string Path { get; set; } = "";
    public string? Alias { get; set; }
    public FavoriteItem() { }
    public FavoriteItem(string path, string? alias = null) { Path = path; Alias = alias; }
}

public sealed class WebSearchEngine
{
    public string Keyword { get; set; } = "";
    public string Name { get; set; } = "";
    public string UrlTemplate { get; set; } = "";
    public bool Enabled { get; set; } = true;

    public WebSearchEngine() { }
    public WebSearchEngine(string keyword, string name, string url, bool enabled = true)
    { Keyword = keyword; Name = name; UrlTemplate = url; Enabled = enabled; }

    public static List<WebSearchEngine> Defaults() => new()
    {
        new("g", "Google", "https://www.google.com/search?q={q}"),
        new("bd", "百度", "https://www.baidu.com/s?wd={q}"),
        new("bing", "Bing", "https://www.bing.com/search?q={q}"),
        new("gh", "GitHub", "https://github.com/search?q={q}"),
    };

    public string BuildUrl(string query) => UrlTemplate.Replace("{q}", Uri.EscapeDataString(query));
}

/// <summary>First-run guide state (machine-local: not replaced by a user-data import).</summary>
public sealed class OnboardingState
{
    /// <summary>Bump when the guide gains content worth showing to people who saw an older one.</summary>
    public const int CurrentVersion = 1;
    /// <summary>Highest guide version shown automatically; 0 = never.</summary>
    public int SeenVersion { get; set; }
    /// <summary>The one-time "still running in the tray" balloon has been shown.</summary>
    public bool TrayBalloonShown { get; set; }

    public static OnboardingState ForNewUser() => new();
    public static OnboardingState ForExistingUser() => new() { SeenVersion = CurrentVersion, TrayBalloonShown = true };
}
