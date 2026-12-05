using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KingsValley1.Editor;

/// <summary>Reads and writes the portable <c>.kv1level</c> JSON document.</summary>
public static class CustomLevelFormat
{
    public const string FormatId = "kingsvalley1.level";
    public const int CurrentVersion = 1;
    public const string Extension = ".kv1level";
    public const int MaxBytes = 1024 * 1024;
    public const int MaxTextLength = 64;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        MaxDepth = 16,
        WriteIndented = true
    };

    public static byte[] Write(CustomLevel level)
    {
        var dto = new LevelDto
        {
            Format = FormatId,
            Version = CurrentVersion,
            Name = level.Name,
            Author = level.Author,
            Edition = level.Edition == LevelEdition.Cartridge ? "cartridge" : "disk",
            SourceSha1 = level.SourceSha1,
            TemplatePyramid = level.TemplatePyramid + 1,
            DerivedFrom = level.DerivedFrom,
            Rooms = level.Rooms,
            Terrain = Enumerable.Range(0, TerrainGrid.Rows).Select(y => RowHex(level.Terrain, y)).ToArray(),
            Doors = level.Doors.OrderBy(d => d.Slot).Select(d => new DoorDto
            {
                Slot = d.Slot, Room = d.Room, X = d.X, Y = d.Y, Destination = d.Destination, Direction = d.Direction
            }).ToArray(),
            Objects = level.Objects.Select(o => new ObjectDto
            {
                Kind = o.Kind, Room = o.Room, X = o.X, Y = o.Y, Variant = o.Variant
            }).ToArray()
        };
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(dto, Options);
        Read(bytes); // Never write a document this reader would refuse.
        return bytes;
    }

    public static CustomLevel Read(byte[] bytes)
    {
        if (bytes.Length > MaxBytes) throw new InvalidDataException("The level file is larger than 1 MiB.");
        LevelDto dto;
        try
        {
            dto = JsonSerializer.Deserialize<LevelDto>(bytes, Options) ?? throw new InvalidDataException("The level file is empty.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("The level file is not valid King's Valley I level JSON: " + error.Message, error);
        }
        return FromDto(dto);
    }

    private static CustomLevel FromDto(LevelDto dto)
    {
        if (dto.Format != FormatId) throw new InvalidDataException("Not a King's Valley I level file.");
        if (dto.Version != CurrentVersion) throw new InvalidDataException($"Unsupported level version {dto.Version}.");
        string name = Text(dto.Name, "name", required: true);
        string author = Text(dto.Author, "author", required: false);
        var edition = dto.Edition switch
        {
            "cartridge" => LevelEdition.Cartridge,
            "disk" => LevelEdition.Expanded,
            _ => throw new InvalidDataException("Unknown edition.")
        };
        string sha1 = dto.SourceSha1 ?? "";
        if (sha1.Length != 40 || !sha1.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'))
            throw new InvalidDataException("Invalid source SHA-1.");
        if (dto.TemplatePyramid is < 1 or > 60) throw new InvalidDataException("Invalid template pyramid.");
        if (dto.Rooms is < 1 or > CustomLevel.MaxRooms) throw new InvalidDataException("A level has one to three rooms.");
        int width = dto.Rooms * 32;
        var rows = dto.Terrain ?? throw new InvalidDataException("Missing terrain.");
        if (rows.Length != TerrainGrid.Rows) throw new InvalidDataException("Terrain must have 22 rows.");
        var cells = new byte[width * TerrainGrid.Rows];
        for (int y = 0; y < rows.Length; y++)
        {
            string row = rows[y] ?? "";
            if (row.Length != width * 2) throw new InvalidDataException($"Terrain row {y} has the wrong length.");
            for (int x = 0; x < width; x++)
                if (!byte.TryParse(row.AsSpan(x * 2, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out cells[y * width + x]))
                    throw new InvalidDataException($"Terrain row {y} is not hexadecimal.");
        }
        var doors = (dto.Doors ?? []).Select(d => new LevelDoor(d.Slot, d.Room, d.X, d.Y, d.Destination, d.Direction)).ToImmutableArray();
        if (doors.Any(d => d.Slot is < 0 or > 3) || doors.Select(d => d.Slot).Distinct().Count() != doors.Length)
            throw new InvalidDataException("Door slots must be unique and between 0 and 3.");
        var kinds = ObjectKinds.For(edition);
        var objects = (dto.Objects ?? []).Select(o =>
        {
            if (o.Kind == null || !kinds.Contains(o.Kind)) throw new InvalidDataException($"Unknown object kind '{o.Kind}' for this edition.");
            return new LevelObject(o.Kind, o.Room, o.X, o.Y, o.Variant);
        }).ToImmutableArray();
        foreach (var (room, x, y) in doors.Select(d => (d.Room, d.X, d.Y)).Concat(objects.Select(o => (o.Room, o.X, o.Y))))
            if (room < 0 || room >= dto.Rooms || x is < 0 or > 255 || y is < 0 or > 191)
                throw new InvalidDataException("An object or door lies outside the level.");
        if (objects.Any(o => o.Variant is < 0 or > 0x1FF)) throw new InvalidDataException("Invalid object variant.");
        string? derived = dto.DerivedFrom == null ? null : Text(dto.DerivedFrom, "derivedFrom", required: false);
        return new CustomLevel(name, author, edition, sha1, dto.TemplatePyramid - 1, derived, new TerrainGrid(width, cells), doors, objects);
    }

    private static string Text(string? value, string field, bool required)
    {
        value ??= "";
        if (required && value.Trim().Length == 0) throw new InvalidDataException($"The {field} is empty.");
        if (value.Length > MaxTextLength || value.Any(char.IsControl)) throw new InvalidDataException($"The {field} is too long or has control characters.");
        return value;
    }

    private static string RowHex(TerrainGrid terrain, int y)
    {
        var builder = new StringBuilder(terrain.Width * 2);
        for (int x = 0; x < terrain.Width; x++) builder.Append(terrain[x, y].ToString("x2", CultureInfo.InvariantCulture));
        return builder.ToString();
    }

    private sealed class LevelDto
    {
        public string? Format { get; set; }
        public int Version { get; set; }
        public string? Name { get; set; }
        public string? Author { get; set; }
        public string? Edition { get; set; }
        public string? SourceSha1 { get; set; }
        public int TemplatePyramid { get; set; }
        public string? DerivedFrom { get; set; }
        public int Rooms { get; set; }
        public string[]? Terrain { get; set; }
        public DoorDto[]? Doors { get; set; }
        public ObjectDto[]? Objects { get; set; }
    }

    private sealed class DoorDto
    {
        public int Slot { get; set; }
        public int Room { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Destination { get; set; }
        public int Direction { get; set; }
    }

    private sealed class ObjectDto
    {
        public string? Kind { get; set; }
        public int Room { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Variant { get; set; }
    }
}
