namespace KingsValley1.Extraction.Gameplay;

/// <summary>
/// Native rotating-door data shared by the cartridge and the expanded disk. Both carry the same step routine
/// (cartridge $694B/$6938, disk $B003); its <c>LD DE,nnnn</c> names the 40-byte animation table:
/// five frames of up to four rows by two name-table patterns.
/// </summary>
/// <param name="Patterns">The five animation frames, eight pattern numbers each.</param>
/// <param name="ComparesRoom">
/// The disk activation ($B094) also checks the player's room byte; the cartridge activation ($69DC/$69C9)
/// compares only the player's Y and the low byte of X.
/// </param>
public sealed record RotatingDoorProfile(byte[] Patterns, bool ComparesRoom)
{
    public const int TableLength = 40;

    // 3A 03 ?? E6 07 C0 E5 DD E1 DD 7E 06 DD 34 06 FE 05 28 31 87 87 87 47 DD 7E 05 FE 08 78 28 03 3E 20 90 11 lo hi
    private static readonly int?[] StepSignature =
    [
        0x3A, 0x03, null, 0xE6, 0x07, 0xC0, 0xE5, 0xDD, 0xE1, 0xDD, 0x7E, 0x06, 0xDD, 0x34, 0x06, 0xFE, 0x05, 0x28, 0x31,
        0x87, 0x87, 0x87, 0x47, 0xDD, 0x7E, 0x05, 0xFE, 0x08, 0x78, 0x28, 0x03, 0x3E, 0x20, 0x90, 0x11
    ];

    /// <summary>Reads the table from a 16 KiB cartridge image mapped at $4000.</summary>
    public static RotatingDoorProfile FromCartridge(byte[] rom) => new(ReadTable(rom, 0x4000), ComparesRoom: false);

    /// <summary>Reads the table from the expanded disk's loaded program (a full 64 KiB address space).</summary>
    public static RotatingDoorProfile FromProgram(byte[] program) => new(ReadTable(program, 0), ComparesRoom: true);

    private static byte[] ReadTable(byte[] image, int baseAddress)
    {
        int found = -1;
        for (int i = 0; i + StepSignature.Length + 2 <= image.Length && found < 0; i++)
        {
            bool match = true;
            for (int k = 0; k < StepSignature.Length && match; k++)
                match = StepSignature[k] is not { } b || image[i + k] == b;
            if (match) found = i;
        }
        if (found < 0) throw new InvalidDataException("The native rotating-door step routine was not found.");
        int operand = found + StepSignature.Length;
        int table = (image[operand] | image[operand + 1] << 8) - baseAddress;
        if (table < 0 || table + TableLength > image.Length)
            throw new InvalidDataException("The native rotating-door table lies outside the image.");
        return image[table..(table + TableLength)];
    }
}
