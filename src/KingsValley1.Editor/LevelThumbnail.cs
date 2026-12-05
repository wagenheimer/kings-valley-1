using KingsValley1.Extraction.Rooms;

namespace KingsValley1.Editor;

/// <summary>What one pixel of a <see cref="LevelThumbnail"/> shows. Later values win when pixels are merged.</summary>
public enum ThumbnailPixel : byte
{
    Outside,
    Empty,
    Stair,
    Soft,
    Wall,
    Mechanism,
    Tool,
    Mummy,
    Gem,
    Door,
}

/// <summary>
/// A schematic picture of a level for the level browser: one pixel per terrain cell, with objects as small marks.
/// Rooms sit side by side in their room order, separated by a one-pixel gap. It reads only level data, so it
/// needs no cartridge artwork. The idea follows King's Valley II's StageThumbnail (same author, adapted to this
/// game's tile families and object kinds); no code was copied.
/// </summary>
public sealed record LevelThumbnail(int Width, int Height, ThumbnailPixel[] Pixels)
{
    public const int RoomWidth = 32, RoomHeight = TerrainGrid.Rows;

    public ThumbnailPixel At(int x, int y) => Pixels[y * Width + x];

    public static LevelThumbnail Of(CustomLevel level)
    {
        ArgumentNullException.ThrowIfNull(level);
        int rooms = level.Rooms, width = rooms * (RoomWidth + 1) - 1;
        var image = new LevelThumbnail(width, RoomHeight, new ThumbnailPixel[width * RoomHeight]);
        int[][]? background = null;
        // The native assembler walks each staircase to its endpoint; without it only the raw terrain is shown.
        try { background = NativeRoomAssembler.Assemble(LevelConverter.ToNative(level)).Background; }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
        for (int room = 0; room < rooms; room++)
            for (int y = 0; y < RoomHeight; y++)
                for (int x = 0; x < RoomWidth; x++)
                {
                    int column = room * RoomWidth + x;
                    int tile = background?[y][column] ?? level.Terrain[column, y];
                    image.Set(room, x, y, Classify(tile, x));
                }
        foreach (var o in level.Objects)
        {
            var (kind, w, h, dy) = o.Kind switch
            {
                ObjectKinds.Gem => (ThumbnailPixel.Gem, 2, 2, -1),
                ObjectKinds.Mummy => (ThumbnailPixel.Mummy, 2, 2, 0),
                ObjectKinds.Knife or ObjectKinds.Pickaxe => (ThumbnailPixel.Tool, 1, 1, 0),
                ObjectKinds.RotatingDoor or ObjectKinds.TrapWall => (ThumbnailPixel.Mechanism, 2, 2, 0),
                _ => (ThumbnailPixel.Outside, 0, 0, 0) // stairs are already part of the terrain
            };
            image.Mark(o.Room, o.CellX, o.CellY + dy, w, h, kind);
        }
        foreach (var door in level.Doors) image.Mark(door.Room, door.Left, door.Top, LevelDoor.Width, LevelDoor.Height, ThumbnailPixel.Door);
        return image;
    }

    /// <summary>
    /// Tile families as the game's own motion and pickaxe code reads them: 0x10 bricks (diggable when the low nibble
    /// is below 4, never in the edge columns), 0x50 solid platforms, 0x15-0x18 and 0x20-0x23 stair steps.
    /// </summary>
    public static ThumbnailPixel Classify(int tile, int roomColumn) => tile switch
    {
        0 => ThumbnailPixel.Empty,
        >= 0x15 and <= 0x18 or >= 0x20 and <= 0x23 => ThumbnailPixel.Stair,
        _ when (tile & 0xF0) == 0x10 && (tile & 0x0F) < 4 && roomColumn is > 0 and < RoomWidth - 1 => ThumbnailPixel.Soft,
        _ when (tile & 0xF0) is 0x10 or 0x50 => ThumbnailPixel.Wall,
        _ => ThumbnailPixel.Empty
    };

    /// <summary>
    /// A smaller copy where each pixel covers <paramref name="factor"/> x <paramref name="factor"/> source pixels and
    /// keeps the most important one, so marks survive the reduction.
    /// </summary>
    public LevelThumbnail Reduce(int factor)
    {
        if (factor < 1) throw new ArgumentOutOfRangeException(nameof(factor));
        int width = (Width + factor - 1) / factor, height = (Height + factor - 1) / factor;
        var pixels = new ThumbnailPixel[width * height];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                ref var target = ref pixels[(y / factor) * width + x / factor];
                if (At(x, y) > target) target = At(x, y);
            }
        return new(width, height, pixels);
    }

    private void Set(int room, int x, int y, ThumbnailPixel value) => Pixels[y * Width + room * (RoomWidth + 1) + x] = value;

    private void Mark(int room, int left, int top, int width, int height, ThumbnailPixel kind)
    {
        if (room < 0 || room * (RoomWidth + 1) >= Width) return;
        for (int y = Math.Max(0, top); y < Math.Min(RoomHeight, top + height); y++)
            for (int x = Math.Max(0, left); x < Math.Min(RoomWidth, left + width); x++)
                Set(room, x, y, kind);
    }
}
