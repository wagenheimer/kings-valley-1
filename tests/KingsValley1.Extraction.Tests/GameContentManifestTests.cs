using System.Text.Json;
using KingsValley1.Bootstrap;

namespace KingsValley1.Extraction.Tests;

public sealed class GameContentManifestTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "kv1-manifest-tests-" + Guid.NewGuid().ToString("N"));
    private const string Sha1 = "dda0d1bf4da8b159d08add8b7f4dc75da3e6e242";
    private void Fixture()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "sample.bin"), "original");
        GameContentExtractor.WriteManifest(root, Sha1);
    }
    [Fact]
    public void ChangedFileFailsInventoryHashBeforeReadiness()
    {
        Fixture();
        File.WriteAllText(Path.Combine(root, "sample.bin"), "modified");
        var exception = Assert.Throws<InvalidDataException>(() => GameContentExtractor.Validate(root, Sha1));
        Assert.Contains("inventory integrity", exception.Message);
    }
    [Fact]
    public void MissingAndAdditionalFilesFailInventory()
    {
        Fixture();
        File.Delete(Path.Combine(root, "sample.bin"));
        Assert.Contains("inventory integrity", Assert.Throws<InvalidDataException>(() => GameContentExtractor.Validate(root, Sha1)).Message);
        Fixture();
        File.WriteAllText(Path.Combine(root, "unlisted.bin"), "unexpected");
        Assert.Contains("unlisted files", Assert.Throws<InvalidDataException>(() => GameContentExtractor.Validate(root, Sha1)).Message);
    }
    [Theory]
    [InlineData("../outside.bin")]
    [InlineData("C:/outside.bin")]
    [InlineData("sub\\outside.bin")]
    [InlineData("/outside.bin")]
    public void UnsafeManifestPathsAreRejected(string path)
    {
        Fixture();
        Write(new(GameContentExtractor.SchemaRevision, Sha1, [new(path, 0, "")]));
        Assert.Contains("Unsafe", Assert.Throws<InvalidDataException>(() => GameContentExtractor.Validate(root, Sha1)).Message);
    }
    [Fact]
    public void OldVersionAndWrongCartridgeCannotBeReused()
    {
        Fixture();
        Write(new(GameContentExtractor.SchemaRevision + 1, Sha1, []));
        Assert.Contains("incompatible", Assert.Throws<InvalidDataException>(() => GameContentExtractor.Validate(root, Sha1)).Message);
        GameContentExtractor.WriteManifest(root, Sha1);
        Assert.Contains("incompatible", Assert.Throws<InvalidDataException>(() => GameContentExtractor.Validate(root, new string('0', 40))).Message);
    }
    [Fact]
    public void FileHashesAloneDoNotMakeContentReady()
    {
        Fixture();
        Assert.Contains("Required content", Assert.Throws<InvalidDataException>(() => GameContentExtractor.Validate(root, Sha1)).Message);
    }
    private void Write(ContentManifest manifest) => File.WriteAllText(Path.Combine(root, GameContentExtractor.ManifestName), JsonSerializer.Serialize(manifest));
    public void Dispose()
    {
        if (!Directory.Exists(root)) return;
        foreach (string path in Directory.EnumerateFiles(root)) File.Delete(path);
        Directory.Delete(root);
    }
}
