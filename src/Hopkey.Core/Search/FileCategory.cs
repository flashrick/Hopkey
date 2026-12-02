namespace Hopkey.Core.Search;

/// <summary>Coarse file type for the favorites panel's type filter. Order = display order.</summary>
public enum FileCategory { All, Folder, Document, Image, Video, Audio, Archive, Program, Code, Other }

/// <summary>Classifies a path by extension (case-insensitive). Pure; no disk access.</summary>
public static class FileCategoryClassifier
{
    private static readonly Dictionary<string, FileCategory> s_byExt = Build();

    private static Dictionary<string, FileCategory> Build()
    {
        var d = new Dictionary<string, FileCategory>(StringComparer.OrdinalIgnoreCase);
        void Add(FileCategory c, string exts)
        {
            foreach (var e in exts.Split(' ', StringSplitOptions.RemoveEmptyEntries)) d["." + e] = c;
        }
        Add(FileCategory.Document, "doc docx docm rtf odt wps txt md pdf xps epub xls xlsx xlsm csv ods et ppt pptx odp dps one");
        Add(FileCategory.Image, "png jpg jpeg gif bmp webp svg ico tif tiff heic heif avif psd raw cr2 nef");
        Add(FileCategory.Video, "mp4 mkv avi mov wmv flv webm m4v m2ts rmvb 3gp");
        Add(FileCategory.Audio, "mp3 wav flac aac m4a ogg wma opus ape mid midi");
        Add(FileCategory.Archive, "zip rar 7z tar gz tgz bz2 xz zst cab iso");
        Add(FileCategory.Program, "exe msi msix appx lnk url appref-ms com scr");
        // .ts is TypeScript far more often than an MPEG transport stream on a developer's favorites list.
        Add(FileCategory.Code, "c h cpp hpp cc cs csproj sln java kt go rs py rb php js mjs ts tsx jsx vue html htm css scss less json xml yaml yml toml ini sql sh bat cmd ps1 psm1 lua swift dart r");
        return d;
    }

    public static FileCategory Classify(string path, bool isFolder)
    {
        if (isFolder) return FileCategory.Folder;
        var ext = Path.GetExtension(path);
        return !string.IsNullOrEmpty(ext) && s_byExt.TryGetValue(ext, out var c) ? c : FileCategory.Other;
    }
}
