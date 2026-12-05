namespace KingsValley1.Editor;

public sealed record StoredLevel(string Path, string Name, DateTime ModifiedUtc);

public sealed record StoredCampaign(string Path, CustomCampaign Campaign, DateTime ModifiedUtc);

/// <summary>Custom levels in the user-data folder, separate from saves and extraction generations.</summary>
public sealed class CustomLevelStore(string root)
{
    public string Directory { get; } = System.IO.Path.Combine(System.IO.Path.GetFullPath(root), "Levels");

    public IReadOnlyList<StoredLevel> List()
    {
        if (!System.IO.Directory.Exists(Directory)) return [];
        var result = new List<StoredLevel>();
        foreach (string path in System.IO.Directory.EnumerateFiles(Directory, "*" + CustomLevelFormat.Extension))
        {
            try { result.Add(new(path, Load(path).Name, File.GetLastWriteTimeUtc(path))); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
        }
        return [.. result.OrderByDescending(l => l.ModifiedUtc)];
    }

    public CustomLevel Load(string path)
    {
        var info = new FileInfo(path);
        if (info.Length > CustomLevelFormat.MaxBytes) throw new InvalidDataException("The level file is larger than 1 MiB.");
        return CustomLevelFormat.Read(File.ReadAllBytes(path));
    }

    /// <summary>Saves atomically under a file name derived from the level name; returns the path.</summary>
    public string Save(CustomLevel level, string? existingPath = null)
    {
        System.IO.Directory.CreateDirectory(Directory);
        string path = existingPath != null && IsInside(existingPath) ? System.IO.Path.GetFullPath(existingPath) : UniquePath(level.Name, CustomLevelFormat.Extension);
        WriteAtomic(path, CustomLevelFormat.Write(level));
        return path;
    }

    /// <summary>Deletes a saved level. Only files inside the level folder can be deleted.</summary>
    public void Delete(string path)
    {
        if (!IsInside(path)) throw new InvalidDataException("Only levels in the level folder can be deleted.");
        File.Delete(path);
    }

    public string RecoveryPath => System.IO.Path.Combine(Directory, "Recovery", "recovery" + CustomLevelFormat.Extension);
    private string RecoverySourcePath => System.IO.Path.Combine(Directory, "Recovery", "source.txt");

    /// <summary>Keeps unsaved work safe; <paramref name="sourcePath"/> remembers which saved file it belongs to.</summary>
    public void SaveRecovery(CustomLevel level, string? sourcePath)
    {
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(RecoveryPath)!);
        WriteAtomic(RecoveryPath, CustomLevelFormat.Write(level));
        WriteAtomic(RecoverySourcePath, System.Text.Encoding.UTF8.GetBytes(sourcePath != null && IsInside(sourcePath) ? sourcePath : ""));
    }

    /// <summary>The recovered level and its saved file, or null when there is nothing (or nothing readable) to recover.</summary>
    public (CustomLevel Level, string? SourcePath)? LoadRecovery()
    {
        try
        {
            if (!File.Exists(RecoveryPath)) return null;
            var level = Load(RecoveryPath);
            string source = File.Exists(RecoverySourcePath) ? File.ReadAllText(RecoverySourcePath).Trim() : "";
            return (level, source.Length > 0 && IsInside(source) && File.Exists(source) ? source : null);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void ClearRecovery()
    {
        if (File.Exists(RecoveryPath)) File.Delete(RecoveryPath);
        if (File.Exists(RecoverySourcePath)) File.Delete(RecoverySourcePath);
    }

    private static void WriteAtomic(string path, byte[] bytes)
    {
        string temp = path + ".tmp." + Guid.NewGuid().ToString("N");
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, path, overwrite: true);
    }

    public static string SafeFileName(string name)
    {
        var chars = name.Trim().ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray();
        string stem = string.Join('-', new string(chars).Split('-', StringSplitOptions.RemoveEmptyEntries));
        return stem.Length == 0 ? "level" : stem[..Math.Min(stem.Length, 48)];
    }

    private string UniquePath(string name, string extension)
    {
        string stem = SafeFileName(name);
        string path = System.IO.Path.Combine(Directory, stem + extension);
        for (int n = 2; File.Exists(path); n++) path = System.IO.Path.Combine(Directory, $"{stem}-{n}{extension}");
        return path;
    }

    private bool IsInside(string path, string extension = CustomLevelFormat.Extension)
    {
        string full = System.IO.Path.GetFullPath(path);
        return string.Equals(System.IO.Path.GetDirectoryName(full), Directory, StringComparison.OrdinalIgnoreCase)
            && full.EndsWith(extension, StringComparison.OrdinalIgnoreCase);
    }

    // ---- Campaigns: same folder, own extension ----

    public IReadOnlyList<StoredCampaign> ListCampaigns()
    {
        if (!System.IO.Directory.Exists(Directory)) return [];
        var result = new List<StoredCampaign>();
        foreach (string path in System.IO.Directory.EnumerateFiles(Directory, "*" + CustomCampaignFormat.Extension))
        {
            try { result.Add(new(path, LoadCampaign(path), File.GetLastWriteTimeUtc(path))); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
        }
        return [.. result.OrderBy(c => c.Campaign.Name, StringComparer.OrdinalIgnoreCase)];
    }

    public CustomCampaign LoadCampaign(string path)
    {
        if (new FileInfo(path).Length > CustomLevelFormat.MaxBytes) throw new InvalidDataException("The campaign file is larger than 1 MiB.");
        return CustomCampaignFormat.Read(File.ReadAllBytes(path));
    }

    public string SaveCampaign(CustomCampaign campaign, string? existingPath = null)
    {
        System.IO.Directory.CreateDirectory(Directory);
        string path = existingPath != null && IsInside(existingPath, CustomCampaignFormat.Extension)
            ? System.IO.Path.GetFullPath(existingPath)
            : UniquePath(campaign.Name, CustomCampaignFormat.Extension);
        WriteAtomic(path, CustomCampaignFormat.Write(campaign));
        return path;
    }

    public void DeleteCampaign(string path)
    {
        if (!IsInside(path, CustomCampaignFormat.Extension)) throw new InvalidDataException("Only campaigns in the level folder can be deleted.");
        File.Delete(path);
    }

    /// <summary>Loads each campaign entry; a missing, damaged or out-of-folder entry is null.</summary>
    public IReadOnlyList<CustomLevel?> LoadCampaignLevels(CustomCampaign campaign) =>
        [.. campaign.Levels.Select(file =>
        {
            if (!CustomCampaignFormat.IsLevelFileName(file)) return null;
            string path = System.IO.Path.Combine(Directory, file);
            try { return File.Exists(path) ? Load(path) : null; }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { return (CustomLevel?)null; }
        })];
}
