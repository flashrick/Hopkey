using System.Collections.ObjectModel;
using System.Windows.Media;
using Hopkey.App.Infrastructure;
using Hopkey.App.Launcher;
using Hopkey.App.Mvvm;
using Hopkey.Core.Config;
using Hopkey.Core.Search;
using Hopkey.Core.Search.Providers;
using Hopkey.Core.Util;
using Microsoft.Win32;

namespace Hopkey.App.Favorites;

public sealed class FavoriteTileViewModel : ObservableObject
{
    public required string Path { get; init; }
    public required string Title { get; init; }
    public bool IsFolder { get; init; }
    public bool Missing { get; init; }
    public FileCategory Category { get; init; }
    public string ToolTip => Missing ? Path + "\n" + LocalizationManager.T("Fav.Missing") : Path;

    private ImageSource? _icon;
    public ImageSource? Icon { get => _icon; set => Set(ref _icon, value); }

    public SearchResult ToResult() => new()
    {
        Kind = IsFolder ? ResultKind.Folder : ResultKind.File, Title = Title, Subtitle = Path, Path = Path, IsFavorite = true,
    };
}

public sealed class FileTypeItemViewModel : ObservableObject
{
    public required FileCategory Category { get; init; }
    public required string Name { get; init; }
    public required string Glyph { get; init; }

    private int _count;
    public int Count { get => _count; set => Set(ref _count, value); }

    private bool _isSelected;
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }
}

/// <summary>State of the favorites panel and its type window (docs/FAVORITES-PANEL.md).</summary>
public sealed class FavoritesPanelViewModel : ObservableObject
{
    public const double TileWidth = 110, TileHeight = 102; // 104×96 tile + 6 gap

    private static readonly (FileCategory Cat, string Glyph)[] s_types =
    {
        (FileCategory.All, ""), (FileCategory.Folder, ""), (FileCategory.Document, ""),
        (FileCategory.Image, ""), (FileCategory.Video, ""), (FileCategory.Audio, ""),
        (FileCategory.Archive, ""), (FileCategory.Program, ""), (FileCategory.Code, ""),
        (FileCategory.Other, ""),
    };

    private readonly IconCache _icons;
    private readonly System.Windows.Threading.Dispatcher _ui;
    private List<FavoriteTileViewModel> _all = new();
    private FileCategory _category = FileCategory.All;

    public ObservableCollection<FavoriteTileViewModel> Tiles { get; } = new();
    public ObservableCollection<FileTypeItemViewModel> Types { get; } = new();

    public FavoritesPanelViewModel(IconCache icons, System.Windows.Threading.Dispatcher ui)
    {
        _icons = icons;
        _ui = ui;
    }

    // ------------------------------------------------------------------ layout

    private int _columns = 5, _rows = 3;
    public int Columns { get => _columns; private set { if (Set(ref _columns, value)) LayoutChanged(); } }
    public int Rows { get => _rows; private set { if (Set(ref _rows, value)) LayoutChanged(); } }
    public string GridText => $"{_columns} × {_rows}";
    public double GridWidth => _columns * TileWidth;
    public double GridHeight => _rows * TileHeight;
    /// <summary>Tile area plus room for the scrollbar.</summary>
    public double GridListWidth => GridWidth + 10;
    public double WindowWidth => GridWidth + 20;
    public double WindowHeight => GridHeight + 94;

    private void LayoutChanged()
    {
        OnPropertyChanged(nameof(GridText));
        OnPropertyChanged(nameof(GridWidth));
        OnPropertyChanged(nameof(GridHeight));
        OnPropertyChanged(nameof(GridListWidth));
        OnPropertyChanged(nameof(WindowWidth));
        OnPropertyChanged(nameof(WindowHeight));
        OnPropertyChanged(nameof(KeyHintItems));
    }

    public void SetGrid(int columns, int rows)
    {
        Columns = Math.Clamp(columns, FavoritesPanelSettings.MinColumns, FavoritesPanelSettings.MaxColumns);
        Rows = Math.Clamp(rows, FavoritesPanelSettings.MinRows, FavoritesPanelSettings.MaxRows);
    }

    /// <summary>Footer keycap hints; narrow panels keep only Enter and Esc.</summary>
    public IReadOnlyList<LauncherViewModel.KeyHint> KeyHintItems =>
        LauncherViewModel.ParseHints(LocalizationManager.T(_columns <= 4 ? "Fav.KeyHintsShort" : "Fav.KeyHints"));

    // ------------------------------------------------------------------ data

    private bool _isEmpty;
    /// <summary>No favorites at all.</summary>
    public bool IsEmpty { get => _isEmpty; private set => Set(ref _isEmpty, value); }

    private bool _noMatch;
    /// <summary>Favorites exist but none passes the type/text filter.</summary>
    public bool NoMatch { get => _noMatch; private set => Set(ref _noMatch, value); }

    private string _countText = "";
    public string CountText { get => _countText; private set => Set(ref _countText, value); }

    private string _filter = "";
    public string Filter
    {
        get => _filter;
        set { if (Set(ref _filter, value ?? "")) { OnPropertyChanged(nameof(HasFilter)); Apply(); } }
    }
    public bool HasFilter => _filter.Length > 0;

    private int _selectedIndex = -1;
    public int SelectedIndex
    {
        get => _selectedIndex;
        set { if (Set(ref _selectedIndex, value)) OnPropertyChanged(nameof(Selected)); OnPropertyChanged(nameof(FooterText)); }
    }
    public FavoriteTileViewModel? Selected => _selectedIndex >= 0 && _selectedIndex < Tiles.Count ? Tiles[_selectedIndex] : null;
    public string FooterText => HasMessage ? "" : Selected?.Path ?? "";

    private string? _message;
    public string? Message { get => _message; private set { Set(ref _message, value); OnPropertyChanged(nameof(HasMessage)); OnPropertyChanged(nameof(FooterText)); } }
    public bool HasMessage => !string.IsNullOrEmpty(_message);
    public void ShowMessage(string? m) => Message = m;

    /// <summary>Rebuild from settings: every open starts at "All", no filter, first tile selected.</summary>
    public void Load(IReadOnlyList<FavoriteItem> favorites, int iconPx)
    {
        Message = null;
        bool hideExt = HideKnownExtensions();
        var list = new List<FavoriteTileViewModel>(favorites.Count);
        foreach (var f in favorites)
        {
            if (string.IsNullOrWhiteSpace(f.Path)) continue;
            var path = f.Path;
            bool network = PathUtil.IsNetworkPath(path);
            bool dir, missing;
            if (network)
            {
                // Don't stall the panel on an offline share: no extension → treat as a folder.
                dir = PathUtil.DirectoryExistsFast(path) || string.IsNullOrEmpty(System.IO.Path.GetExtension(path));
                missing = false;
            }
            else
            {
                dir = Directory.Exists(path);
                missing = !dir && !File.Exists(path);
                if (missing) dir = path.Length <= 3 || string.IsNullOrEmpty(System.IO.Path.GetExtension(path));
            }
            string title = !string.IsNullOrEmpty(f.Alias) ? f.Alias!
                : !dir && hideExt && !string.IsNullOrEmpty(System.IO.Path.GetExtension(path)) ? System.IO.Path.GetFileNameWithoutExtension(path)
                : PathUtil.GetDisplayName(path);
            var tile = new FavoriteTileViewModel
            {
                Path = path, Title = title, IsFolder = dir, Missing = missing,
                Category = FileCategoryClassifier.Classify(path, dir),
            };
            tile.Icon = _icons.GetLarge(path, dir, iconPx, img => _ui.BeginInvoke(() => tile.Icon = img));
            list.Add(tile);
        }
        _all = list;
        IsEmpty = list.Count == 0;
        _category = FileCategory.All;
        _filter = "";
        OnPropertyChanged(nameof(Filter));
        OnPropertyChanged(nameof(HasFilter));
        BuildTypes();
        Apply();
    }

    private void BuildTypes()
    {
        Types.Clear();
        foreach (var (cat, glyph) in s_types)
        {
            int n = cat == FileCategory.All ? _all.Count : _all.Count(t => t.Category == cat);
            if (n == 0 && cat != FileCategory.All) continue;
            Types.Add(new FileTypeItemViewModel
            {
                Category = cat, Glyph = glyph, Name = LocalizationManager.T("Fav.Type." + cat), Count = n, IsSelected = cat == _category,
            });
        }
    }

    private void Apply()
    {
        IEnumerable<FavoriteTileViewModel> q = _all;
        if (_category != FileCategory.All) q = q.Where(t => t.Category == _category);
        if (_filter.Trim().Length > 0)
        {
            var query = QueryParser.Parse(_filter, null);
            if (query.Keywords.Count > 0)
                q = q.Where(t => HistorySearchProvider.MatchName(t.Title, query, new List<(int, int)>()) >= 0
                                 || HistorySearchProvider.MatchName(PathUtil.GetDisplayName(t.Path), query, new List<(int, int)>()) >= 0);
        }
        Tiles.Clear();
        foreach (var t in q) Tiles.Add(t);
        NoMatch = !IsEmpty && Tiles.Count == 0;
        CountText = Tiles.Count == _all.Count ? _all.Count.ToString() : $"{Tiles.Count} / {_all.Count}";
        _selectedIndex = -1;
        SelectedIndex = Tiles.Count > 0 ? 0 : -1;
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(FooterText));
    }

    // ------------------------------------------------------------------ type filter

    public void SelectType(FileCategory cat)
    {
        if (_category == cat) return;
        _category = cat;
        foreach (var t in Types) t.IsSelected = t.Category == cat;
        Apply();
    }

    /// <summary>Move the type selection by <paramref name="delta"/>; stops at the ends unless <paramref name="wrap"/>.</summary>
    public bool CycleType(int delta, bool wrap)
    {
        if (Types.Count < 2) return false;
        int i = Types.ToList().FindIndex(t => t.Category == _category);
        int j = i + delta;
        if (wrap) j = ((j % Types.Count) + Types.Count) % Types.Count;
        else j = Math.Clamp(j, 0, Types.Count - 1);
        if (j == i) return false;
        SelectType(Types[j].Category);
        return true;
    }

    // ------------------------------------------------------------------ keyboard

    public void Move(int delta)
    {
        if (Tiles.Count == 0) return;
        int i = _selectedIndex < 0 ? 0 : _selectedIndex + delta;
        SelectedIndex = Math.Clamp(i, 0, Tiles.Count - 1);
    }

    public void SelectEdge(bool first)
    {
        if (Tiles.Count > 0) SelectedIndex = first ? 0 : Tiles.Count - 1;
    }

    public int PageSize => _columns * _rows;

    /// <summary>Explorer's "Hide extensions for known file types" (on by default).</summary>
    private static bool HideKnownExtensions()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
            return k?.GetValue("HideFileExt") is not int v || v != 0;
        }
        catch { return true; }
    }
}
