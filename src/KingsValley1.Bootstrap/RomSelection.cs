using System.IO.Compression;

namespace KingsValley1.Bootstrap;

public static class RomSelection
{
    public static byte[] Read(string path)
    {
        if (!string.Equals(Path.GetExtension(path), ".zip", StringComparison.OrdinalIgnoreCase))
        {
            byte[] bytes = File.ReadAllBytes(path);
            FirstRunCache.IdentifySupportedRom(bytes);
            return bytes;
        }
        using var zip = ZipFile.OpenRead(path);
        var candidates = new List<byte[]>();
        foreach (var entry in zip.Entries.Where(e => e.Length is 16384 or 737280))
        {
            using var source = entry.Open();
            using var buffer = new MemoryStream();
            source.CopyTo(buffer);
            var bytes = buffer.ToArray();
            try { FirstRunCache.IdentifySupportedRom(bytes); candidates.Add(bytes); }
            catch (InvalidDataException) { }
        }
        if (candidates.Count != 1) throw new InvalidDataException("The ZIP must contain exactly one supported cartridge or expanded disk image. Select a single supported source instead.");
        return candidates[0];
    }
}
