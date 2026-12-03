namespace KingsValley1.Extraction.Gameplay;

/// <summary>Native gem sparkle and exit-lever SCREEN 2 color-table animation.</summary>
public sealed class NativeRoomAnimation
{
    private readonly byte[] _sparkleColors, _leverColors;

    public NativeRoomAnimation(byte[] sparkleColors, byte[] leverColors)
    {
        if (sparkleColors.Length != 4 || leverColors.Length != 4)
            throw new ArgumentException("Room animation requires four native colors for each region.");
        _sparkleColors = (byte[])sparkleColors.Clone();
        _leverColors = (byte[])leverColors.Clone();
    }

    public static NativeRoomAnimation FromCartridge(byte[] image)
    {
        string hash = CartridgeInspector.Inspect(image).Sha1;
        if (hash is not ("dda0d1bf4da8b159d08add8b7f4dc75da3e6e242" or "bbbb29b2b4e627e874107faed8445843380b0414" or "43dc3911b9a336bb7b17bdbe6e48464e01f2c425" or "a4383f789482a9e868a9f136aa722129673c2a81"))
            throw new InvalidDataException("No measured room-animation profile exists for this cartridge.");
        // All four inventoried cartridges have drawBrilloGemas at $4BE4 and these tables.
        return new(image[0x0c09..0x0c0d], image[0x0c0d..0x0c11]);
    }

    public static int PhaseAt(int worldTick) => (worldTick >> 1) & 3;

    /// <summary>Applies native physical VRAM writes; returns whether any byte changed.</summary>
    public bool Apply(byte[] vram, byte[] registers, int worldTick)
    {
        if (vram.Length < 16384 || registers.Length < 8)
            throw new ArgumentException("Room animation requires 16 KiB VRAM and eight VDP registers.");
        int phase = PhaseAt(worldTick);
        bool dirty = false;
        // fillVRAM3Bank writes physical addresses, independent of the VDP table-base registers.
        for (int bank = 0; bank < 3; bank++)
        {
            Fill(bank * 0x800 + 0x288, 24, _sparkleColors[phase]);
            Fill(bank * 0x800 + 0x2e5, 3, _leverColors[phase]);
        }
        return dirty;

        void Fill(int start, int count, byte value)
        {
            for (int i = start; i < start + count; i++)
                if (vram[i] != value) { vram[i] = value; dirty = true; }
        }
    }
}
