namespace KingsValley1.Extraction.Gameplay;

public sealed record MotionProfile(int WalkingSpeed256, int[] JumpDeltas, byte[] PosePatterns)
{
    public static MotionProfile FromCartridge(byte[] image)
    {
        var hash = CartridgeInspector.Inspect(image).Sha1;
        int jump = hash switch
        {
            "dda0d1bf4da8b159d08add8b7f4dc75da3e6e242" or "43dc3911b9a336bb7b17bdbe6e48464e01f2c425" or "a4383f789482a9e868a9f136aa722129673c2a81" => 0x7557,
            "bbbb29b2b4e627e874107faed8445843380b0414" => 0x754B,
            _ => throw new InvalidDataException("No measured motion profile exists for this cartridge.")
        };
        int[] deltas = image.AsSpan(jump-0x4000, 12).ToArray().Select(b => (int)b).ToArray();
        if (image[jump-0x4000+12] != 0xFE) throw new InvalidDataException("Native jump-table terminator mismatch.");
        // 0x00A8 observed in native startup RAM and checked in native motion audits.
        return new(0xA8, deltas, image.AsSpan(0x4D46-0x4000, 10).ToArray());
    }
}
