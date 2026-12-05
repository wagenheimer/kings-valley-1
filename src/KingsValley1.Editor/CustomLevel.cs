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

    public static ImmutableArray<string> For(LevelEdition edition) => edition == LevelEdition.Cartridge
        ? [Mummy, Gem, Knife, Pickaxe, Stair]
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
    public int Rooms => Terrain.Width / 32;
}
