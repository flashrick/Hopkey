using Hopkey.Core.Native;

namespace Hopkey.Core.Util;

/// <summary>Pure rules for "is this foreground program a game?" (no OS calls, so the self-test can cover them).</summary>
public static class GameHeuristics
{
    /// <summary>Folders that only hold games (store libraries). Launchers themselves live elsewhere.</summary>
    private static readonly string[] s_gameFolders =
    {
        @"\steamapps\common\",
        @"\Epic Games\",
        @"\GOG Galaxy\Games\",
        @"\GOG Games\",
        @"\Riot Games\",
        @"\XboxGames\",
        @"\EA Games\",
        @"\Ubisoft Game Launcher\games\",
        @"\Battle.net\Games\",
        @"\HoYoPlay\games\",
    };

    /// <summary>Launchers and clients that sit in game folders but are not games (keep their hotkeys working).</summary>
    private static readonly string[] s_notGames =
    {
        "steam.exe", "steamwebhelper.exe", "EpicGamesLauncher.exe", "EpicWebHelper.exe", "GalaxyClient.exe",
        "RiotClientServices.exe", "RiotClientUx.exe", "RiotClientUxRender.exe", "Battle.net.exe", "EADesktop.exe",
        "upc.exe", "UbisoftConnect.exe", "HoYoPlay.exe", "launcher.exe",
    };

    /// <summary>True when the exe path looks like a game by location or engine naming.</summary>
    public static bool IsGamePath(string? exePath)
    {
        if (string.IsNullOrEmpty(exePath)) return false;
        var name = Path.GetFileName(exePath);
        if (s_notGames.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase))) return false;
        // Unreal Engine shipping builds: Foo-Win64-Shipping.exe
        if (name.EndsWith("-Shipping.exe", StringComparison.OrdinalIgnoreCase)) return true;
        foreach (var f in s_gameFolders)
            if (exePath.Contains(f, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>Process name matches an entry of the user's list ("game.exe" or "game", case-insensitive).</summary>
    public static bool IsListed(string? processName, IEnumerable<string> list)
    {
        if (string.IsNullOrEmpty(processName)) return false;
        var bare = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? processName[..^4] : processName;
        foreach (var raw in list)
        {
            var e = raw.Trim();
            if (e.Length == 0) continue;
            var eBare = e.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? e[..^4] : e;
            if (string.Equals(eBare, bare, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>The window covers the whole monitor (exclusive or borderless fullscreen).</summary>
    public static bool CoversMonitor(RECT window, RECT monitor) =>
        window.Left <= monitor.Left && window.Top <= monitor.Top && window.Right >= monitor.Right && window.Bottom >= monitor.Bottom;
}
