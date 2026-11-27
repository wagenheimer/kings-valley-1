namespace KingsValley1.Extraction.Stages;

public sealed record NativePosition(int Y, int X, int Room);
public sealed record NativeObject(string Kind, int[] RawBytes, NativePosition Position);
public sealed record NativeDoor(int Slot, bool Exists, int[] RawBytes, NativePosition? Position, int? DestinationPyramid, int? Direction);
public sealed record NativeStage(int Address, int EndAddress, int Width, int[] HalfMapDescriptors, int[][] Terrain, NativeDoor[] Doors, NativeObject[] Objects);

/// <summary>Decodes cartridge data independently of graphics and simulation. Object records never modify the terrain.</summary>
public static class NativeStageDecoder
{
    public static NativeStage Decode(byte[] image, int address, int endExclusive, IReadOnlyList<ushort> halfMapAddresses)
    {
        if (image.Length != 16384 || address < 0x4000 || endExclusive > 0x8000 || address >= endExclusive || halfMapAddresses.Count != 4)
            throw new InvalidDataException("Invalid cartridge or stage bounds.");
        var reader = new Reader(image, address, endExclusive);
        var descriptors = new List<int>();
        for (int i = 0; i < 4; i++)
        {
            int descriptor = reader.Read();
            if ((descriptor >> 4) > 3) throw new InvalidDataException("Invalid half-map bank.");
            descriptors.Add(descriptor);
            if ((descriptor >> 4) == 3) break;
        }
        if ((descriptors[^1] >> 4) != 3) throw new InvalidDataException("Missing final half-map descriptor.");
        int width = descriptors.Count * 16;
        int[][] terrain = Enumerable.Range(0, 22).Select(_ => new int[width]).ToArray();
        for (int half = 0; half < descriptors.Count; half++)
        {
            int descriptor = descriptors[half];
            int source = halfMapAddresses[descriptor >> 4] + (descriptor & 15) * 44;
            if (source < 0x4000 || source + 44 > 0x8000) throw new InvalidDataException("Half-map points outside the cartridge.");
            for (int y = 0; y < 22; y++)
                for (int x = 0; x < 16; x++)
                    terrain[y][half * 16 + x] = (image[source - 0x4000 + y * 2 + x / 8] & (0x80 >> (x % 8))) == 0 ? 0 : 0x12;
        }
        var doors = new List<NativeDoor>();
        for (int slot = 0; slot < 4; slot++)
        {
            int y = reader.Read();
            if (y == 255) doors.Add(new(slot, false, [255], null, null, null));
            else
            {
                int x = reader.Read(), link = reader.Read();
                doors.Add(new(slot, true, [y, x, link], Position(y, x, 0), link >> 4, link & 15));
            }
        }
        var objects = new List<NativeObject>();
        foreach (var (kind, size, yOffset, xOffset, roomShift) in new (string, int, int, int, int)[]
        {
            ("mummy", 3, 0, 1, 0), ("gem", 3, 1, 2, 0), ("knife", 2, 0, 1, 0),
            ("pickaxe", 2, 0, 1, 0), ("rotatingDoor", 3, 1, 2, 2),
            ("trapWall", 2, 0, 1, 0), ("stair", 2, 0, 1, 1)
        })
        {
            int count = reader.Read();
            for (int i = 0; i < count; i++)
            {
                int[] raw = Enumerable.Range(0, size).Select(_ => reader.Read()).ToArray();
                objects.Add(new(kind, raw, Position(raw[yOffset], raw[xOffset], roomShift)));
            }
        }
        return new(address, reader.Address, width, descriptors.ToArray(), terrain, doors.ToArray(), objects.ToArray());
    }

    private static NativePosition Position(int y, int packedX, int roomShift) => new(y, packedX & 0xF8, (packedX >> roomShift) & 1);

    private sealed class Reader(byte[] image, int start, int end)
    {
        public int Address { get; private set; } = start;
        public int Read()
        {
            if (Address >= end) throw new InvalidDataException("Stage data exceeds its declared boundary.");
            return image[Address++ - 0x4000];
        }
    }
}
