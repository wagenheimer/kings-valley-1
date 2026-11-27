using System.Security.Cryptography;
using System.Text.Json;

namespace KingsValley1.Extraction.Presentation;

public sealed class VerifiedCaptureFiles
{
    private readonly Dictionary<string, byte[]> _files = new(StringComparer.Ordinal);
    public static VerifiedCaptureFiles Open(string directory, string sourceSha1)
    {
        var result = new VerifiedCaptureFiles();
        using var report = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "room-audit.json")));
        var root = report.RootElement;
        if (!root.GetProperty("Passed").GetBoolean() || !string.Equals(root.GetProperty("SourceSha1").GetString(), sourceSha1, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The successful capture manifest must match the supplied cartridge.");
        foreach (var file in root.GetProperty("Files").EnumerateArray())
        {
            string name = file.GetProperty("File").GetString() ?? "";
            if (string.IsNullOrWhiteSpace(name) || name is "." or ".." || name.IndexOfAny(['/', '\\', ':']) >= 0 || name != Path.GetFileName(name))
                throw new InvalidDataException("Capture file names must remain inside the manifest directory.");
            byte[] bytes = File.ReadAllBytes(Path.Combine(directory, name));
            if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), file.GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Capture checksum mismatch: " + name);
            if (!result._files.TryAdd(name, bytes)) throw new InvalidDataException("Duplicate capture filename.");
        }
        return result;
    }
    public byte[] Read(string name) => _files.TryGetValue(name, out var bytes) ? bytes.ToArray() : throw new InvalidDataException("Capture is missing required file: " + name);
}
