using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KingsValley1.Editor;

/// <summary>
/// An ordered list of saved levels played as one game. Entry N is played in pyramid slot N, a door's destination
/// is a campaign entry number, and leaving the last entry through any door finishes the campaign.
/// Levels are referenced by file name in the same level folder, so editing a level updates every campaign using it.
/// </summary>
public sealed record CustomCampaign(string Name, LevelEdition Edition, string SourceSha1, ImmutableArray<string> Levels)
{
    public CustomCampaign WithLevels(IEnumerable<string> levels) => this with { Levels = [.. levels] };
}

/// <summary>Reads and writes the <c>.kv1campaign</c> JSON document.</summary>
public static class CustomCampaignFormat
{
    public const string FormatId = "kingsvalley1.campaign";
    public const int CurrentVersion = 1;
    public const string Extension = ".kv1campaign";
    /// <summary>The disk has the most pyramids (60); a campaign never needs more entries than that.</summary>
    public const int MaxEntries = 60;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 8,
        WriteIndented = true
    };

    public static byte[] Write(CustomCampaign campaign)
    {
        var dto = new CampaignDto
        {
            Format = FormatId,
            Version = CurrentVersion,
            Name = campaign.Name,
            Edition = campaign.Edition == LevelEdition.Cartridge ? "cartridge" : "disk",
            SourceSha1 = campaign.SourceSha1,
            Levels = [.. campaign.Levels]
        };
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(dto, Options);
        Read(bytes);
        return bytes;
    }

    public static CustomCampaign Read(byte[] bytes)
    {
        if (bytes.Length > CustomLevelFormat.MaxBytes) throw new InvalidDataException("The campaign file is larger than 1 MiB.");
        CampaignDto dto;
        try
        {
            dto = JsonSerializer.Deserialize<CampaignDto>(bytes, Options) ?? throw new InvalidDataException("The campaign file is empty.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("The campaign file is not valid King's Valley I campaign JSON: " + error.Message, error);
        }
        if (dto.Format != FormatId) throw new InvalidDataException("Not a King's Valley I campaign file.");
        if (dto.Version != CurrentVersion) throw new InvalidDataException($"Unsupported campaign version {dto.Version}.");
        string name = (dto.Name ?? "").Trim();
        if (name.Length == 0 || name.Length > CustomLevelFormat.MaxTextLength || name.Any(char.IsControl))
            throw new InvalidDataException("The campaign name is empty, too long or has control characters.");
        var edition = dto.Edition switch
        {
            "cartridge" => LevelEdition.Cartridge,
            "disk" => LevelEdition.Expanded,
            _ => throw new InvalidDataException("Unknown edition.")
        };
        string sha1 = dto.SourceSha1 ?? "";
        if (sha1.Length != 40 || !sha1.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'))
            throw new InvalidDataException("Invalid source SHA-1.");
        var levels = dto.Levels ?? [];
        if (levels.Length > MaxEntries) throw new InvalidDataException($"A campaign has at most {MaxEntries} levels.");
        foreach (string? file in levels)
            if (!IsLevelFileName(file)) throw new InvalidDataException($"'{file}' is not a level file name.");
        return new CustomCampaign(name, edition, sha1, [.. levels!]);
    }

    /// <summary>A bare <c>name.kv1level</c> in the level folder: no folders, no parent references.</summary>
    public static bool IsLevelFileName(string? file) =>
        file is { Length: > 0 and <= 80 }
        && file.EndsWith(CustomLevelFormat.Extension, StringComparison.OrdinalIgnoreCase)
        && file.IndexOfAny(['/', '\\', ':']) < 0
        && !file.StartsWith('.')
        && file.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');

    private sealed class CampaignDto
    {
        public string? Format { get; set; }
        public int Version { get; set; }
        public string? Name { get; set; }
        public string? Edition { get; set; }
        public string? SourceSha1 { get; set; }
        public string?[]? Levels { get; set; }
    }
}

public sealed record CampaignIssue(IssueSeverity Severity, int Entry, string Message);

/// <summary>Checks that a campaign can be played: every level loads, has no errors and links to existing entries.</summary>
public static class CampaignValidator
{
    /// <param name="levels">The loaded level for each entry, or null when the file is missing or unreadable.</param>
    public static IReadOnlyList<CampaignIssue> Validate(CustomCampaign campaign, IReadOnlyList<CustomLevel?> levels, ValidationContext context)
    {
        var issues = new List<CampaignIssue>();
        if (levels.Count == 0) issues.Add(new(IssueSeverity.Error, 0, "The campaign has no levels."));
        if (levels.Count > context.PyramidCount)
            issues.Add(new(IssueSeverity.Error, context.PyramidCount + 1, $"This edition plays at most {context.PyramidCount} levels."));
        for (int i = 0; i < levels.Count; i++)
        {
            int entry = i + 1;
            if (levels[i] is not { } level) { issues.Add(new(IssueSeverity.Error, entry, $"Level {entry} ({campaign.Levels[i]}) is missing or damaged.")); continue; }
            if (level.SourceSha1 != campaign.SourceSha1 || level.Edition != campaign.Edition)
                issues.Add(new(IssueSeverity.Error, entry, $"Level {entry} was made for another cartridge or disk."));
            var levelContext = LevelContext(context, levels.Count, i);
            if (LevelValidator.Validate(level, levelContext).FirstOrDefault(x => x.Severity == IssueSeverity.Error) is { } error)
                issues.Add(new(IssueSeverity.Error, entry, $"Level {entry}: {error.Message}"));
        }
        foreach (int unreachable in UnreachableEntries(levels))
            issues.Add(new(IssueSeverity.Warning, unreachable, $"No door leads to level {unreachable}."));
        return issues;
    }

    /// <summary>
    /// Door destinations are campaign entries, except on the last entry, whose doors end the campaign and may name
    /// any pyramid the edition has.
    /// </summary>
    public static ValidationContext LevelContext(ValidationContext context, int count, int index) =>
        index == count - 1 ? context : context with { PyramidCount = Math.Max(1, count) };

    /// <summary>Entries no chain of doors from entry 1 reaches. The last entry's doors end the campaign.</summary>
    public static IReadOnlyList<int> UnreachableEntries(IReadOnlyList<CustomLevel?> levels)
    {
        if (levels.Count == 0) return [];
        var seen = new HashSet<int> { 1 };
        var queue = new Queue<int>([1]);
        while (queue.Count > 0)
        {
            int entry = queue.Dequeue();
            if (entry == levels.Count || levels[entry - 1] is not { } level) continue;
            foreach (var door in level.Doors)
                if (door.Destination >= 1 && door.Destination <= levels.Count && seen.Add(door.Destination)) queue.Enqueue(door.Destination);
        }
        return [.. Enumerable.Range(1, levels.Count).Where(e => !seen.Contains(e))];
    }
}
