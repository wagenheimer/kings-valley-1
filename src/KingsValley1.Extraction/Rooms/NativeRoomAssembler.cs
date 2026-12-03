using KingsValley1.Extraction.Stages;

namespace KingsValley1.Extraction.Rooms;

public sealed record NativeTileCell(int X, int Y, int MapId);
public sealed record NativeTileLayer(int ObjectIndex, string Kind, NativeTileCell[] Cells);
public sealed record NativeRoomAssembly(int[][] Background, NativeTileLayer[] Layers)
{
    public int[][] Compose(IReadOnlySet<int>? hiddenObjects = null)
    {
        var result = Background.Select(row => row.ToArray()).ToArray();
        foreach (var layer in Layers)
            if (hiddenObjects?.Contains(layer.ObjectIndex) != true)
                foreach (var cell in layer.Cells) result[cell.Y][cell.X] = cell.MapId;
        return result;
    }
}

/// <summary>Native map construction with independently removable item/mechanism layers. No actor pixels are synthesized.</summary>
public static class NativeRoomAssembler
{
    public const int NativeStride = 96;
    public const int NativeRows = 24;

    public static NativeRoomAssembly Assemble(NativeStage stage, bool initializeKnives = false)
    {
        if (stage.Terrain.Length != 22 || stage.Width is not (32 or 64 or 96) || stage.Terrain.Any(row => row.Length != stage.Width))
            throw new InvalidDataException("Invalid native terrain dimensions.");
        int[][] original = Enumerable.Range(0, NativeRows).Select(_ => Enumerable.Repeat(0x14, NativeStride).ToArray()).ToArray();
        for (int y = 0; y < 22; y++) stage.Terrain[y].CopyTo(original[y], 0);
        int[][] map = original.Select(row => row.ToArray()).ToArray();
        int[][] owner = Enumerable.Range(0, NativeRows).Select(_ => Enumerable.Repeat(-1, NativeStride).ToArray()).ToArray();

        void Put(int x, int y, int id, int objectIndex)
        {
            if (x < 0 || x >= NativeStride || y < 0 || y >= NativeRows)
                throw new InvalidDataException("A native object extends outside the map.");
            map[y][x] = id; owner[y][x] = objectIndex;
        }

        // Native order matters: items and rotating doors affect where stairs stop.
        foreach (string kind in new[] { "gem", "pickaxe", "rotatingDoor" })
            for (int i = 0; i < stage.Objects.Length; i++)
            {
                var obj = stage.Objects[i];
                if (obj.Kind != kind) continue;
                int x = obj.Position.Room * 32 + obj.Position.X / 8, y = obj.Position.Y / 8;
                switch (kind)
                {
                    case "gem":
                        Put(x, y - 1, 0x40, i); Put(x - 1, y, 0x41, i);
                        Put(x, y, 0x40 + (obj.RawBytes[0] >> 4), i); Put(x + 1, y, 0x42, i);
                        break;
                    case "pickaxe": Put(x, y, 0x80, i); break;
                    case "rotatingDoor":
                        int height = ((obj.RawBytes[0] >> 1) & 3) + 2;
                        int tile = (obj.RawBytes[2] & 1) == 0 ? 0x50 : 0x52;
                        for (int row = 0; row < height; row++) { Put(x, y + row, tile, i); Put(x + 1, y + row, tile + 1, i); }
                        break;
                }
            }
        foreach (var stair in stage.Objects.Where(obj => obj.Kind == "stair"))
        {
            int x = stair.Position.Room * 32 + stair.Position.X / 8, y = stair.Position.Y / 8;
            bool right = (stair.RawBytes[1] & 1) != 0;
            for (int steps = 0; ; steps++)
            {
                if (steps >= NativeRows || x < 0 || x + 1 >= NativeStride || y < 0 || y >= NativeRows)
                    throw new InvalidDataException("A staircase does not reach a native endpoint.");
                bool endpoint = map[y][x] != 0;
                int id = (endpoint ? 0x15 : 0x20) + (right ? 2 : 0);
                Put(x, y, id, -1); Put(x + 1, y, id + 1, -1);
                if (endpoint) break;
                x += right ? 1 : -1; y--;
            }
        }
        var layers = new List<NativeTileLayer>();
        for (int i = 0; i < stage.Objects.Length; i++)
        {
            var cells = new List<NativeTileCell>();
            for (int y = 0; y < NativeRows; y++)
                for (int x = 0; x < NativeStride; x++)
                    if (owner[y][x] == i) cells.Add(new(x, y, map[y][x]));
            if (cells.Count != 0) layers.Add(new(i, stage.Objects[i].Kind, cells.ToArray()));
        }
        var background = map.Select(row => row.ToArray()).ToArray();
        foreach (var layer in layers)
            foreach (var cell in layer.Cells) background[cell.Y][cell.X] = original[cell.Y][cell.X];
        if (initializeKnives)
            for (int i = 0; i < stage.Objects.Length; i++)
            {
                var obj = stage.Objects[i];
                if (obj.Kind != "knife") continue;
                int x = obj.Position.Room * 32 + obj.Position.X / 8, y = obj.Position.Y / 8;
                if (x < 0 || x >= NativeStride || y < 0 || y >= NativeRows)
                    throw new InvalidDataException("A grounded knife lies outside the map.");
                int underneath = map[y][x];
                int id = underneath is 0x21 or 0x22 ? underneath + 0x10 : 0x30;
                layers.Add(new(i, "knife", [new(x, y, id)]));
            }
        return new(background, layers.ToArray());
    }
}
