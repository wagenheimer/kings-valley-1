using KingsValley1.Extraction.Presentation;
using KingsValley1.Desktop;

if (!(args.Length == 2 || (args.Length == 3 && args[2] == "--player-lab") || (args.Length == 4 && args[2] is "--smoke" or "--motion-smoke" or "--stair-smoke" or "--gem-smoke" or "--knife-smoke" or "--pickaxe-smoke" or "--dig-smoke" or "--throw-smoke" or "--combat-smoke" or "--death-smoke")))
{
    Console.Error.WriteLine("Usage: KingsValley1.Desktop <raw-cartridge.rom> <verified-room-capture-directory> [--player-lab | <diagnostic> <new-evidence-directory>]. Diagnostics: --smoke, --motion-smoke, --stair-smoke, --gem-smoke, --knife-smoke, --pickaxe-smoke, --dig-smoke, --throw-smoke, --combat-smoke, --death-smoke.");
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
    using var game = new RoomViewerGame(session, evidence, args.Length == 4 && args[2] == "--motion-smoke", args.Length == 3 && args[2] == "--player-lab", args.Length == 4 && args[2] == "--stair-smoke", args.Length == 4 ? args[2] switch { "--gem-smoke" => "gem", "--knife-smoke" => "knife", "--pickaxe-smoke" => "pickaxe", "--dig-smoke" => "dig", "--throw-smoke" => "throw", "--combat-smoke" => "combat", "--death-smoke" => "death", _ => null } : null);
    game.Run();
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine("Unable to start room viewer: " + error.Message);
    return 2;
}
