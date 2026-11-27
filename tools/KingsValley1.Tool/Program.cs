using System.Text.Json;
using KingsValley1.Extraction;

if (args.Length != 2 || args[0] != "inspect")
{
    Console.Error.WriteLine("Usage: KingsValley1.Tool inspect <cartridge.rom>");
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
    var report = CartridgeInspector.Inspect(bytes);
    Console.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    return report.Profile is null ? 1 : 0;
}
catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
{
    Console.Error.WriteLine("Unable to inspect the input file. Check its path and read permissions.");
    return 2;
}
