using KingsValley1.Extraction.Presentation;
using KingsValley1.Desktop;
using KingsValley1.Bootstrap;

// A double-clicked game closes its console with it: mirror the output to a log file a player can send.
// Next to the executable first; when that folder is read-only (Program Files, a protected download folder),
// %LOCALAPPDATA%\KingsValley1 instead.
TextWriter? logFile = null;
foreach (string folder in new[] { AppContext.BaseDirectory, FirstRunCache.DefaultRoot })
{
    try
    {
        Directory.CreateDirectory(folder);
        string logPath = Path.Combine(folder, RoomViewerGame.LogFileName);
        var stream = new FileStream(logPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        logFile = TextWriter.Synchronized(new StreamWriter(stream, new System.Text.UTF8Encoding(false)) { AutoFlush = true });
        Console.SetOut(new TeeWriter(Console.Out, logFile));
        Console.SetError(new TeeWriter(Console.Error, logFile));
        Console.WriteLine($"[Program] Log of this run: {logPath}");
        break;
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
    {
        // Read-only folder, or another instance has the log open: try the next folder.
    }
}

// Errors on background threads (extraction, the cartridge dialog) end the process without reaching the catch
// blocks below: record them first.
AppDomain.CurrentDomain.UnhandledException += (_, e) =>
{
    Console.WriteLine($"[Program] FATAL UNHANDLED EXCEPTION: {e.ExceptionObject}");
    logFile?.Flush();
};
TaskScheduler.UnobservedTaskException += (_, e) => Console.WriteLine($"[Program] Unobserved task exception: {e.Exception}");
Console.WriteLine($"[Program] {Environment.OSVersion}, .NET {Environment.Version}, " +
                  $"{(Environment.Is64BitProcess ? "64" : "32")}-bit, culture {System.Globalization.CultureInfo.CurrentCulture.Name}");
Console.WriteLine($"[Program] Start: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = System.Globalization.CultureInfo.InvariantCulture;

bool automatic = args.Length == 0 || args[0].StartsWith("--", StringComparison.Ordinal);
if (args.Contains("--help"))
{
    Console.WriteLine("King's Valley I: launch without arguments to select your cartridge and prepare content automatically.");
    Console.WriteLine("Options: --rom <ROM or ZIP> --cache-root <private directory> --select-rom --setup-only --no-report --editor");
    Console.WriteLine("Research mode: <raw ROM> <verified room capture directory> [--player-lab | <diagnostic> <new evidence directory>]");
    return 0;
}
if (automatic)
{
    try
    {
        string? selected = null;
        string root = FirstRunCache.DefaultRoot;
        bool forceSelect = false, setupOnly = false, showMenu = false, openReport = true, startEditor = false;
        string? editorSmoke = null;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--rom" when i + 1 < args.Length: selected = args[++i]; break;
                case "--cache-root" when i + 1 < args.Length: root = args[++i]; break;
                case "--select-rom": forceSelect = true; break;
                case "--setup-only": setupOnly = true; break;
                case "--menu": showMenu = true; break;
                case "--no-report": openReport = false; break;
                case "--editor": startEditor = true; break;
                case "--editor-smoke" when i + 1 < args.Length: startEditor = true; openReport = false; editorSmoke = Path.GetFullPath(args[++i]); break;
                default: throw new ArgumentException("Unknown or incomplete option: " + args[i]);
            }
        }
        var cache = FirstRunCache.CreateDefault(root);
        byte[]? source = selected != null ? RomSelection.Read(selected) : forceSelect ? null : cache.LoadLastRomBytes();
        if (source == null || showMenu)
        {
            if (setupOnly)
            {
                string? path = CartridgePicker.Select();
                if (path == null) return 0;
                var prepared = cache.Prepare(RomSelection.Read(path), Console.WriteLine);
                Console.WriteLine("Cartridge content is ready: " + prepared.GenerationDirectory);
                if (openReport) ReportLauncher.Open(cache.LastReportPath);
                return 0;
            }
            using var startupGame = new RoomViewerGame(null, null, startLab: true, cache: cache, cacheRoot: root, showStartupMenu: true, openReport: openReport);
            startupGame.Run();
            return 0;
        }
        if (setupOnly)
        {
            var prepared = cache.Prepare(source, Console.WriteLine);
            Console.WriteLine("Cartridge content is ready: " + prepared.GenerationDirectory);
            if (openReport) ReportLauncher.Open(cache.LastReportPath);
            return 0;
        }
        string sha1 = FirstRunCache.IdentifySupportedRom(source);
        if (!cache.HasValidatedGeneration(sha1))
        {
            using var extractGame = new RoomViewerGame(null, null, startLab: true, cache: cache, cacheRoot: root, showStartupMenu: true, autoExtractSource: source, openReport: openReport);
            extractGame.Run();
            return 0;
        }
        var cached = cache.Prepare(source);
        var session = new RoomViewerSession(source, Path.Combine(cached.GenerationDirectory, "Rooms"));
        using var game = new RoomViewerGame(session, null, startLab: true, audioPath: Path.Combine(cached.GenerationDirectory, "Audio", "native.msxaudio"), cache: cache, cacheRoot: root, showStartupMenu: showMenu, openReport: openReport, startEditor: startEditor, editorSmoke: editorSmoke);
        game.Run();
        return 0;
    }
    catch (Exception error)
    {
        Console.Error.WriteLine("Unable to prepare cartridge content: " + error.Message);
        Console.WriteLine("[Program] " + error);
        return 2;
    }
}
if (!(args.Length == 2 || (args.Length == 3 && args[2] == "--player-lab") || (args.Length == 4 && args[2] is "--smoke" or "--motion-smoke" or "--stair-smoke" or "--gem-smoke" or "--knife-smoke" or "--pickaxe-smoke" or "--dig-smoke" or "--throw-smoke" or "--combat-smoke" or "--death-smoke" or "--fall-smoke" or "--exit-smoke" or "--trap-smoke")))
{
    Console.Error.WriteLine("Invalid research arguments. Run --help for cartridge setup and research usage.");
    return 2;
}
try
{
    byte[] source = File.ReadAllBytes(args[0]);
    string hash = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(source));
    var session = new RoomViewerSession(source, args[1]);
    string? evidence = args.Length == 4 ? Path.GetFullPath(args[3]) : null;
    if (evidence != null && (Directory.Exists(evidence) || File.Exists(evidence))) throw new IOException("Evidence directory already exists.");
    if (evidence != null) Directory.CreateDirectory(evidence);
    string audioCandidate = Path.Combine(Path.GetFullPath(args[1]),"..","Audio","native.msxaudio");
    using var game = new RoomViewerGame(session, evidence, args.Length == 4 && args[2] == "--motion-smoke", args.Length == 3 && args[2] == "--player-lab", args.Length == 4 && args[2] == "--stair-smoke", args.Length == 4 ? args[2] switch { "--gem-smoke" => "gem", "--knife-smoke" => "knife", "--pickaxe-smoke" => "pickaxe", "--dig-smoke" => "dig", "--throw-smoke" => "throw", "--combat-smoke" => "combat", "--death-smoke" => "death", "--fall-smoke" => "fall", "--exit-smoke" => "exit", "--trap-smoke" => "trap", _ => null } : null, audioPath: File.Exists(audioCandidate) ? audioCandidate : null);
    game.Run();
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine("Unable to start room viewer: " + error.Message);
    Console.WriteLine("[Program] " + error);
    return 2;
}
