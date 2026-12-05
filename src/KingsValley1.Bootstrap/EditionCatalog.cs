using KingsValley1.Extraction.Disks;

namespace KingsValley1.Bootstrap;

public enum EditionKind { OriginalCartridge, ExpandedDisk }

public enum EditionAvailability { NotFound, FoundInFolder, Ready }

public sealed record EditionEntry(
    EditionKind Kind,
    string Title,
    string ShortTitle,
    EditionAvailability Availability,
    string? CachedSha1,
    string? FilePath,
    string FormatHint,
    string ReleaseHint,
    string HashHint)
{
    public string StatusTag => Availability switch
    {
        EditionAvailability.Ready => "READY",
        EditionAvailability.FoundInFolder => "FOUND",
        _ => "NOT FOUND"
    };

    public bool IsAvailable => Availability != EditionAvailability.NotFound;
}

public static class EditionCatalog
{
    public static readonly string[] OriginalSha1s =
    [
        "dda0d1bf4da8b159d08add8b7f4dc75da3e6e242",
        "bbbb29b2b4e627e874107faed8445843380b0414",
        "43dc3911b9a336bb7b17bdbe6e48464e01f2c425",
        "a4383f789482a9e868a9f136aa722129673c2a81"
    ];

    public static EditionEntry[] Discover(FirstRunCache cache, IEnumerable<string>? searchDirectories = null)
    {
        string? readyOriginal = null;
        foreach (string sha1 in OriginalSha1s)
        {
            if (cache.LoadCachedBytes(sha1) != null && cache.HasValidatedGeneration(sha1))
            {
                readyOriginal = sha1;
                break;
            }
        }
        string? readyExpanded = cache.LoadCachedBytes(ExpandedDisk.Sha1) != null && cache.HasValidatedGeneration(ExpandedDisk.Sha1)
            ? ExpandedDisk.Sha1
            : null;

        string? foundOriginalPath = null;
        string? foundExpandedPath = null;
        var dirs = (searchDirectories ?? DefaultSearchDirectories())
            .Where(d => !string.IsNullOrWhiteSpace(d) && Directory.Exists(d))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (string dir in dirs)
        {
            if (readyOriginal != null && readyExpanded != null) break;
            if (foundOriginalPath != null && foundExpandedPath != null) break;
            // Listed eagerly: a lazy listing throws while it is walked, outside this try.
            string[] files;
            try { files = Directory.GetFiles(dir); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.WriteLine($"[EditionCatalog] skipped unreadable folder '{dir}': {ex.Message}");
                continue;
            }
            foreach (string file in files)
            {
                string ext = Path.GetExtension(file);
                bool isBin = ext.Equals(".bin", StringComparison.OrdinalIgnoreCase);
                if (!ext.Equals(".rom", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".dsk", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".zip", StringComparison.OrdinalIgnoreCase) && !isBin)
                    continue;
                try
                {
                    // .bin is a generic extension: only files with a supported source size are read.
                    if (isBin && new FileInfo(file).Length is not (16384 or 737280)) continue;
                    byte[] bytes = RomSelection.Read(file);
                    if (ExpandedDisk.Matches(bytes))
                        foundExpandedPath ??= file;
                    else
                        foundOriginalPath ??= file;
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
            }
        }

        var original = new EditionEntry(
            EditionKind.OriginalCartridge,
            "ORIGINAL (15 PYRAMIDS)",
            "ORIGINAL (15)",
            readyOriginal != null ? EditionAvailability.Ready : foundOriginalPath != null ? EditionAvailability.FoundInFolder : EditionAvailability.NotFound,
            readyOriginal,
            foundOriginalPath,
            "16 KB MSX ROM (.ROM OR .ZIP)",
            "KING'S VALLEY (1985 KONAMI RC-727)",
            "SHA1: DDA0D1BF / BBBB29B2 / 43DC / A438");

        var expanded = new EditionEntry(
            EditionKind.ExpandedDisk,
            "EXPANDED (60 PYRAMIDS)",
            "EXPANDED (60)",
            readyExpanded != null ? EditionAvailability.Ready : foundExpandedPath != null ? EditionAvailability.FoundInFolder : EditionAvailability.NotFound,
            readyExpanded,
            foundExpandedPath,
            "720 KB MSX DISK 2 (.DSK OR .ZIP)",
            "KONAMI GAME COLLECTION VOL.1 (1988)",
            "SHA1: 906F91A8E86DFAF2D2321C27B5B5565B");

        return [original, expanded];
    }

    public static byte[] LoadSourceBytes(FirstRunCache cache, EditionEntry entry)
    {
        if (entry.CachedSha1 != null && cache.LoadCachedBytes(entry.CachedSha1) is { } cached)
            return cached;
        if (entry.FilePath != null && File.Exists(entry.FilePath))
            return RomSelection.Read(entry.FilePath);
        throw new FileNotFoundException("No source file is available for " + entry.Title);
    }

    public static IEnumerable<string> DefaultSearchDirectories()
    {
        string exeDir = AppContext.BaseDirectory;
        string cwd = Directory.GetCurrentDirectory();
        return
        [
            exeDir,
            Path.Combine(exeDir, "roms"),
            cwd,
            Path.Combine(cwd, "roms")
        ];
    }
}
