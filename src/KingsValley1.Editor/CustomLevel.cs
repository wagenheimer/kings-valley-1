using System.Collections.Immutable;

namespace KingsValley1.Editor;

public enum LevelEdition { Cartridge, Expanded }

/// <summary>Object kinds, spelled as the stage decoders spell them.</summary>
public static class ObjectKinds
{
    public const string Mummy = "mummy", Gem = "gem", Knife = "knife", Pickaxe = "pickaxe",
        RotatingDoor = "rotatingDoor", TrapWall = "trapWall", Stair = "stair";

    /// <summary>Native record order. Object indices follow it, as in the cartridge and disk tables.</summary>
    public static readonly ImmutableArray<string> NativeOrder = [Mummy, Gem, Knife, Pickaxe, RotatingDoor, TrapWall, Stair];

    /// <summary>
    /// What each edition's stage tables can hold. The cartridge has rotating doors (pyramid 2 and others) and trap
    /// walls (seven pyramids) as well as stairs; the disk draws its stairs into the terrain and has no stair records.
    /// </summary>
    public static ImmutableArray<string> For(LevelEdition edition) => edition == LevelEdition.Cartridge
        ? [Mummy, Gem, Knife, Pickaxe, RotatingDoor, TrapWall, Stair]
        : [Mummy, Gem, Knife, Pickaxe, RotatingDoor, TrapWall];
}

/// <summary>
/// One placed object. X and Y are pixels inside the room, as the game stores them.
/// Variant keeps the native meaning lossless: gem = colour byte, mummy = type, stair = direction bit,
/// rotating door = flag byte plus orientation in bit 8. Other kinds use 0.
/// </summary>
public sealed record LevelObject(string Kind, int Room, int X, int Y, int Variant)
{
    public int CellX => X / 8;
    public int CellY => Y / 8;
}

/// <summary>An exit door slot (0-3). Destination is the 1-based pyramid; direction is 1, 2, 4 or 8.</summary>
public sealed record LevelDoor(int Slot, int Room, int X, int Y, int Destination, int Direction)
{
    public const int Width = 5, Height = 3;
    /// <summary>Top-left map cell of the 5x3 door art, matching ExitDoor.ApplyMap.</summary>
    public int Left => (X - 16) / 8;
    public int Top => (Y - 8) / 8;
}

/// <summary>Immutable 22-row terrain of tile IDs. Edits return a new grid.</summary>
public sealed class TerrainGrid
{
    public const int Rows = 22;
    private readonly byte[] _cells;

    public int Width { get; }

    public TerrainGrid(int width, byte[] cells)
    {
        if (width is not (32 or 64 or 96)) throw new ArgumentOutOfRangeException(nameof(width));
        if (cells.Length != width * Rows) throw new ArgumentException("Terrain size does not match its width.", nameof(cells));
        Width = width;
        _cells = cells.ToArray();
    }

    public static TerrainGrid Empty(int rooms) => new(rooms * 32, new byte[rooms * 32 * Rows]);

    public byte this[int x, int y] => _cells[y * Width + x];

    public bool Contains(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Rows;

    public TerrainGrid With(int x, int y, byte tile)
    {
        if (!Contains(x, y)) throw new ArgumentOutOfRangeException(nameof(x));
        if (this[x, y] == tile) return this;
        var copy = _cells.ToArray();
        copy[y * Width + x] = tile;
        return new TerrainGrid(Width, copy);
    }

    public IEnumerable<byte> Cells => _cells;

    /// <summary>Applies many cell changes with one copy.</summary>
    public TerrainGrid WithCells(IEnumerable<(int X, int Y, byte Tile)> changes)
    {
        byte[]? copy = null;
        foreach (var (x, y, tile) in changes)
        {
            if (!Contains(x, y) || (copy ?? _cells)[y * Width + x] == tile) continue;
            copy ??= _cells.ToArray();
            copy[y * Width + x] = tile;
        }
        return copy == null ? this : new TerrainGrid(Width, copy);
    }

    /// <summary>Inserts a 32-column room at <paramref name="room"/>, filled by <paramref name="cell"/>.</summary>
    public TerrainGrid WithRoomInserted(int room, Func<int, int, byte> cell)
    {
        int rooms = Width / 32;
        if (room < 0 || room > rooms || rooms >= 3) throw new ArgumentOutOfRangeException(nameof(room));
        int width = Width + 32;
        var cells = new byte[width * Rows];
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < width; x++)
            {
                int r = x / 32;
                cells[y * width + x] = r == room ? cell(x % 32, y) : this[r < room ? x : x - 32, y];
            }
        return new TerrainGrid(width, cells);
    }

    public TerrainGrid WithRoomRemoved(int room)
    {
        int rooms = Width / 32;
        if (room < 0 || room >= rooms || rooms == 1) throw new ArgumentOutOfRangeException(nameof(room));
        int width = Width - 32;
        var cells = new byte[width * Rows];
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < width; x++)
                cells[y * width + x] = this[x / 32 < room ? x : x + 32, y];
        return new TerrainGrid(width, cells);
    }

    public bool SameAs(TerrainGrid other) => Width == other.Width && _cells.AsSpan().SequenceEqual(other._cells);
}

public sealed record CustomLevel(
    string Name,
    string Author,
    LevelEdition Edition,
    string SourceSha1,
    int TemplatePyramid,
    string? DerivedFrom,
    TerrainGrid Terrain,
    ImmutableArray<LevelDoor> Doors,
    ImmutableArray<LevelObject> Objects)
{
    public const int MaxRooms = 3;
    /// <summary>The cartridge packs the room into one bit, so it holds two rooms; the disk holds three.</summary>
    public static int MaxRoomsFor(LevelEdition edition) => edition == LevelEdition.Cartridge ? 2 : 3;
    public int Rooms => Terrain.Width / 32;
}
