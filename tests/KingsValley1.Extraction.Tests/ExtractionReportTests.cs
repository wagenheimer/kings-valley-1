using System.Text.Json;
using KingsValley1.Bootstrap;
using KingsValley1.Extraction.Disks;
using Wagenheimer.MsxAudio.Songs;
using Wagenheimer.MsxAudio.Vgm;

namespace KingsValley1.Extraction.Tests;

/// <summary>Every byte here is synthetic: no cartridge, disk or extracted Konami content is involved.</summary>
public sealed class ExtractionReportTests : IDisposable
{
    private const string CartridgeSha1 = "0123456789abcdef0123456789abcdef01234567";
    private readonly string root = Path.Combine(Path.GetTempPath(), "kv1-report-tests-" + Guid.NewGuid().ToString("N"));

    // SCREEN 2 with 16x16 sprites: names 0x1800, colors 0x2000, patterns 0x0000, SAT 0x1B00, sprite patterns 0x3800.
    private static readonly byte[] Registers = [0x02, 0xE2, 0x06, 0xFF, 0x03, 0x36, 0x07, 0x01];

    [Theory]
    [InlineData(CartridgeSha1, ExtractionReportBuilder.CartridgeVariant, 15)]
    [InlineData(ExpandedDisk.Sha1, ExtractionReportBuilder.DiskVariant, 60)]
    public void ReportCoversScreensRoomsSpritesSoundsAndInventoryForBothEditions(string sha1, string variant, int expectedPyramids)
    {
        string generation = SyntheticGeneration(sha1);
        string reports = Path.Combine(root, "Reports", sha1);

        string path = ExtractionReportBuilder.Build(new(sha1, generation, "completed", 12.5), reports);

        Assert.Equal(Path.Combine(reports, "index.html"), path);
        string html = File.ReadAllText(path);
        Assert.Contains("King&#39;s Valley", html);
        Assert.Contains(variant.ToUpperInvariant(), html);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(reports, "report.json")));
        var report = json.RootElement;
        string[] pictures = report.GetProperty("Pictures").EnumerateArray().Select(p => p.GetProperty("Name").GetString()!).ToArray();
        Assert.Equal(["title", "pyramid-01-room-00", "sprite-00-pattern-004", "sprite-pattern-table"], pictures);
        var sound = Assert.Single(report.GetProperty("Sounds").EnumerateArray());
        string preview = sound.GetProperty("PreviewPath").GetString()!;
        Assert.StartsWith("media/", preview);
        Assert.True(new FileInfo(Path.Combine(reports, preview)).Length > 44);
        Assert.Contains(preview, html);
        var files = report.GetProperty("Files").EnumerateArray().Select(f => f.GetProperty("Name").GetString()).ToArray();
        Assert.Contains("Rooms/pyramid-01-room-00-clean.vram.bin", files);
        Assert.Contains("Audio/native.msxaudio", files);
        Assert.Equal(1, report.GetProperty("StageCount").GetInt32());
        string[] notices = report.GetProperty("Notices").EnumerateArray().Select(n => n.GetString()!).ToArray();
        Assert.Contains($"Found 1 of {expectedPyramids} pyramids.", notices);
        Assert.Contains(notices, n => n.Contains("not passed", StringComparison.Ordinal) || n.Contains("did not pass", StringComparison.Ordinal));
        Assert.Contains(notices, n => n.Contains(sha1 == ExpandedDisk.Sha1 ? "level editor" : "smooth room scrolling", StringComparison.Ordinal));
        var checks = report.GetProperty("Checks").EnumerateArray().ToDictionary(c => c.GetProperty("Component").GetString()!, c => c.GetProperty("State").GetString());
        Assert.Equal("invalid", checks["content-manifest"]);
        Assert.Equal("valid", checks["room-audit"]);
    }

    [Fact]
    public void FailedRunWithoutContentStillProducesAReport()
    {
        string path = ExtractionReportBuilder.Build(new(CartridgeSha1, Path.Combine(root, "missing"), "failed", 1, "Boom."), Path.Combine(root, "out"));
        string html = File.ReadAllText(path);
        Assert.Contains("Extraction incomplete", html);
        Assert.Contains("The run did not finish: Boom.", html);
    }

    [Fact]
    public void AudioFromAnotherCartridgeIsNotCataloged()
    {
        string generation = SyntheticGeneration("ffffffffffffffffffffffffffffffffffffffff");
        string reports = Path.Combine(root, "out");
        ExtractionReportBuilder.Build(new(CartridgeSha1, generation, "completed", 1), reports);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(reports, "report.json")));
        Assert.Empty(json.RootElement.GetProperty("Sounds").EnumerateArray());
        Assert.Contains(json.RootElement.GetProperty("Notices").EnumerateArray(), n => n.GetString()!.Contains("does not match this cartridge", StringComparison.Ordinal));
    }

    [Fact]
    public void LargeSpritesFollowTheHardwareQuadrantOrder()
    {
        byte[] patterns = new byte[2048];
        // Quadrants of pattern 8: top-left, bottom-left, top-right, bottom-right; mark one distinct pixel in each.
        patterns[8 * 8] = 0x80;
        patterns[9 * 8 + 7] = 0x80;
        patterns[10 * 8] = 0x01;
        patterns[11 * 8 + 7] = 0x01;
        byte[] pixels = ExtractionReportBuilder.SpritePixels(patterns, 8, large: true, color: 6);
        Assert.Equal(6, pixels[0]);
        Assert.Equal(6, pixels[15 * 16]);
        Assert.Equal(6, pixels[15]);
        Assert.Equal(6, pixels[15 * 16 + 15]);
        Assert.Equal(4, pixels.Count(p => p != 0));
    }

    [Fact]
    public void CacheReportsFreshAttemptsIncludingFailuresButNotReuse()
    {
        var attempts = new List<ExtractionAttempt>();
        bool fail = true;
        var cache = new FirstRunCache(root, (rom, directory, _) =>
        {
            if (fail) throw new InvalidDataException("Synthetic failure.");
            File.WriteAllText(Path.Combine(directory, "ok"), "1");
        }, (directory, _) =>
        {
            if (!File.Exists(Path.Combine(directory, "ok"))) throw new InvalidDataException("Missing.");
        }, rom => Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(rom)).ToLowerInvariant(),
        attempt => { attempts.Add(attempt); return Path.Combine(root, "report-" + attempts.Count + ".html"); });

        Assert.Throws<InvalidDataException>(() => cache.Prepare([7]));
        var failed = Assert.Single(attempts);
        Assert.Equal("failed", failed.Outcome);
        Assert.Equal("Synthetic failure.", failed.Failure);
        Assert.Contains("staging", failed.Directory);
        Assert.EndsWith("report-1.html", cache.LastReportPath);

        fail = false;
        var prepared = cache.Prepare([7]);
        Assert.Equal("completed", attempts[1].Outcome);
        Assert.Equal(prepared.GenerationDirectory, attempts[1].Directory);

        cache.Prepare([7]);
        Assert.Equal(2, attempts.Count);
        Assert.Null(cache.LastReportPath);
    }

    [Fact]
    public void ReportFailureNeverChangesTheExtractionOutcome()
    {
        var cache = new FirstRunCache(root, (_, directory, _) => File.WriteAllText(Path.Combine(directory, "ok"), "1"), (_, _) => { },
            rom => Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(rom)).ToLowerInvariant(),
            _ => throw new IOException("Disk full."));
        var logs = new List<string>();
        var prepared = cache.Prepare([3], logs.Add);
        Assert.True(Directory.Exists(prepared.GenerationDirectory));
        Assert.Null(cache.LastReportPath);
        Assert.Contains("Could not write the extraction report: Disk full.", logs);
    }

    [Fact]
    public void StartupMenuOffersTheReportOnlyWhenOneExists()
    {
        var menu = new StartupMenuController();
        menu.FailExtraction("Bad image");
        Assert.DoesNotContain(menu.Items, i => i.Action == MenuAction.OpenReport);
        menu.ReportAvailable = true;
        Assert.Equal(["RETRY", "SELECT ROM / DISK", "EXTRACTION REPORT", "QUIT"], menu.Items.Select(i => i.Label));
        menu.Move(2);
        Assert.Equal(MenuAction.OpenReport, menu.Activate());
        menu.CompleteExtraction("Cartridge");
        Assert.Equal(MenuAction.OpenReport, menu.Items[^2].Action);
    }

    private string SyntheticGeneration(string audioSha1)
    {
        string generation = Path.Combine(root, "generation-" + Guid.NewGuid().ToString("N"));
        string presentation = Path.Combine(generation, "Presentation"), rooms = Path.Combine(generation, "Rooms"), audio = Path.Combine(generation, "Audio");
        Directory.CreateDirectory(presentation);
        Directory.CreateDirectory(rooms);
        Directory.CreateDirectory(audio);
        byte[] vram = new byte[16384];
        for (int i = 0; i < 0x1800; i++) vram[i] = (byte)(i * 37);
        for (int i = 0; i < 0x1800; i++) vram[0x2000 + i] = (byte)((i % 15 + 1) << 4 | 4);
        for (int i = 0; i < 768; i++) vram[0x1800 + i] = (byte)i;
        File.WriteAllBytes(Path.Combine(presentation, "title.vram.bin"), vram);
        File.WriteAllBytes(Path.Combine(presentation, "title.registers.bin"), Registers);
        File.WriteAllBytes(Path.Combine(rooms, "pyramid-01-room-00.vram.bin"), vram);
        File.WriteAllBytes(Path.Combine(rooms, "pyramid-01-room-00-clean.vram.bin"), vram);
        File.WriteAllBytes(Path.Combine(rooms, "pyramid-01-room-00.registers.bin"), Registers);
        File.WriteAllText(Path.Combine(rooms, "pyramid-01-room-00-layers.json"), "{}");
        byte[] sat = new byte[128];
        sat[0] = 40; sat[1] = 50; sat[2] = 4; sat[3] = 15;
        sat[4] = 208;
        byte[] patterns = new byte[2048];
        for (int i = 32; i < 64; i++) patterns[i] = 0x3C;
        File.WriteAllBytes(Path.Combine(rooms, "first-room-native-sat.bin"), sat);
        File.WriteAllBytes(Path.Combine(rooms, "first-room-native-sprite-patterns.bin"), patterns);
        File.WriteAllText(Path.Combine(rooms, "room-audit.json"), JsonSerializer.Serialize(new
        {
            SourceSha1 = audioSha1, Passed = true,
            Results = new[] { new { Pyramid = 1, Room = 0, MapDifferences = 0, PixelDifferences = 0 } }
        }));
        using var library = new MsxAudioLibrary("Synthetic");
        library.Manifest.Identity = new MsxAudioIdentity { Complete = true, GameId = "kings-valley-1", RomSha1 = audioSha1 };
        var tone = VgmFile.FromEvents(
        [
            new(0, VgmEventKind.Psg, 0, 0xFE, 0), new(0, VgmEventKind.Psg, 1, 0, 0),
            new(0, VgmEventKind.Psg, 7, 0x3E, 0), new(0, VgmEventKind.Psg, 8, 15, 0)
        ], 44100 / 5);
        library.AddClip("synthetic_tone", "Synthetic tone", tone, originalId: 2, "test");
        library.Save(Path.Combine(audio, "native.msxaudio"));
        return generation;
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
