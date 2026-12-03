using KingsValley1.Extraction.Disks;

namespace KingsValley1.Extraction.Gameplay;

/// <summary>Native SAT coordinates use the TMS9918 Y-minus-one convention.</summary>
public sealed record MapPoint(byte Y, byte X);
public sealed record MapArrowOffset(sbyte Y, sbyte X);
public sealed record WorldMapProfile(string SourceSha1, MapPoint[] Nodes, byte[] Colors,
    MapArrowOffset[] ArrowOffsets, byte[] OutgoingPatterns, byte[] IncomingPatterns,
    byte OutlinePattern, int DestinationUpdateCall, int CompletionCall, ushort TickRoutine)
{
    public MapPoint GoalPoint { get; init; } = new(0, 0);
    public byte GoalHiddenOutlineY { get; init; }
    public int GoalPauseCalls { get; init; }
    public MapMarker[]? PageMarkers { get; init; }

    public static WorldMapProfile FromCartridge(byte[] image)
    {
        string sha1 = CartridgeInspector.Inspect(image).Sha1;
        bool alternate = sha1 == "bbbb29b2b4e627e874107faed8445843380b0414";
        if (image.Length != 16384 || sha1 is not ("dda0d1bf4da8b159d08add8b7f4dc75da3e6e242" or "43dc3911b9a336bb7b17bdbe6e48464e01f2c425" or "a4383f789482a9e868a9f136aa722129673c2a81" or "bbbb29b2b4e627e874107faed8445843380b0414"))
            throw new InvalidDataException("No measured native world-map profile exists for this cartridge.");
        int colors = alternate ? 0x7A40 : 0x7A4B;
        int nodes = colors + 8, offsets = nodes + 30;
        byte Read(int address) => image[address - 0x4000];
        // Locate the authentic tick body through its color-table operand, then verify its timing opcodes.
        byte[] signature = [0x3A, 0x03, 0xE0, 0xE6, 0x07, 0x21, (byte)colors, (byte)(colors >> 8)];
        int tickOffset = image.AsSpan().IndexOf(signature);
        if (tickOffset < 0 || Read(tickOffset + 0x4000 + 39) != 0xFE || Read(tickOffset + 0x4000 + 43) != 0xFE)
            throw new InvalidDataException("Native map timing opcode validation failed.");
        int tick = tickOffset + 0x4000;
        // setPiramidMap ends with LD (HL),E4; RET, immediately before native map graphics.
        byte[] outlineCode = [0x21, (byte)nodes, (byte)(nodes >> 8), 0xCD, 0x10, 0x40, 0x11, 0xFC, 0xE0, 0xED, 0xA0, 0xED, 0xA0, 0xEB, 0x36];
        int outlineOffset = image.AsSpan().IndexOf(outlineCode);
        if (outlineOffset < 0 || image[outlineOffset + outlineCode.Length + 1] != 0xC9)
            throw new InvalidDataException("Native map outline opcode validation failed.");
        byte[] goalSignature = [0x21, 0xFC, 0xE0, 0xE5, 0x36];
        int goalOffset = image.AsSpan().IndexOf(goalSignature);
        if (goalOffset < 0 || image[goalOffset + 6] != 0x23 || image[goalOffset + 7] != 0x36 || Read(tick + 65) != 0xFE)
            throw new InvalidDataException("Native goal opcode validation failed.");
        return new WorldMapProfile(sha1,
            Enumerable.Range(0, 15).Select(i => new MapPoint(Read(nodes + i * 2), Read(nodes + i * 2 + 1))).ToArray(),
            image.AsSpan(colors - 0x4000, 8).ToArray(),
            Enumerable.Range(0, 4).Select(i => new MapArrowOffset(unchecked((sbyte)Read(offsets + i * 2)), unchecked((sbyte)Read(offsets + i * 2 + 1)))).ToArray(),
            image.AsSpan(offsets + 8 - 0x4000, 4).ToArray(), image.AsSpan(offsets + 12 - 0x4000, 4).ToArray(),
            image[outlineOffset + outlineCode.Length], Read(tick + 40), Read(tick + 44), (ushort)tick)
        {
            GoalPoint = new(image[goalOffset + 5], image[goalOffset + 8]),
            GoalHiddenOutlineY = image[goalOffset + 16],
            GoalPauseCalls = Read(tick + 66) + 1
        };
    }

    public static WorldMapProfile FromExpandedDisk(ExpandedDisk disk)
    {
        byte[] p = disk.Program;
        const int colors = 0xC355, nodes = 0xC35D, outgoing = 0xC3DE, incoming = 0xC3EA, tick = 0xBC6C;
        byte[] tickSig = [0x3A, 0x03, 0xD8, 0xE6, 0x07, 0x21, (byte)(colors & 0xFF), (byte)(colors >> 8)];
        byte[] outlineSig = [0x21, 0xFC, 0xD8, 0x1A, 0x77, 0x13, 0x23, 0x1A, 0x77, 0x23, 0x36];
        byte[] goalSig = [0x21, 0xFC, 0xD8, 0xE5, 0x36];
        if (!p.AsSpan(tick, tickSig.Length).SequenceEqual(tickSig) || p[0xBCB2] != 0xFE || p[0xBCB6] != 0xFE || p[0xBCEC] != 0xFE || p[0xBCF1] != 0xFE)
            throw new InvalidDataException("Expanded disk native map timing opcode validation failed.");
        if (!p.AsSpan(0xBD4E, outlineSig.Length).SequenceEqual(outlineSig) || p[0xBD4E + outlineSig.Length + 1] != 0xC9)
            throw new InvalidDataException("Expanded disk native map outline opcode validation failed.");
        if (!p.AsSpan(0xBC4C, goalSig.Length).SequenceEqual(goalSig) || p[0xBC52] != 0x23 || p[0xBC53] != 0x36 || p[0xBCCC] != 0xFE)
            throw new InvalidDataException("Expanded disk native goal opcode validation failed.");
        return new WorldMapProfile(ExpandedDisk.Sha1,
            Enumerable.Range(0, 60).Select(i => new MapPoint(p[nodes + i * 2], p[nodes + i * 2 + 1])).ToArray(),
            p.AsSpan(colors, 8).ToArray(),
            Enumerable.Range(0, 4).Select(i => new MapArrowOffset(unchecked((sbyte)p[outgoing + i * 3]), unchecked((sbyte)p[outgoing + i * 3 + 1]))).ToArray(),
            Enumerable.Range(0, 4).Select(i => p[outgoing + i * 3 + 2]).ToArray(),
            Enumerable.Range(0, 4).Select(i => p[incoming + i * 3 + 2]).ToArray(),
            p[0xBD4E + outlineSig.Length], p[0xBCB3], p[0xBCB7], tick)
        {
            GoalPoint = new(p[0xBC51], p[0xBC54]),
            GoalHiddenOutlineY = p[0xBC5C],
            GoalPauseCalls = p[0xBCCD] + 1,
            PageMarkers = Enumerable.Range(0, 4).Select(i => new MapMarker(p[0xC345 + i * 4], p[0xC345 + i * 4 + 1], p[0xC345 + i * 4 + 2], p[0xC345 + i * 4 + 3])).ToArray()
        };
    }

    public int ArrowIndex(int direction) => direction switch
    {
        1 => 0, 2 => 1, 4 => 2, 8 => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(direction), "A native map direction must be 1, 2, 4 or 8.")
    };
}


