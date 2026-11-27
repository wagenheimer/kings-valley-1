using System.Text.Json;
using KingsValley1.Extraction;
using KingsValley1.Extraction.Stages;
using System.Security.Cryptography;

if (!((args.Length == 2 && args[0] == "inspect") || (args.Length == 3 && args[0] == "extract-stages")))
{
    Console.Error.WriteLine("Usage: KingsValley1.Tool inspect <cartridge.rom>");
    Console.Error.WriteLine("       KingsValley1.Tool extract-stages <cartridge.rom> <new-output-directory>");
    Console.Error.WriteLine("Read-only raw cartridge inspection. ZIP archives and disk images are not supported yet.");
    return 2;
}

try
{
    // Limit allocation before reading. Larger images are outside this initial cartridge catalog.
    using var input = new FileStream(args[1], FileMode.Open, FileAccess.Read, FileShare.Read);
    if (input.Length > 1024 * 1024)
    {
        Console.Error.WriteLine("Input exceeds the 1 MiB inspection limit.");
        return 2;
    }
    byte[] bytes = new byte[checked((int)input.Length)];
    input.ReadExactly(bytes);
    if (args[0] == "extract-stages")
    {
        var inventory = NativeStageExtractor.Extract(bytes);
        string output = Path.GetFullPath(args[2]);
        if (Directory.Exists(output) || File.Exists(output))
        {
            Console.Error.WriteLine("Output already exists; use a new directory to preserve earlier evidence.");
            return 2;
        }
        Directory.CreateDirectory(output);
        var files = new List<object>();
        for (int i = 0; i < inventory.Stages.Length; i++)
        {
            string name = $"pyramid-{i+1:D2}.json";
            byte[] json = JsonSerializer.SerializeToUtf8Bytes(new { Pyramid = i+1, Data = inventory.Stages[i] }, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllBytes(Path.Combine(output, name), json);
            files.Add(new { File = name, Sha256 = Convert.ToHexString(SHA256.HashData(json)).ToLowerInvariant() });
        }
        File.WriteAllText(Path.Combine(output, "manifest.json"), JsonSerializer.Serialize(new { Schema = 1, inventory.SourceSha1, SourceSha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), inventory.PointerTableAddress, inventory.Validation, Files = files }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Extracted {inventory.Stages.Length} structural pyramid documents to {output}. Independent validation remains pending.");
        return 0;
    }
    var report = CartridgeInspector.Inspect(bytes);
    Console.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    return report.Profile is null ? 1 : 0;
}
catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
{
    Console.Error.WriteLine("Unable to process the image or output. Check the paths, permissions and measured cartridge profile.");
    return 2;
}
