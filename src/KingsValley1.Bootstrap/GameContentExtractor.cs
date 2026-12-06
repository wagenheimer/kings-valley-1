using System.Security.Cryptography;
using KingsValley1.Extraction.Disks;
using KingsValley1.Extraction.Presentation;
using System.Text.Json;
using Wagenheimer.MsxAudio.Extraction;
using Wagenheimer.MsxAudio.Songs;

namespace KingsValley1.Bootstrap;

public sealed record ContentFile(string Path, long Length, string Sha256);
public sealed record ContentManifest(int SchemaRevision, string SourceSha1, ContentFile[] Files);

public static class GameContentExtractor
{
    public const int SchemaRevision = 5;
    public const string ManifestName = "content-manifest.json";

    public static void Extract(byte[] rom, string staging, Action<string>? log = null)
    {
        string sha1 = FirstRunCache.IdentifySupportedRom(rom);
        Directory.CreateDirectory(staging);
        if(ExpandedDisk.Matches(rom))
        {
            ExpandedContentExtractor.Extract(rom,staging,log);
            ExpandedAudioExtractor.Extract(ExpandedDisk.Open(rom),Path.Combine(staging,"Audio","native.msxaudio"),log);
            WriteManifest(staging,sha1);Validate(staging,sha1);return;
        }
        CaptureTitle(rom, Path.Combine(staging, "Presentation"));
        TitleCaptureExtractor.Extract(rom, Path.Combine(staging, "Presentation"), log);
        MapCaptureExtractor.Extract(rom,Path.Combine(staging,"Presentation"),log);
        EndingCaptureExtractor.Extract(rom,Path.Combine(staging,"Presentation"),log);
        RoomCaptureExtractor.Extract(rom, Path.Combine(staging, "Rooms"), log);
        NativeAudioExtractor.Extract(rom, Path.Combine(staging, "Audio", "native.msxaudio"), log);
        WriteManifest(staging, sha1);
        Validate(staging, sha1);
    }

    private static void CaptureTitle(byte[] rom, string output)
    {
        var machine = new MiniMsx(rom) { CapturePsg = false, CaptureScc = false };
        machine.Boot(200_000);
        for (int frame = 0; frame < 600; frame++)
        {
            machine.Frame(30_000);
            if (machine.Memory(0xE000) != 1) continue;
            // Let the native title drawing complete while requiring the same title state.
            for (int settle = 0; settle < 4; settle++) machine.Frame(30_000);
            if (machine.Memory(0xE000) != 1) continue;
            Directory.CreateDirectory(output);
            File.WriteAllBytes(Path.Combine(output, "title.vram.bin"), machine.Vram[..16384]);
            File.WriteAllBytes(Path.Combine(output, "title.registers.bin"), machine.VdpRegisters[..8]);
            return;
        }
        throw new InvalidDataException("The cartridge did not reach its native title state within the bounded capture window.");
    }

    public static void WriteManifest(string directory, string sourceSha1)
    {
        var files = Enumerate(directory).Where(p => p != ManifestName).Select(p =>
        {
            string path = Resolve(directory, p);
            return new ContentFile(p, new FileInfo(path).Length, Hash(path));
        }).ToArray();
        File.WriteAllText(Path.Combine(directory, ManifestName), JsonSerializer.Serialize(new ContentManifest(SchemaRevision, sourceSha1, files), new JsonSerializerOptions { WriteIndented = true }));
    }

    public static void Validate(string directory, string sourceSha1)
    {
        try { ValidateCore(directory, sourceSha1); }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or NullReferenceException or ArgumentException)
        { throw new InvalidDataException("Content validation found malformed metadata.", exception); }
    }

    private static void ValidateCore(string directory, string sourceSha1)
    {
        if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Content links are not allowed.");
        var actual = Enumerate(directory).Where(p => p != ManifestName).ToArray();
        var manifest = JsonSerializer.Deserialize<ContentManifest>(File.ReadAllBytes(Path.Combine(directory, ManifestName)))
            ?? throw new InvalidDataException("Missing content manifest.");
        if (manifest.SchemaRevision != SchemaRevision || manifest.SourceSha1 != sourceSha1 || manifest.Files is null)
            throw new InvalidDataException("Content manifest version or cartridge identity is incompatible.");
        var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in manifest.Files)
        {
            string path = Resolve(directory, file.Path);
            if (file.Path == ManifestName || !listed.Add(file.Path) || !File.Exists(path) || new FileInfo(path).Length != file.Length || Hash(path) != file.Sha256)
                throw new InvalidDataException("Content inventory integrity failed: " + file.Path);
        }
        if (actual.Length != listed.Count || actual.Any(p => !listed.Contains(p)))
            throw new InvalidDataException("Content inventory contains missing or unlisted files.");
        void Require(string path, long? length = null)
        {
            if (!listed.Contains(path) || (length.HasValue && new FileInfo(Resolve(directory, path)).Length != length.Value))
                throw new InvalidDataException("Required content is missing or invalid: " + path);
        }
        if(sourceSha1==ExpandedDisk.Sha1)
        {
            Require("expanded-profile.json");
            using var expandedProfile=JsonDocument.Parse(File.ReadAllBytes(Resolve(directory,"expanded-profile.json")));
            if(expandedProfile.RootElement.GetProperty("GraphicsRevision").GetInt32()!=8 || expandedProfile.RootElement.GetProperty("SourceSha1").GetString()!=sourceSha1 || expandedProfile.RootElement.GetProperty("GameplayBackdropRegister").GetInt32()!=0xE0)throw new InvalidDataException("Incompatible expanded graphics profile.");
            Require("Presentation/konami-logo.vram.bin",16384);Require("Presentation/konami-logo.registers.bin",8);
            Require("Presentation/title.vram.bin",16384);Require("Presentation/title.registers.bin",8);
            Require("Presentation/world-map-audit.json");
            for(int page=1;page<=4;page++){Require($"Presentation/world-map-page-{page:D2}.vram.bin",16384);Require($"Presentation/world-map-page-{page:D2}.registers.bin",8);}
            WorldMapPresentation.Load(Resolve(directory,"Presentation"),sourceSha1);
            foreach(string name in new[]{EndingPresentation.VramName,EndingPresentation.RegistersName,EndingPresentation.FramesName,EndingPresentation.AuditName,EndingPresentation.EventsName})Require("Presentation/"+name);
            if(EndingPresentation.Load(Resolve(directory,"Presentation"),sourceSha1).Events==null)throw new InvalidDataException("The disk's ending is missing its sound and timer events.");
            Require("expanded-stage-inventory.json");Require("Rooms/room-audit.json");Require("Audio/native.msxaudio");Require("Audio/native.msxaudio.diagnostics.json");
            var stages=JsonSerializer.Deserialize<ExpandedStage[]>(File.ReadAllBytes(Resolve(directory,"expanded-stage-inventory.json")))??throw new InvalidDataException("Missing expanded inventory.");
            if(stages.Length!=60 || !stages.Select(s=>s.Number).SequenceEqual(Enumerable.Range(1,60)) || stages.Sum(s=>s.RoomCount)!=95)throw new InvalidDataException("Expanded inventory must cover all 60 pyramids and 95 rooms.");
            var verified=VerifiedCaptureFiles.Open(Path.Combine(directory,"Rooms"),sourceSha1);
            using var diskAudit=JsonDocument.Parse(File.ReadAllBytes(Resolve(directory,"Rooms/room-audit.json")));
            var comparisons=diskAudit.RootElement.GetProperty("Results").EnumerateArray().ToArray();
            if(comparisons.Length!=95 || comparisons.Any(r=>r.GetProperty("MapDifferences").GetInt32()!=0 || r.GetProperty("PixelDifferences").GetInt32()!=0) || comparisons.Select(r=>(r.GetProperty("Pyramid").GetInt32(),r.GetProperty("Room").GetInt32())).Distinct().Count()!=95)throw new InvalidDataException("Expanded native room audit is incomplete.");
            foreach(var stage in stages)for(int room=0;room<stage.RoomCount;room++)
            {
                string stem=$"Rooms/pyramid-{stage.Number:D2}-room-{room:D2}";
                Require(stem+".vram.bin",16384);Require(stem+"-clean.vram.bin",16384);Require(stem+".registers.bin",8);Require(stem+"-layers.json");
                if(File.ReadAllBytes(Resolve(directory,stem+".registers.bin"))[7]!=0xE0)throw new InvalidDataException("Expanded room retained the boot backdrop instead of native gameplay video state.");
                if(!comparisons.Any(r=>r.GetProperty("Pyramid").GetInt32()==stage.Number && r.GetProperty("Room").GetInt32()==room))throw new InvalidDataException("Missing expanded room comparison.");
            }
            Require("Rooms/first-room-native-sat.bin",128);Require("Rooms/first-room-native-sprite-patterns.bin",2048);
            using var diskAudio=MsxAudioLibrary.Load(Resolve(directory,"Audio/native.msxaudio"));
            if(diskAudio.Manifest.Identity is not {Complete:true} diskIdentity || diskIdentity.RomSha1!=sourceSha1 || diskIdentity.ProfileId!="kv1-disk-native-psg" || diskIdentity.ProfileVersion!="1" || diskAudio.Songs.Count+diskAudio.Clips.Count!=19 || diskAudio.FindByOriginalId(1) is not {Loop:true,Music:false})throw new InvalidDataException("Expanded audio is incomplete or mismatched.");
            using var soundReport=JsonDocument.Parse(File.ReadAllBytes(Resolve(directory,"Audio/native.msxaudio.diagnostics.json")));
            var sounds=soundReport.RootElement.GetProperty("Sounds").EnumerateArray().ToArray();
            if(!soundReport.RootElement.GetProperty("Complete").GetBoolean() || soundReport.RootElement.GetProperty("SourceSha1").GetString()!=sourceSha1 || sounds.Length!=19 || sounds.Any(r=>r.GetProperty("Peak").GetDouble()<=0 || !r.GetProperty("LandingStopsChannel").GetBoolean()))throw new InvalidDataException("Expanded audio diagnostics failed.");
            return;
        }
        Require("Presentation/title.vram.bin", 16384);
        Require("Presentation/title.registers.bin", 8);
        foreach (string stem in new[] { TitleCaptureExtractor.IntroStem, TitleCaptureExtractor.StartStem, TitleCaptureExtractor.DemoStem })
        {
            Require($"Presentation/{stem}.vram.bin", 16384); Require($"Presentation/{stem}.registers.bin", 8);
            Require($"Presentation/{stem}.frames.bin"); Require($"Presentation/{NativeFrameStream.AuditName(stem)}");
            NativeFrameStream.Load(Resolve(directory, "Presentation"), stem, sourceSha1);
        }
        Require("Presentation/world-map.vram.bin",16384);
        Require("Presentation/world-map.registers.bin",8);
        Require("Presentation/world-map-audit.json");
        _=KingsValley1.Extraction.Presentation.WorldMapPresentation.Load(Path.Combine(directory,"Presentation"),sourceSha1);
        Require("Presentation/"+EndingPresentation.VramName,16384);
        Require("Presentation/"+EndingPresentation.RegistersName,8);
        Require("Presentation/"+EndingPresentation.FramesName);
        Require("Presentation/"+EndingPresentation.AuditName);
        _=EndingPresentation.Load(Path.Combine(directory,"Presentation"),sourceSha1);
        Require("Rooms/room-audit.json");
        Require("Audio/native.msxaudio");
        Require("Audio/native.msxaudio.diagnostics.json");
        using var audit = JsonDocument.Parse(File.ReadAllBytes(Resolve(directory, "Rooms/room-audit.json")));
        var report = audit.RootElement;
        if (report.GetProperty("SourceSha1").GetString() != sourceSha1 || !report.GetProperty("Passed").GetBoolean())
            throw new InvalidDataException("Native room audit is incomplete or belongs to another cartridge.");
        var results = report.GetProperty("Results").EnumerateArray().ToArray();
        if (results.Length == 0 || results.Select(r => r.GetProperty("Pyramid").GetInt32()).Distinct().Count() != 15)
            throw new InvalidDataException("Native room audit does not cover all 15 pyramids.");
        var rooms = new HashSet<string>();
        foreach (var result in results)
        {
            int pyramid = result.GetProperty("Pyramid").GetInt32(), room = result.GetProperty("Room").GetInt32();
            if (pyramid is < 1 or > 15 || room is < 0 or > 2 || result.GetProperty("MapDifferences").GetInt32() != 0 || result.GetProperty("KnifeMapDifferences").GetInt32() != 0 || result.GetProperty("PixelDifferences").GetInt32() != 0)
                throw new InvalidDataException("Native room comparison failed.");
            string stem = $"Rooms/pyramid-{pyramid:D2}-room-{room:D2}";
            if (!rooms.Add(stem)) throw new InvalidDataException("Duplicate native room audit entry.");
            Require(stem + ".vram.bin", 16384); Require(stem + "-clean.vram.bin", 16384);
            Require(stem + ".registers.bin", 8); Require(stem + "-layers.json");
        }
        using var audio = MsxAudioLibrary.Load(Resolve(directory, "Audio/native.msxaudio"));
        if (audio.Manifest.Identity is not { Complete: true } identity || identity.RomSha1 != sourceSha1 || identity.ProfileVersion != NativeAudioExtractor.ProfileVersion || audio.Songs.Count() + audio.Clips.Count() != 17)
            throw new InvalidDataException("Native audio inventory is incomplete or incompatible.");
        if (audio.FindByOriginalId(1) is not { Loop: true, Music: false })
            throw new InvalidDataException("The native falling loop is missing.");
        var diagnostics = JsonSerializer.Deserialize<AudioExtractionReport>(File.ReadAllBytes(Resolve(directory, "Audio/native.msxaudio.diagnostics.json")));
        if (diagnostics is not { Complete: true } || diagnostics.RomSha1 != sourceSha1 || diagnostics.ProfileVersion != NativeAudioExtractor.ProfileVersion || diagnostics.Fall is not { RepeatedPsgEventsMatch: true, LandingStopsChannel: true, CycleTicks: 8192 } || diagnostics.Sounds.Count != 16 || diagnostics.Sounds.Any(s => s.Silent || s.Peak <= 0 || s.ReachedCaptureLimit || s.Termination is not ("driver-stopped" or "driver-cycle")))
            throw new InvalidDataException("Native audio diagnostics do not satisfy the extraction readiness contract.");
    }

    private static IEnumerable<string> Enumerate(string directory)
    {
        // Refuse links before recursion, so inventory cannot escape the selected generation.
        foreach (string path in Directory.EnumerateFileSystemEntries(directory).Order(StringComparer.Ordinal))
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Content links are not allowed.");
            if (Directory.Exists(path))
                foreach (string child in Enumerate(path)) yield return Path.GetFileName(path) + "/" + child;
            else yield return Path.GetFileName(path);
        }
    }
    private static string Resolve(string directory, string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || relative.Contains('\\') || relative.Contains(':') || Path.IsPathRooted(relative) || relative.Split('/').Any(p => p is "" or "." or ".."))
            throw new InvalidDataException("Unsafe content inventory path.");
        string path = Path.GetFullPath(Path.Combine(directory, relative));
        string parent = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(parent, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Content path escapes its generation.");
        return path;
    }
    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
}
