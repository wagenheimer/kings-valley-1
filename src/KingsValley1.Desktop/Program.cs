using KingsValley1.Extraction.Presentation;
using KingsValley1.Desktop;

if (args.Length is not (2 or 4) || (args.Length == 4 && args[2] != "--smoke"))
{
    Console.Error.WriteLine("Usage: KingsValley1.Desktop <raw-cartridge.rom> <verified-room-capture-directory> [--smoke <new-evidence-directory>]");
    return 2;
}
try
{
    byte[] source = File.ReadAllBytes(args[0]);
    string hash = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(source));
    if (hash.Equals("906f91a8e86dfaf2d2321c27b5b5565b4a67c090", StringComparison.OrdinalIgnoreCase))
        throw new InvalidDataException("This is Konami Game Collection Vol. 1 Disk 2, the expanded 60-level/editor edition. Its files are identified, but disk gameplay is not implemented. The room viewer currently requires an inventoried 16 KiB original cartridge and matching captures. See docs/ROM_GUIDE.md.");
    var session = new RoomViewerSession(source, args[1]);
    string? evidence = args.Length == 4 ? Path.GetFullPath(args[3]) : null;
    if (evidence != null && (Directory.Exists(evidence) || File.Exists(evidence))) throw new IOException("Evidence directory already exists.");
    if (evidence != null) Directory.CreateDirectory(evidence);
    using var game = new RoomViewerGame(session, evidence);
    game.Run();
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine("Unable to start room viewer: " + error.Message);
    return 2;
}
