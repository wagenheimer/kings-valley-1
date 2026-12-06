using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KingsValley1.Extraction.Disks;
using Wagenheimer.MsxAudio.Mixing;
using Wagenheimer.MsxAudio.Songs;
using Wagenheimer.MsxGraphics.Formats;
using Wagenheimer.MsxGraphics.Reports;
using Wagenheimer.MsxGraphics.Video;

namespace KingsValley1.Bootstrap;

/// <summary>One finished extraction attempt, successful or not. The directory may be a partial staging area.</summary>
public sealed record ExtractionAttempt(string SourceSha1, string Directory, string Outcome, double ElapsedSeconds, string? Failure = null);

/// <summary>
/// Collects King's Valley I evidence from one generation and renders it with the shared offline report.
/// Reads only the private generation; writes only under the report directory.
/// </summary>
public static class ExtractionReportBuilder
{
    public const string CartridgeVariant = "1985 cartridge";
    public const string DiskVariant = "1988 disk";
    private const int PreviewSampleRate = 22050;
    private const double MaxPreviewSeconds = 600;
    private static readonly byte[] TmsPaletteRgba = Tms9918.Palette
        .SelectMany((c, i) => new[] { c.R, c.G, c.B, i == 0 ? (byte)0 : (byte)255 }).ToArray();
    private static readonly byte[] OpaquePaletteRgba = Tms9918.Palette.SelectMany(c => new[] { c.R, c.G, c.B, (byte)255 }).ToArray();

    /// <summary>The per-cartridge report folder, kept beside the private generations.</summary>
    public static string DirectoryFor(string cacheRoot, string sourceSha1) => Path.Combine(cacheRoot, "Reports", sourceSha1);

    /// <summary>Writes index.html, report.json and media previews; returns the HTML path.</summary>
    public static string Build(ExtractionAttempt attempt, string reportDirectory, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        bool disk = attempt.SourceSha1 == ExpandedDisk.Sha1;
        var report = new ExtractionReportDocument
        {
            GameTitle = "King's Valley",
            Variant = disk ? DiskVariant : CartridgeVariant,
            RomName = disk ? "Konami Game Collection Vol. 1 (1988), expanded disk" : "King's Valley (1985), original 16 KiB cartridge",
            RomSha1 = attempt.SourceSha1,
            Outcome = attempt.Outcome,
            ElapsedSeconds = attempt.ElapsedSeconds
        };
        Directory.CreateDirectory(reportDirectory);
        if (!string.IsNullOrWhiteSpace(attempt.Failure)) report.Notices.Add("The run did not finish: " + attempt.Failure);
        if (!Directory.Exists(attempt.Directory)) report.Notices.Add("No extracted content was found for this run.");
        else
        {
            CollectValidation(attempt, report);
            CollectPictures(attempt.Directory, report);
            CollectRoomAudit(attempt.Directory, report, disk);
            CollectAudio(attempt, report, reportDirectory, log);
            CollectFiles(attempt.Directory, report);
        }
        AddLimitations(report, disk);
        string html = HtmlExtractionReport.Render(report);
        AtomicWrite(Path.Combine(reportDirectory, "report.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        string path = Path.Combine(reportDirectory, "index.html");
        AtomicWrite(path, html);
        log?.Invoke($"Extraction report: {report.Pictures.Count} previews, {report.Sounds.Count} sounds, {report.Files.Count} files.");
        return path;
    }

    private static void CollectValidation(ExtractionAttempt attempt, ExtractionReportDocument report)
    {
        try
        {
            GameContentExtractor.Validate(attempt.Directory, attempt.SourceSha1);
            report.Checks.Add(new("content-manifest", "valid", "Every file matches its recorded size and SHA-256; required rooms, screens and sounds are present."));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            report.Checks.Add(new("content-manifest", "invalid", ex.Message));
            report.Notices.Add("This content did not pass the readiness checks, so the game does not use it. The previews below show what was produced.");
        }
    }

    private static void CollectPictures(string root, ExtractionReportDocument report)
    {
        foreach (var (folder, category) in new[] { ("Presentation", "Screens"), ("Rooms", "Rooms") })
        {
            string directory = Path.Combine(root, folder);
            if (!Directory.Exists(directory)) continue;
            foreach (string vram in Directory.EnumerateFiles(directory, "*.vram.bin").Order(StringComparer.Ordinal))
            {
                string stem = Path.GetFileName(vram)[..^".vram.bin".Length];
                // Clean backgrounds share the gameplay registers and stay in the inventory; one preview per room is enough.
                if (stem.EndsWith("-clean", StringComparison.Ordinal)) continue;
                try
                {
                    byte[] registers = File.ReadAllBytes(Path.Combine(directory, stem + ".registers.bin"));
                    byte[] pixels = Tms9918.DecodeScreen2(File.ReadAllBytes(vram), registers, true);
                    report.Pictures.Add(new(stem, category, 256, 192, Convert.ToBase64String(Packed4Bpp.Pack(pixels)), OpaquePaletteRgba));
                }
                catch (Exception ex) when (ex is IOException or ArgumentException or InvalidDataException)
                { report.Notices.Add($"Could not preview {folder}/{stem}: {ex.Message}"); }
            }
        }
        CollectSprites(Path.Combine(root, "Rooms"), report);
    }

    /// <summary>Previews the first room's native sprite table: every visible SAT entry and the full pattern table.</summary>
    private static void CollectSprites(string rooms, ExtractionReportDocument report)
    {
        string satPath = Path.Combine(rooms, "first-room-native-sat.bin");
        string patternPath = Path.Combine(rooms, "first-room-native-sprite-patterns.bin");
        if (!File.Exists(satPath) || !File.Exists(patternPath)) return;
        try
        {
            byte[] sat = File.ReadAllBytes(satPath), patterns = File.ReadAllBytes(patternPath);
            if (sat.Length != 128 || patterns.Length != 2048) throw new InvalidDataException("Unexpected sprite table size.");
            string? registersPath = Directory.EnumerateFiles(rooms, "*-room-00.registers.bin").Order(StringComparer.Ordinal).FirstOrDefault();
            bool large = registersPath == null || (File.ReadAllBytes(registersPath)[1] & 2) != 0;
            int size = large ? 16 : 8;
            for (int entry = 0; entry < 32 && sat[entry * 4] != 208; entry++)
            {
                int pattern = sat[entry * 4 + 2] & (large ? 0xFC : 0xFF), color = sat[entry * 4 + 3] & 15;
                if (color == 0) continue;
                byte[] pixels = SpritePixels(patterns, pattern, large, (byte)color);
                report.Pictures.Add(new($"sprite-{entry:D2}-pattern-{pattern:D3}", "Sprites · first room", size, size,
                    Convert.ToBase64String(Packed4Bpp.Pack(pixels)), TmsPaletteRgba, VisiblePixels: pixels.Count(p => p != 0)));
            }
            // All 256 8x8 patterns in a 16 by 16 grid: drawn in white so unused slots remain visible as gaps.
            byte[] sheet = new byte[128 * 128];
            for (int code = 0; code < 256; code++)
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < 8; x++)
                        if ((patterns[code * 8 + y] & (128 >> x)) != 0) sheet[((code / 16) * 8 + y) * 128 + (code % 16) * 8 + x] = 15;
            report.Pictures.Add(new("sprite-pattern-table", "Sprites · first room", 128, 128,
                Convert.ToBase64String(Packed4Bpp.Pack(sheet)), TmsPaletteRgba, VisiblePixels: sheet.Count(p => p != 0)));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or IndexOutOfRangeException)
        { report.Notices.Add("Could not preview the native sprite table: " + ex.Message); }
    }

    /// <summary>Mode 1 sprite layout: a 16x16 sprite is four 8x8 blocks ordered top-left, bottom-left, top-right, bottom-right.</summary>
    public static byte[] SpritePixels(byte[] patterns, int pattern, bool large, byte color)
    {
        int size = large ? 16 : 8;
        byte[] pixels = new byte[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int block = large ? (x / 8) * 2 + y / 8 : 0;
                byte bits = patterns[((pattern + block) * 8 + (y & 7)) & 2047];
                if ((bits & (128 >> (x & 7))) != 0) pixels[y * size + x] = color;
            }
        return pixels;
    }

    private static void CollectRoomAudit(string root, ExtractionReportDocument report, bool disk)
    {
        string path = Path.Combine(root, "Rooms", "room-audit.json");
        int expected = disk ? 60 : 15;
        if (!File.Exists(path)) { report.Notices.Add($"No room audit was found. Expected {expected} pyramids."); return; }
        try
        {
            using var audit = JsonDocument.Parse(File.ReadAllBytes(path));
            var results = audit.RootElement.GetProperty("Results").EnumerateArray().ToArray();
            report.StageCount = results.Select(r => r.GetProperty("Pyramid").GetInt32()).Distinct().Count();
            report.ReferencedRoomCount = results.Length;
            int mismatched = results.Count(r => r.GetProperty("MapDifferences").GetInt32() != 0 || r.GetProperty("PixelDifferences").GetInt32() != 0);
            bool passed = audit.RootElement.GetProperty("Passed").GetBoolean() && mismatched == 0;
            report.Checks.Add(new("room-audit", passed ? "valid" : "invalid",
                $"{results.Length} rooms in {report.StageCount} pyramids rebuilt from native bytes and compared with the cartridge's own rendering; {mismatched} differ."));
            if (report.StageCount < expected) report.Notices.Add($"Found {report.StageCount} of {expected} pyramids.");
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or IOException)
        { report.Checks.Add(new("room-audit", "invalid", "The room audit could not be read: " + ex.Message)); }
    }

    private static void CollectAudio(ExtractionAttempt attempt, ExtractionReportDocument report, string reportDirectory, Action<string>? log)
    {
        string package = Path.Combine(attempt.Directory, "Audio", "native.msxaudio");
        if (!File.Exists(package)) { report.Notices.Add("The audio package was not produced in this run."); return; }
        try
        {
            using var library = MsxAudioLibrary.Load(package);
            if (library.Manifest.Identity is not { } identity || !string.Equals(identity.RomSha1, attempt.SourceSha1, StringComparison.OrdinalIgnoreCase))
            { report.Notices.Add("The audio package does not match this cartridge. It was not included in the catalog."); return; }
            if (!identity.Complete) report.Notices.Add("This audio package is a partial extraction.");
            string fingerprint = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(package)))[..16].ToLowerInvariant();
            string media = Path.Combine(reportDirectory, "media");
            Directory.CreateDirectory(media);
            foreach (var song in library.Songs.Concat(library.Clips).OrderBy(s => s.OriginalId ?? int.MaxValue))
            {
                string? preview = null;
                try
                {
                    string name = fingerprint + "_" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(song.Id)))[..16].ToLowerInvariant() + ".wav";
                    string output = Path.Combine(media, name);
                    if (!File.Exists(output) || new FileInfo(output).Length <= 44)
                    {
                        log?.Invoke("Audio preview: " + song.Name);
                        double end = song.Loop ? song.LoopStart + song.LoopSeconds : song.Seconds;
                        if (!double.IsFinite(end) || end <= 0 || end > MaxPreviewSeconds) throw new InvalidDataException("Preview duration is outside the supported limit.");
                        var pcm = MsxSoundRenderer.Render(library.LoadVgm(song), AudioProfile.Original.WithOversample(1), PreviewSampleRate, 0, end);
                        if (pcm.Peak <= 0) throw new InvalidDataException("The preview produced no audio.");
                        WriteWave(output, pcm);
                    }
                    preview = "media/" + name;
                }
                catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException or InvalidOperationException)
                { report.Notices.Add($"The preview for {song.Name} could not be generated: {ex.Message}"); }
                report.Sounds.Add(new(song.Id, song.Name, song.OriginalId, song.Music, song.Seconds, song.Loop, song.LoopStart, song.LoopSeconds,
                    preview, "Captured from the native sound driver · " + string.Join(" · ", song.Tags ?? [])));
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException or InvalidOperationException or JsonException)
        { report.Notices.Add("Could not open the audio catalog: " + ex.Message); }
    }

    private static void CollectFiles(string root, ExtractionReportDocument report)
    {
        foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) continue;
            string relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            try
            {
                using var stream = File.OpenRead(file);
                report.Files.Add(new(relative, Category(relative), stream.Length, Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant(), Detail(relative)));
            }
            catch (IOException ex) { report.Notices.Add($"Could not read {relative}: {ex.Message}"); }
        }
    }

    private static string Category(string relative) => relative.Split('/')[0] switch
    {
        "Presentation" => "Screens",
        "Rooms" => "Rooms and sprites",
        "Audio" => "Audio",
        _ => "Inventory and metadata"
    };

    private static string Detail(string relative) => relative switch
    {
        _ when relative.EndsWith("-clean.vram.bin", StringComparison.Ordinal) => "Room background without items · 16 KiB VRAM snapshot",
        _ when relative.EndsWith(".vram.bin", StringComparison.Ordinal) => "SCREEN 2 VRAM snapshot · 16 KiB",
        _ when relative.EndsWith(".registers.bin", StringComparison.Ordinal) => "VDP registers 0 to 7",
        _ when relative.EndsWith("-layers.json", StringComparison.Ordinal) => "Room layers: terrain, stairs, gems, tools and doors",
        _ when relative.EndsWith(".msxaudio", StringComparison.Ordinal) => "Audio package captured from the native driver",
        _ when relative.EndsWith("audit.json", StringComparison.Ordinal) => "Comparison against the cartridge's own routines",
        GameContentExtractor.ManifestName => "Inventory with sizes and SHA-256 for every file",
        _ => ""
    };

    private static void AddLimitations(ExtractionReportDocument report, bool disk)
    {
        report.Notices.Add("Previews decode the extracted VRAM snapshots with an independent SCREEN 2 decoder. A matching preview does not by itself establish pixel fidelity to the original hardware.");
        report.Notices.Add("Sprites come from the first room's native sprite table. Other poses appear only while playing and are not captured here.");
        report.Notices.Add(disk
            ? "The 1988 disk's native level editor and part of its inter-stage presentation are not extracted yet."
            : "The 1985 cartridge's title, PLAY START and demo wipes are replayed from native frame captures. The remake adds its own main menu between the title and PLAY START.");
    }

    private static void WriteWave(string path, RenderedAudio pcm)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var writer = new BinaryWriter(File.Create(temporary)))
            {
                byte[] bytes = pcm.ToPcmBytes();
                writer.Write("RIFF"u8); writer.Write(36 + bytes.Length); writer.Write("WAVE"u8);
                writer.Write("fmt "u8); writer.Write(16); writer.Write((short)1); writer.Write((short)pcm.Channels);
                writer.Write(pcm.SampleRate); writer.Write(pcm.SampleRate * pcm.Channels * 2);
                writer.Write((short)(pcm.Channels * 2)); writer.Write((short)16);
                writer.Write("data"u8); writer.Write(bytes.Length); writer.Write(bytes);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private static void AtomicWrite(string path, string contents)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllText(temporary, contents, new UTF8Encoding(false)); File.Move(temporary, path, overwrite: true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
