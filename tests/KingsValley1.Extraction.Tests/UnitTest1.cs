using KingsValley1.Extraction;

namespace KingsValley1.Extraction.Tests;

public class CartridgeTests
{
    [Theory]
    [InlineData("07448ffb20f260df159a19df2cae1ee5545a0aef", "kingval")]
    [InlineData("0CF26BF02C5B94DF118129A681A7F14ADD708177", "kingvala")]
    public void RecognizesCatalogIdentityWithoutClaimingExtraction(string sha1, string id)
    {
        var profile = CartridgeCatalog.Find(sha1, 16384);
        Assert.NotNull(profile);
        Assert.Equal(id, profile.Id);
        Assert.False(profile.ExtractionValidated);
        Assert.Null(CartridgeCatalog.Find(sha1, 32768));
    }

    [Fact]
    public void RejectsASequelOrUnknownHash()
    {
        Assert.Null(CartridgeCatalog.Find("cfd872d005b7bd4cdd6e06c4c0162191f0b0415d", 131072));
        Assert.Null(CartridgeCatalog.Find(new string('0', 40), 16384));
    }

    [Fact]
    public void InspectorHashesActualBytesAndDoesNotMutateThem()
    {
        byte[] bytes = new byte[16384];
        bytes[0] = (byte)'A'; bytes[1] = (byte)'B';
        byte[] before = bytes.ToArray();
        var result = CartridgeInspector.Inspect(bytes);
        Assert.Equal(16384, result.Size);
        Assert.True(result.HasMsxHeader);
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(bytes)).ToLowerInvariant(), result.Sha1);
        Assert.Equal(64, result.Sha256.Length);
        Assert.Null(result.Profile);
        Assert.Equal(before, bytes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void TruncatedInputIsReportedWithoutCrashing(int size)
    {
        var result = CartridgeInspector.Inspect(new byte[size]);
        Assert.False(result.HasMsxHeader);
        Assert.Null(result.Profile);
    }
}
