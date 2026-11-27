namespace KingsValley1.Extraction;

public sealed record CartridgeProfile(string Id, string Sha1, int Size, string Description, bool ExtractionValidated);

public static class CartridgeCatalog
{
    // Metadata: MAME msx1_cart.xml, retrieved 2026-11-27; ROM bytes are not included.
    private static readonly CartridgeProfile[] Profiles =
    [
        new("kingval", "07448ffb20f260df159a19df2cae1ee5545a0aef", 16384, "King's Valley (Europe, Japan)", false),
        new("kingvala", "0cf26bf02c5b94df118129a681a7f14add708177", 16384, "King's Valley (Europe, Japan, alt)", false)
    ];

    public static CartridgeProfile? Find(string sha1, int size) =>
        Profiles.FirstOrDefault(p => p.Size == size && string.Equals(p.Sha1, sha1, StringComparison.OrdinalIgnoreCase));
}
