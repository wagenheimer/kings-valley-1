using System.Collections.Immutable;
using KingsValley1.Extraction.Stages;

namespace KingsValley1.Editor;

/// <summary>Converts between decoded native stages and editable custom levels, losslessly for the fields the game reads.</summary>
public static class LevelConverter
{
    public static CustomLevel FromNative(NativeStage stage, LevelEdition edition, string sourceSha1, int pyramidIndex)
    {
        if (stage.Width is not (32 or 64 or 96) || stage.Terrain.Length != TerrainGrid.Rows)
            throw new InvalidDataException("Unsupported native stage dimensions.");
        var cells = new byte[stage.Width * TerrainGrid.Rows];
        for (int y = 0; y < TerrainGrid.Rows; y++)
            for (int x = 0; x < stage.Width; x++)
            {
                int tile = stage.Terrain[y][x];
                if (tile is < 0 or > 255) throw new InvalidDataException("Terrain tile outside byte range.");
                cells[y * stage.Width + x] = (byte)tile;
            }
        var doors = stage.Doors
            .Where(d => d.Exists && d.Position != null)
            .Select(d => new LevelDoor(d.Slot, d.Position!.Room, d.Position.X, d.Position.Y, d.DestinationPyramid ?? 1, d.Direction ?? 1))
            .ToImmutableArray();
        var objects = stage.Objects
            .Select(o => new LevelObject(o.Kind, o.Position.Room, o.Position.X, o.Position.Y, VariantOf(o)))
            .ToImmutableArray();
        string editionName = edition == LevelEdition.Cartridge ? "cartridge" : "disk";
        return new CustomLevel($"Pyramid {pyramidIndex + 1:00} copy", "", edition, sourceSha1, pyramidIndex,
            $"{editionName} pyramid {pyramidIndex + 1:00}", new TerrainGrid(stage.Width, cells), doors, objects);
    }

    public static NativeStage ToNative(CustomLevel level)
    {
        int width = level.Terrain.Width;
        int[][] terrain = Enumerable.Range(0, TerrainGrid.Rows)
            .Select(y => Enumerable.Range(0, width).Select(x => (int)level.Terrain[x, y]).ToArray())
            .ToArray();
        var doors = Enumerable.Range(0, 4).Select(slot =>
        {
            var door = level.Doors.FirstOrDefault(d => d.Slot == slot);
            if (door == null) return new NativeDoor(slot, false, [255], null, null, null);
            int[] raw = level.Edition == LevelEdition.Cartridge
                ? [door.Y, (door.X & 0xF8) | (door.Room & 1), (door.Destination << 4) | door.Direction]
                : [door.Y, door.X, door.Room, door.Destination, door.Direction];
            return new NativeDoor(slot, true, raw, new NativePosition(door.Y, door.X, door.Room), door.Destination, door.Direction);
        }).ToArray();
        var objects = level.Objects
            .Select((o, index) => (o, index))
            .OrderBy(p => ObjectKinds.NativeOrder.IndexOf(p.o.Kind))
            .ThenBy(p => p.index)
            .Select(p => new NativeObject(p.o.Kind, RawOf(p.o, level.Edition), new NativePosition(p.o.Y, p.o.X, p.o.Room)))
            .ToArray();
        return new NativeStage(0, 0, width, [], terrain, doors, objects);
    }

    public static int VariantOf(NativeObject o) => o.Kind switch
    {
        ObjectKinds.Gem => o.RawBytes[0],
        ObjectKinds.Mummy => o.RawBytes[2],
        ObjectKinds.Stair => o.RawBytes[1] & 1,
        ObjectKinds.RotatingDoor => o.RawBytes[0] | ((o.RawBytes[2] & 1) << 8),
        _ => 0
    };

    private static int[] RawOf(LevelObject o, LevelEdition edition)
    {
        bool cartridge = edition == LevelEdition.Cartridge;
        int x0 = cartridge ? (o.X & 0xF8) | (o.Room & 1) : o.X;
        return o.Kind switch
        {
            ObjectKinds.Mummy => [o.Y, x0, o.Variant & 0xFF],
            ObjectKinds.Gem => [o.Variant & 0xFF, o.Y, x0],
            ObjectKinds.Stair => [o.Y, (o.X & 0xF8) | ((o.Room & 1) << 1) | (o.Variant & 1)],
            ObjectKinds.RotatingDoor => [o.Variant & 0xFF, o.Y,
                (cartridge ? (o.X & 0xF8) | ((o.Room & 1) << 2) : o.X & 0xFE) | ((o.Variant >> 8) & 1)],
            _ => [o.Y, x0]
        };
    }
}
