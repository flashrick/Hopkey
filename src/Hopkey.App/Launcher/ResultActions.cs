using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using Hopkey.App.Infrastructure;
using Hopkey.Core.Config;
using Hopkey.Core.Exclusion;
using Hopkey.Core.History;
using Hopkey.Core.Native;
using Hopkey.Core.Search;
using Hopkey.Core.Util;
using Microsoft.VisualBasic.FileIO;

namespace Hopkey.App.Launcher;

public enum ResultActionKind
{
    Open, OpenFolder, RunAsAdmin, CopyPath, CopyFile, OpenInTerminal, Properties, ExcludeFolder, ToggleFavorite,
    OpenFileLocation, SearchWeb, CopyResult, RemoveHistory, ToggleHideFromHistory, Delete,
}

public static class ResultActions
{
    private static readonly HashSet<string> s_adminExt = new(StringComparer.OrdinalIgnoreCase) { ".exe", ".lnk", ".bat", ".cmd", ".ps1", ".msi", ".com" };

    public static List<ActionItemViewModel> For(SearchResult r, bool isFavorite, bool inHistory, bool hiddenFromHistory)
    {
        var list = new List<ActionItemViewModel>();
        void A(ResultActionKind k, string key, string glyph, string? shortcut = null) =>
            list.Add(new ActionItemViewModel { Kind = k, Name = LocalizationManager.T(key), Glyph = glyph, Shortcut = shortcut });

        switch (r.Kind)
        {
            case ResultKind.File:
                A(ResultActionKind.Open, "Action.Open", "", "Enter");
                A(ResultActionKind.OpenFolder, "Action.OpenFolder", "", "Ctrl+Enter");
                if (r.Path != null && s_adminExt.Contains(Path.GetExtension(r.Path))) A(ResultActionKind.RunAsAdmin, "Action.RunAsAdmin", "", "Shift+Enter");
                A(ResultActionKind.CopyPath, "Action.CopyPath", "", "Ctrl+C");
                A(ResultActionKind.CopyFile, "Action.CopyFile", "");
                A(ResultActionKind.OpenInTerminal, "Action.OpenInTerminal", "");
                A(ResultActionKind.Properties, "Action.Properties", "");
                A(ResultActionKind.ToggleFavorite, isFavorite ? "Action.RemoveFavorite" : "Action.AddFavorite", "");
                A(ResultActionKind.ExcludeFolder, "Action.ExcludeFolder", "");
                A(ResultActionKind.Delete, "Action.Delete", "", "Shift+Del");
                break;
            case ResultKind.Folder:
                A(ResultActionKind.Open, "Action.Open", "", "Enter");
                A(ResultActionKind.OpenFolder, "Action.OpenFolder", "", "Ctrl+Enter");
                A(ResultActionKind.CopyPath, "Action.CopyPath", "", "Ctrl+C");
                A(ResultActionKind.CopyFile, "Action.CopyFolder", "");
                A(ResultActionKind.OpenInTerminal, "Action.OpenInTerminal", "");
                A(ResultActionKind.Properties, "Action.Properties", "");
                A(ResultActionKind.ToggleFavorite, isFavorite ? "Action.RemoveFavorite" : "Action.AddFavorite", "");
                A(ResultActionKind.ExcludeFolder, "Action.ExcludeThisFolder", "");
                A(ResultActionKind.Delete, "Action.Delete", "", "Shift+Del");
                break;
            case ResultKind.App:
                A(ResultActionKind.Open, "Action.Open", "", "Enter");
                if (!r.IsUwp) A(ResultActionKind.RunAsAdmin, "Action.RunAsAdmin", "", "Shift+Enter");
                if (!r.IsUwp) A(ResultActionKind.OpenFileLocation, "Action.OpenFileLocation", "", "Ctrl+Enter");
                if (!r.IsUwp) A(ResultActionKind.CopyPath, "Action.CopyPath", "");
                break;
            case ResultKind.Web:
                A(ResultActionKind.SearchWeb, "Action.SearchWeb", "", "Enter");
                A(ResultActionKind.CopyPath, "Action.CopyPath", "");
                break;
            case ResultKind.Calculator:
                A(ResultActionKind.CopyResult, "Action.CopyResult", "", "Enter");
                break;
        }
        if (inHistory) A(ResultActionKind.RemoveHistory, "Action.RemoveHistory", "");
        if (r.Path != null && r.Kind is ResultKind.File or ResultKind.Folder or ResultKind.App)
            A(ResultActionKind.ToggleHideFromHistory, hiddenFromHistory ? "Action.ShowInHistory" : "Action.HideFromHistory", hiddenFromHistory ? "" : "");
        return list;
    }
}

/// <summary>Executes launcher actions. Returns true if the launcher should hide afterwards.</summary>
public sealed class ActionExecutor
{
    private readonly HistoryStore _history;
    private readonly SettingsStore _settings;
    private readonly Func<string, int> _removeFromIndex;

    public ActionExecutor(HistoryStore history, SettingsStore settings, Func<string, int> removeFromIndex)
    {
        _history = history;
        _settings = settings;
        _removeFromIndex = removeFromIndex;
    }

    public static UsageKind ToUsage(ResultKind k) => k switch
    {
        ResultKind.Folder => UsageKind.Folder,
        ResultKind.App => UsageKind.App,
        ResultKind.Web => UsageKind.Web,
        ResultKind.Calculator => UsageKind.Calculator,
        ResultKind.Command => UsageKind.Command,
        _ => UsageKind.File,
    };

    public void RecordLaunch(SearchResult r, string? query)
    {
        if (r.Path == null || r.Kind is ResultKind.Web or ResultKind.Calculator) return;
        _history.RecordLaunch(r.Path, ToUsage(r.Kind), query);
        if (r.Kind == ResultKind.Folder) _history.RecordFolderVisit(r.Path, FolderVisitSource.Launcher);
        else if (r.Kind == ResultKind.File && PathUtil.GetParent(r.Path) is { } parent) _history.RecordFolderVisit(parent, FolderVisitSource.Launcher);
    }

    /// <summary>Execute; throws on failure (caller shows the message).</summary>
    public bool Execute(SearchResult r, ResultActionKind action, string? query, Window? owner)
    {
        var path = r.Path;
        switch (action)
        {
            case ResultActionKind.Open:
                if (r.Kind == ResultKind.Calculator) return Execute(r, ResultActionKind.CopyResult, query, owner);
                if (r.Kind == ResultKind.Web) return Execute(r, ResultActionKind.SearchWeb, query, owner);
                if (path == null) return false;
                // Always as the signed-in user, even when Hopkey runs elevated (only RunAsAdmin elevates).
                if (r.IsUwp || path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
                    UnelevatedShell.Open("explorer.exe", "\"" + path + "\"");
                else
                    UnelevatedShell.Open(path, null, r.Kind == ResultKind.Folder ? null : PathUtil.GetParent(path));
                RecordLaunch(r, query);
                return true;
            case ResultActionKind.OpenFolder:
            case ResultActionKind.OpenFileLocation:
                if (path == null) return false;
                if (!Shell32.OpenFolderAndSelect(path))
                    UnelevatedShell.Open("explorer.exe", $"/select,\"{path}\"");
                RecordLaunch(r, query);
                return true;
            case ResultActionKind.RunAsAdmin:
                if (path == null) return false;
                if (Shell32.ShellExecute(path, null, "runas", PathUtil.GetParent(path))) RecordLaunch(r, query);
                return true;
            case ResultActionKind.CopyPath:
                if (path == null) return false;
                Clipboard.SetText(path);
                return true;
            case ResultActionKind.CopyFile:
                if (path == null) return false;
                var sc = new StringCollection { path };
                Clipboard.SetFileDropList(sc);
                return true;
            case ResultActionKind.OpenInTerminal:
            {
                if (path == null) return false;
                var dir = r.Kind == ResultKind.Folder ? path : PathUtil.GetParent(path) ?? path;
                OpenTerminal(dir);
                return true;
            }
            case ResultActionKind.Properties:
                if (path == null) return false;
                Shell32.ShellExecute(path, null, "properties", null, IntPtr.Zero, invokeIdList: true);
                return true;
            case ResultActionKind.ExcludeFolder:
            {
                if (path == null) return false;
                var dir = r.Kind == ResultKind.Folder ? path : PathUtil.GetParent(path);
                if (dir == null) return false;
                var answer = MessageBox.Show(owner!, LocalizationManager.F("Launcher.ConfirmExclude", dir), LocalizationManager.T("AppName"),
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return false;
                _settings.Update(s =>
                {
                    if (!s.Exclusion.Rules.Any(x => x.Kind == ExclusionKind.Path && PathUtil.Equal(PathUtil.Normalize(x.Pattern), dir)))
                        s.Exclusion.Rules.Add(new ExclusionRule(ExclusionKind.Path, dir, ExclusionTarget.DirectoriesOnly));
                });
                return false;
            }
            case ResultActionKind.ToggleFavorite:
            {
                if (path == null) return false;
                // Files are favorited themselves (not their folder); favorites are listed first in results.
                var target = PathUtil.TrimEndSeparator(path);
                _settings.Update(s =>
                {
                    int idx = s.Favorites.FindIndex(f => PathUtil.Equal(f.Path, target));
                    if (idx >= 0) s.Favorites.RemoveAt(idx);
                    else s.Favorites.Add(new FavoriteItem(target));
                });
                return false;
            }
            case ResultActionKind.SearchWeb:
                if (path == null) return false;
                UnelevatedShell.Open(path);
                return true;
            case ResultActionKind.CopyResult:
                Clipboard.SetText(r.CopyText ?? r.Title);
                return true;
            case ResultActionKind.RemoveHistory:
                if (path != null) _history.Remove(path);
                return false;
            case ResultActionKind.ToggleHideFromHistory:
                if (path != null) _history.SetHidden(path, !_history.IsHidden(path));
                return false;
            case ResultActionKind.Delete:
            {
                if (path == null || r.Kind is not (ResultKind.File or ResultKind.Folder)) return false;
                bool isDir = r.Kind == ResultKind.Folder;
                var answer = MessageBox.Show(owner!, LocalizationManager.F(isDir ? "Launcher.ConfirmDeleteFolder" : "Launcher.ConfirmDelete", path),
                    LocalizationManager.T("AppName"), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                if (answer != MessageBoxResult.Yes) return false;
                // Recycle Bin, so the user can restore it. Already gone on disk → just drop it from the index.
                if (isDir ? Directory.Exists(path) : File.Exists(path))
                {
                    if (isDir)
                        FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                    else
                        FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                }
                _removeFromIndex(path);
                _history.Remove(path);
                return false;
            }
        }
        return false;
    }

    public static void OpenTerminal(string dir)
    {
        var psArgs = $"-NoExit -Command Set-Location -LiteralPath '{dir.Replace("'", "''")}'";
        if (ElevationHelper.IsSelfElevated)
        {
            // The Explorer hand-off can't report "not found", so pick the terminal up front.
            var wt = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "wt.exe");
            if (File.Exists(wt)) UnelevatedShell.Open("wt.exe", $"-d \"{dir}\"");
            else UnelevatedShell.Open("powershell.exe", psArgs, dir);
            return;
        }
        try
        {
            Shell32.ShellExecute("wt.exe", $"-d \"{dir}\"");
        }
        catch (Win32Exception)
        {
            Shell32.ShellExecute("powershell.exe", psArgs, null, dir);
        }
    }
}
