using System.Buffers.Binary;

namespace KingsValley1.Extraction.Gameplay;

public static class NativePlayerPatterns
{
    public static byte[] FromCartridge(byte[] image, HeldTool held)
    {
        string hash = CartridgeInspector.Inspect(image).Sha1;
        int table = hash switch
        {
            "dda0d1bf4da8b159d08add8b7f4dc75da3e6e242" or "43dc3911b9a336bb7b17bdbe6e48464e01f2c425" or "a4383f789482a9e868a9f136aa722129673c2a81" => 0x5075,
            "bbbb29b2b4e627e874107faed8445843380b0414" => 0x5050,
            _ => throw new InvalidDataException("No measured player-pattern profile exists for this cartridge.")
        };
        if (held is not (HeldTool.None or HeldTool.Knife or HeldTool.Pickaxe)) throw new InvalidDataException("Invalid held tool.");
        int pointer = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(table-0x4000+(int)held/8, 2));
        if (pointer < 0x4000 || pointer >= 0x8000) throw new InvalidDataException("Player patterns point outside cartridge.");
        byte[] right = DecodeStream(image, pointer-0x4000), bank = new byte[2048];
        right.CopyTo(bank, 0);
        for (int sprite = 0; sprite < 10; sprite++)
            for (int row = 0; row < 16; row++)
            {
                bank[0x300+sprite*32+row] = Reverse(right[sprite*32+16+row]);
                bank[0x300+sprite*32+16+row] = Reverse(right[sprite*32+row]);
            }
        return bank;
    }
    private static byte Reverse(byte value)
    {
        int result = 0;
        for (int i = 0; i < 8; i++) { result = (result << 1) | (value & 1); value >>= 1; }
        return (byte)result;
    }
    public static byte[] DecodeStream(byte[] source, int offset)
    {
        byte[] result = new byte[320];
        int Read() => offset < 0 || offset >= source.Length ? throw new InvalidDataException("Truncated player-pattern stream.") : source[offset++];
        int Address() => Read() | (Read() << 8);
        int destination = Address();
        void Put(int value)
        {
            if (destination < 0x1800 || destination >= 0x1940) throw new InvalidDataException("Player-pattern output exceeds its native region.");
            result[destination++ - 0x1800] = (byte)value;
        }
        for (int operations = 0; operations < source.Length; operations++)
        {
            int operation = Read();
            if (operation == 0) return result;
            if (operation == 0x80) { destination = Address(); continue; }
            int count = operation & 127;
            if ((operation & 128) != 0) for (int i = 0; i < count; i++) Put(Read());
            else { int value = Read(); for (int i = 0; i < count; i++) Put(value); }
        }
        throw new InvalidDataException("Player-pattern terminator is missing.");
    }
}
