using System.Buffers.Binary;
using System.Security.Cryptography;

namespace KingsValley1.Extraction.Stages;

public sealed record NativeStageInventory(string SourceSha1, int PointerTableAddress, string Validation, NativeStage[] Stages);

public static class NativeStageExtractor
{
    public static NativeStageInventory Extract(byte[] image)
    {
        string hash = Convert.ToHexString(SHA1.HashData(image)).ToLowerInvariant();
        int table = hash switch
        {
            "dda0d1bf4da8b159d08add8b7f4dc75da3e6e242" or "43dc3911b9a336bb7b17bdbe6e48464e01f2c425" or "a4383f789482a9e868a9f136aa722129673c2a81" => 0x6D70,
            "bbbb29b2b4e627e874107faed8445843380b0414" => 0x6D68,
            _ => throw new InvalidDataException("No measured stage-table profile exists for this cartridge hash.")
        };
        if (image.Length != 16384) throw new InvalidDataException("The measured profile requires a 16 KiB cartridge.");
        ushort Word(int address) => BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(address - 0x4000, 2));
        int[] pointers = Enumerable.Range(0, 15).Select(i => (int)Word(table + i * 2)).ToArray();
        ushort[] halfMaps = Enumerable.Range(0, 4).Select(i => Word(table + 30 + i * 2)).ToArray();
        if (pointers.Distinct().Count() != 15 || pointers.Any(p => p < 0x4000 || p >= 0x8000))
            throw new InvalidDataException("Invalid pyramid pointer inventory.");
        var stages = pointers.Select(address =>
        {
            int? next = pointers.Where(p => p > address).Cast<int?>().Min();
            var stage = NativeStageDecoder.Decode(image, address, next ?? table, halfMaps);
            if (next.HasValue && stage.EndAddress != next.Value)
                throw new InvalidDataException("Decoded stage length does not match the next data boundary.");
            return stage;
        }).ToArray();
        return new(hash, table, "Structural extraction only; independent reference comparison remains pending.", stages);
    }
}
