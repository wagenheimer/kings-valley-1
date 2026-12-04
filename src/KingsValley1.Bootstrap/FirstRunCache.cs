using System.Security.Cryptography;
using System.Text.Json;
using KingsValley1.Extraction;
using KingsValley1.Extraction.Disks;

namespace KingsValley1.Bootstrap;

public sealed record CachedGame(string RomPath, string GenerationDirectory, string SourceSha1);

/// <summary>Publishes validated, immutable user-owned extraction generations.</summary>
public sealed class FirstRunCache
{
    public static string DefaultRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KingsValley1");
    private readonly string root;
    private readonly Action<byte[], string, Action<string>?> extract;
    private readonly Action<string, string> validate;
    private readonly Func<byte[], string> identify;
    private readonly Func<ExtractionAttempt, string>? report;
    private sealed record Pointer(string SourceSha1, string Generation);

    public FirstRunCache(string root, Action<byte[], string, Action<string>?> extract,
        Action<string, string> validate, Func<byte[], string>? identify = null, Func<ExtractionAttempt, string>? report = null)
    {
        this.root = Path.GetFullPath(root);
        this.extract = extract;
        this.validate = validate;
        this.identify = identify ?? IdentifySupportedRom;
        this.report = report;
    }

    /// <summary>The standard cache: game extractor, validator and the offline extraction report.</summary>
    public static FirstRunCache CreateDefault(string root) => new(root, GameContentExtractor.Extract, GameContentExtractor.Validate,
        report: attempt => ExtractionReportBuilder.Build(attempt, ExtractionReportBuilder.DirectoryFor(Path.GetFullPath(root), attempt.SourceSha1)));

    /// <summary>The report written for the most recent fresh extraction attempt of this instance, successful or failed.</summary>
    public string? LastReportPath { get; private set; }

    public static string IdentifySupportedRom(byte[] rom)
    {
        if(ExpandedDisk.Matches(rom))return ExpandedDisk.Sha1;
        var inspection = CartridgeInspector.Inspect(rom);
        if (inspection.Profile?.Id is not ("local-dda0" or "local-bbbb" or "local-43dc" or "local-a438"))
            throw new InvalidDataException("Unsupported cartridge image. Select a supported original 16 KiB cartridge or the identified Konami Game Collection expanded disk image.");
        return inspection.Sha1;
    }

    public CachedGame Prepare(byte[] rom, Action<string>? log = null)
    {
        // Snapshot caller-owned bytes so identification, storage and extraction see the same input.
        rom = rom.ToArray();
        LastReportPath = null;
        string sha1 = identify(rom);
        if (sha1 != Hash(rom)) throw new InvalidDataException("Cartridge identity does not match its SHA-1.");
        Directory.CreateDirectory(root);
        // Serialize publication and repair across processes using the same private cache.
        using var cacheLock = new FileStream(Path.Combine(root, ".prepare.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        string cartridges = Path.Combine(root, "Cartridges");
        Directory.CreateDirectory(cartridges);
        string romPath = Path.Combine(cartridges, sha1 + (sha1==ExpandedDisk.Sha1?".dsk":".rom"));
        if (!File.Exists(romPath) || Hash(File.ReadAllBytes(romPath)) != sha1) AtomicWrite(romPath, rom);
        string perRom = Path.Combine(root, "Graphics", sha1);
        string generations = Path.Combine(perRom, "generations");
        Directory.CreateDirectory(generations);
        string current = Path.Combine(perRom, "current.json");
        var pointer = ReadPointer(current);
        if (pointer is not null && pointer.SourceSha1 == sha1 && SafeGeneration(pointer.Generation))
        {
            string existing = Path.Combine(generations, pointer.Generation);
            try
            {
                validate(existing, sha1);
                PublishLast(sha1);
                log?.Invoke("Reusing validated cartridge content.");
                return new(romPath, existing, sha1);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
            {
                log?.Invoke("Cached content requires repair: " + exception.Message);
            }
        }
        string generation = Guid.NewGuid().ToString("N");
        string staging = Path.Combine(perRom, "staging", generation);
        string published = Path.Combine(generations, generation);
        Directory.CreateDirectory(staging);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        string? failure = null;
        try
        {
            // Failed attempts remain isolated for diagnostics and never replace the current pointer.
            extract(rom, staging, log);
            validate(staging, sha1);
            Directory.Move(staging, published);
            validate(published, sha1);
            AtomicWrite(current, JsonSerializer.SerializeToUtf8Bytes(new Pointer(sha1, generation)));
            PublishLast(sha1);
            return new(romPath, published, sha1);
        }
        catch (Exception exception)
        {
            failure = exception.Message;
            throw;
        }
        finally
        {
            WriteReport(new(sha1, failure == null ? published : Directory.Exists(published) ? published : staging,
                failure == null ? "completed" : "failed", clock.Elapsed.TotalSeconds, failure), log);
        }
    }

    // A report is a convenience: it never changes the outcome of the extraction it describes.
    private void WriteReport(ExtractionAttempt attempt, Action<string>? log)
    {
        if (report == null) return;
        try
        {
            LastReportPath = report(attempt);
            log?.Invoke("Extraction report: " + LastReportPath);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            log?.Invoke("Could not write the extraction report: " + exception.Message);
        }
    }

    public byte[]? LoadLastRomBytes()
    {
        var pointer = ReadPointer(Path.Combine(root, "last-rom.json"));
        if (pointer is null || !SafeSha1(pointer.SourceSha1)) return null;
        return LoadCachedBytes(pointer.SourceSha1);
    }

    public byte[]? LoadCachedBytes(string sha1)
    {
        if (!SafeSha1(sha1)) return null;
        string path = Path.Combine(root, "Cartridges", sha1 + (sha1 == ExpandedDisk.Sha1 ? ".dsk" : ".rom"));
        try
        {
            if (!File.Exists(path)) return null;
            byte[] bytes = File.ReadAllBytes(path);
            return Hash(bytes) == sha1 && identify(bytes) == sha1 ? bytes : null;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException) { return null; }
    }

    public bool HasValidatedGeneration(string sha1)
    {
        if (!SafeSha1(sha1)) return false;
        string perRom = Path.Combine(root, "Graphics", sha1);
        var pointer = ReadPointer(Path.Combine(perRom, "current.json"));
        if (pointer is null || pointer.SourceSha1 != sha1 || !SafeGeneration(pointer.Generation)) return false;
        string existing = Path.Combine(perRom, "generations", pointer.Generation);
        try { validate(existing, sha1); return true; }
        catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException or UnauthorizedAccessException) { return false; }
    }

    private void PublishLast(string sha1) => AtomicWrite(Path.Combine(root, "last-rom.json"), JsonSerializer.SerializeToUtf8Bytes(new Pointer(sha1, "")));
    private static bool SafeSha1(string? value) => value is { Length: 40 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    private static bool SafeGeneration(string? value) => value is { Length: 32 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA1.HashData(bytes)).ToLowerInvariant();
    private static Pointer? ReadPointer(string path)
    {
        try { return JsonSerializer.Deserialize<Pointer>(File.ReadAllBytes(path)); }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }
    private static void AtomicWrite(string path, byte[] bytes)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes);
            stream.Flush(true);
        }
        File.Move(temporary, path, true);
    }
}

