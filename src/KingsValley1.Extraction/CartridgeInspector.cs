using System.Security.Cryptography;

namespace KingsValley1.Extraction;

public sealed record CartridgeInspection(int Size, string Sha1, string Sha256, bool HasMsxHeader, CartridgeProfile? Profile)
{
    public string Status => Profile is null ? "Unknown image; extraction is not available." : "Catalog identity recognized; extraction is not validated.";
}

public static class CartridgeInspector
{
    public static CartridgeInspection Inspect(ReadOnlySpan<byte> image)
    {
        string sha1 = Convert.ToHexString(SHA1.HashData(image)).ToLowerInvariant();
        string sha256 = Convert.ToHexString(SHA256.HashData(image)).ToLowerInvariant();
        return new(image.Length, sha1, sha256,
            image.Length >= 2 && image[0] == (byte)'A' && image[1] == (byte)'B',
            CartridgeCatalog.Find(sha1, image.Length));
    }
}
