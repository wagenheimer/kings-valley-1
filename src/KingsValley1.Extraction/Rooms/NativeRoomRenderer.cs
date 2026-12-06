using System.Buffers.Binary;

namespace KingsValley1.Extraction.Rooms;

public static class NativeRoomRenderer
{
    public static IReadOnlyDictionary<int, byte> ReadTileTable(byte[] image)
    {
        var inspection = CartridgeInspector.Inspect(image);
        int table = inspection.Sha1 switch
        {
            "dda0d1bf4da8b159d08add8b7f4dc75da3e6e242" or "43dc3911b9a336bb7b17bdbe6e48464e01f2c425" or "a4383f789482a9e868a9f136aa722129673c2a81" => 0x5D8B,
            "bbbb29b2b4e627e874107faed8445843380b0414" => 0x5D68,
            _ => throw new InvalidDataException("No measured tile table exists for this image.")
        };
        if (image.Length != 16384) throw new InvalidDataException("Invalid cartridge size.");
        int[] lengths = [2, 14, 4, 3, 9, 4, 16, 10, 1];
        var result = new Dictionary<int, byte>();
        for (int group = 0; group < lengths.Length; group++)
        {
            int pointer = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(table - 0x4000 + group * 2, 2));
            if (pointer < 0x4000 || pointer + lengths[group] > 0x8000) throw new InvalidDataException("Tile group points outside cartridge.");
            for (int index = 0; index < lengths[group]; index++) result.Add(group * 16 + index, image[pointer - 0x4000 + index]);
        }
        return result;
    }

    /// <summary>Builds a native SCREEN 2 name table from layered map data, preserving source patterns, colors, HUD and footer.</summary>
    public static byte[] BuildVram(byte[] template, byte[] registers, int[][] map, int room, IReadOnlyDictionary<int, byte> tileTable)
    {
        if (room < 0 || room > 2) throw new InvalidDataException("Invalid native room render input.");
        return BuildVramAt(template, registers, map, room * 32, tileTable);
    }

    /// <summary>
    /// Draws 32 map columns starting at <paramref name="firstColumn"/>, like native <c>drawRoom</c>: a room
    /// starts at a multiple of 32, and <c>tickScroll</c> draws the views in between while the screen scrolls.
    /// </summary>
    public static byte[] BuildVramAt(byte[] template, byte[] registers, int[][] map, int firstColumn, IReadOnlyDictionary<int, byte> tileTable)
    {
        if (template.Length < 16384 || registers.Length < 8 || firstColumn < 0 || firstColumn > 64 || map.Length != 24 || map.Any(row => row.Length != 96))
            throw new InvalidDataException("Invalid native room render input.");
        byte[] result = template[..16384].ToArray();
        int names = (registers[2] & 15) << 10;
        for (int y = 1; y <= 22; y++)
            for (int x = 0; x < 32; x++)
            {
                if (!tileTable.TryGetValue(map[y][firstColumn + x], out byte pattern))
                    throw new InvalidDataException("No authentic pattern exists for a map tile.");
                result[names + y * 32 + x] = pattern;
            }
        // Background products carry no active actor SAT; keep authentic actor evidence separately.
        int sat = (registers[5] & 127) << 7;
        result[sat] = 208;
        return result;
    }
}
