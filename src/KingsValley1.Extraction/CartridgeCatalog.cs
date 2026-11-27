namespace KingsValley1.Extraction;

public sealed record CartridgeProfile(string Id, string Sha1, int Size, string Description, bool ExtractionValidated);

public static class CartridgeCatalog
{
    // Metadata: MAME msx1_cart.xml and openMSX softwaredb.xml, retrieved 2026-11-27. No ROM bytes.
    private static readonly CartridgeProfile[] Profiles =
    [
        new("kingval", "07448ffb20f260df159a19df2cae1ee5545a0aef", 16384, "King's Valley (Europe, Japan)", false),
        new("kingvala", "0cf26bf02c5b94df118129a681a7f14add708177", 16384, "King's Valley (Europe, Japan, alt)", false),
        new("local-dda0", "dda0d1bf4da8b159d08add8b7f4dc75da3e6e242", 16384, "King's Valley; openMSX catalog entry without status classification", false),
        new("local-bbbb", "bbbb29b2b4e627e874107faed8445843380b0414", 16384, "King's Valley; openMSX catalog entry without status classification", false),
        new("local-43dc", "43dc3911b9a336bb7b17bdbe6e48464e01f2c425", 16384, "King's Valley; protection removed according to openMSX", false),
        new("local-a438", "a4383f789482a9e868a9f136aa722129673c2a81", 16384, "King's Valley; protection removed according to openMSX", false)
    ];

    public static CartridgeProfile? Find(string sha1, int size) =>
        Profiles.FirstOrDefault(p => p.Size == size && string.Equals(p.Sha1, sha1, StringComparison.OrdinalIgnoreCase));
}
