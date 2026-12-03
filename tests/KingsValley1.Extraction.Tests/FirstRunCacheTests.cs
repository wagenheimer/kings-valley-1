using System.Security.Cryptography;
using System.Text.Json;
using KingsValley1.Bootstrap;

namespace KingsValley1.Extraction.Tests;

public sealed class FirstRunCacheTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "kv1-cache-tests-" + Guid.NewGuid().ToString("N"));
    private int extractions;
    private bool fail;
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA1.HashData(bytes)).ToLowerInvariant();
    private FirstRunCache Cache() => new(root, (rom, directory, _) =>
    {
        extractions++;
        if (fail) throw new InvalidDataException("Extraction failed.");
        File.WriteAllText(Path.Combine(directory, "content-manifest.json"), Hash(rom));
    }, (directory, sha1) =>
    {
        if (File.ReadAllText(Path.Combine(directory, "content-manifest.json")) != sha1)
            throw new InvalidDataException("Content hash mismatch.");
    }, Hash);

    [Fact]
    public void ValidGenerationIsReusedAndStoredCartridgeIsVerified()
    {
        byte[] rom = [1, 2, 3];
        var first = Cache().Prepare(rom);
        Assert.Equal(first, Cache().Prepare(rom));
        Assert.Equal(1, extractions);
        Assert.Equal(rom, Cache().LoadLastRomBytes());
        File.WriteAllBytes(first.RomPath, [9]);
        Assert.Null(Cache().LoadLastRomBytes());
    }

    [Fact]
    public void DamagedContentIsRebuiltAndFailurePreservesCurrentPointer()
    {
        byte[] rom = [2, 3, 4];
        var first = Cache().Prepare(rom);
        string pointer = Path.Combine(root, "Graphics", first.SourceSha1, "current.json");
        byte[] originalPointer = File.ReadAllBytes(pointer);
        File.WriteAllText(Path.Combine(first.GenerationDirectory, "content-manifest.json"), "damaged");
        fail = true;
        Assert.Throws<InvalidDataException>(() => Cache().Prepare(rom));
        Assert.Equal(originalPointer, File.ReadAllBytes(pointer));
        fail = false;
        var repaired = Cache().Prepare(rom);
        Assert.NotEqual(first.GenerationDirectory, repaired.GenerationDirectory);
        Assert.Equal(3, extractions);
        Assert.True(Directory.Exists(first.GenerationDirectory));
    }

    [Fact]
    public void CartridgesAreIsolatedAndTraversalPointersAreIgnored()
    {
        byte[] firstRom = [1];
        var first = Cache().Prepare(firstRom);
        var second = Cache().Prepare([2]);
        Assert.NotEqual(first.GenerationDirectory, second.GenerationDirectory);
        string pointer = Path.Combine(root, "Graphics", first.SourceSha1, "current.json");
        File.WriteAllText(pointer, JsonSerializer.Serialize(new { SourceSha1 = first.SourceSha1, Generation = "../../outside" }));
        var repaired = Cache().Prepare(firstRom);
        Assert.NotEqual(first.GenerationDirectory, repaired.GenerationDirectory);
        Assert.Equal(3, extractions);
        File.WriteAllText(Path.Combine(root, "last-rom.json"), "{\"SourceSha1\":\"../outside\",\"Generation\":\"\"}");
        Assert.Null(Cache().LoadLastRomBytes());
    }

    [Fact]
    public void FailedNewCartridgeKeepsLastSuccessfulSelection()
    {
        byte[] rom = [4, 5];
        var previous = Cache().Prepare(rom);
        fail = true;
        Assert.Throws<InvalidDataException>(() => Cache().Prepare([6, 7]));
        Assert.Equal(rom, Cache().LoadLastRomBytes());
        Assert.True(File.Exists(Path.Combine(previous.GenerationDirectory, "content-manifest.json")));
    }

    [Fact]
    public void UnsupportedSourcesAndUnsafeInjectedIdentitiesAreRejectedBeforeWriting()
    {
        var guarded = new FirstRunCache(root, (_, _, _) => throw new Exception("Must not extract."), (_, _) => { });
        Assert.Throws<InvalidDataException>(() => guarded.Prepare([0, 1]));
        var unsafeIdentity = new FirstRunCache(root, (_, _, _) => { }, (_, _) => { }, _ => "../outside");
        Assert.Throws<InvalidDataException>(() => unsafeIdentity.Prepare([1]));
        Assert.False(Directory.Exists(root));
    }

    public void Dispose()
    {
        // Delete only files created below this unique test-owned directory.
        if (!Directory.Exists(root)) return;
        foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)) File.Delete(file);
        foreach (string directory in Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories).OrderByDescending(p => p.Length)) Directory.Delete(directory);
        Directory.Delete(root);
    }
}
