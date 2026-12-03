using System.Security.Cryptography;
using System.Text.Json;
using Wagenheimer.MsxAudio.Extraction;
using Wagenheimer.MsxAudio.Songs;

namespace KingsValley1.Bootstrap;

public sealed record AudioExtractionReport(string RomSha1, string ProfileVersion, bool Complete,
    IReadOnlyList<SoundCaptureDiagnostic> Sounds, IReadOnlyList<int> UnsupportedIds,
    IReadOnlyList<int> NativeSilentIds, IReadOnlyDictionary<int,int> NativeCommands, NativeFallAudioReport? Fall = null);

/// <summary>Runs the original cartridge's isolated PSG sequencer; never manufactures audio.</summary>
public static class NativeAudioExtractor
{
    public const string ProfileVersion = "2";
    private static readonly HashSet<string> Supported = new(StringComparer.Ordinal)
    {
        "dda0d1bf4da8b159d08add8b7f4dc75da3e6e242", "bbbb29b2b4e627e874107faed8445843380b0414",
        "43dc3911b9a336bb7b17bdbe6e48464e01f2c425", "a4383f789482a9e868a9f136aa722129673c2a81"
    };
    private static readonly Dictionary<int, string> Names = new()
    {
        [3]="door_spin", [4]="pickup", [5]="pickaxe", [6]="knife_throw", [7]="mummy_appear",
        [8]="mummy_hit", [9]="gem", [10]="extra_life", [11]="ingame", [13]="door_close",
        [15]="pyramid_bell", [17]="map_fanfare", [20]="stage_clear", [23]="start_game",
        [26]="game_over", [29]="death"
    };

    public static AudioExtractionReport Extract(byte[] rom, string outputFile, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(rom);
        string sha = Convert.ToHexString(SHA1.HashData(rom)).ToLowerInvariant();
        if (!Supported.Contains(sha)) throw new InvalidDataException("No verified native audio profile matches this cartridge.");
        string temporaryRom = Path.Combine(Path.GetTempPath(), "kv1-audio-" + Guid.NewGuid().ToString("N") + ".rom");
        var diagnostics = new List<SoundCaptureDiagnostic>();
        using var merged = new MsxAudioLibrary("King's Valley original PSG audio");
        merged.Manifest.Identity = new MsxAudioIdentity
        {
            GameId="kings-valley-1", Variant="msx1", RomSha1=sha, ProfileId="kv1-native-psg",
            ProfileVersion=ProfileVersion, Complete=false
        };
        merged.Manifest.Source = "User cartridge; isolated native Z80 PSG sequencer at 60 Hz";
        try
        {
            File.WriteAllBytes(temporaryRom, rom);
            foreach (var group in new[] { (Mask:0, Ids:new[] {3,4,6,8,9,29}), (Mask:0x40, Ids:new[] {5}),
                         (Mask:0x80, Ids:new[] {7,10,11,13,15,17,20,23,26}) })
            {
                bool early = sha == "bbbb29b2b4e627e874107faed8445843380b0414";
                var profile = new RomExtractionProfile
                {
                    Name="King's Valley native PSG", GameId="kings-valley-1", Variant="msx1",
                    ProfileId="kv1-native-psg", ProfileVersion=ProfileVersion, RomSha1=[sha], RomType="linear",
                    BootCartridge=false, BlockGameSoundCalls=false, SoundCallAddress=early ? 0x7A9E : 0x7AA9,
                    PlayerAddress=early ? 0x7B37 : 0x7B36, StopId=32, ResetAddresses=[0xE012,0xE020,0xE02E],
                    IdMask=group.Mask, Ids=group.Ids.ToList(), RequiredIds=group.Ids.ToList(),
                    MusicIds=[11,13,15,17,20,23,26,29], OneShotMusicIds=[23,29],
                    RequiredLoopIds=group.Ids.Contains(11) ? [11] : [], Names=Names,
                    SecondsPerId=30, SecondsPerSong=180, RefreshRate=60,
                    NameSources=group.Ids.ToDictionary(id=>id,id=>$"native SetMusic command 0x{id | group.Mask:X2}; reference disassembly call sites"),
                    DriverObservation=new DriverObservationOptions
                    {
                        Required=true, ActiveAddresses=[0xE012,0xE020,0xE02E],
                        StateRanges=[new DriverMemoryRange { Address=0xE010, Length=43 }]
                    }
                };
                var result = DirectRomExtractor.Extract(new RomExtractionOptions
                { RomPath=temporaryRom, Profile=profile, CapturePsg=true, CaptureScc=false }, log);
                using var captured = result.Library;
                diagnostics.AddRange(result.Diagnostics);
                foreach (var sound in captured.Songs.Concat(captured.Clips))
                {
                    var vgm = captured.LoadVgm(sound);
                    if (sound.Music) merged.AddSong(sound.Id,sound.Name,vgm,sound.Loop,sound.LoopStart,sound.LoopSeconds,sound.OriginalId,sound.Tags);
                    else merged.AddClip(sound.Id,sound.Name,vgm,sound.OriginalId,sound.Tags);
                }
            }
            if (diagnostics.Count != 16 || diagnostics.Any(d => d.Silent || d.Peak <= 0 || d.ReachedCaptureLimit ||
                d.Termination is not ("driver-stopped" or "driver-cycle")) || merged.FindByOriginalId(11)?.Loop != true)
                throw new InvalidDataException("Native audio extraction did not satisfy the complete 16-sound contract.");
            var fall = NativeFallAudioExtractor.Append(rom,merged,log:log);
            merged.Manifest.Identity.Complete=true;
            var report = new AudioExtractionReport(sha,ProfileVersion,true,diagnostics.OrderBy(d=>d.Id).ToArray(),[],[2],
                Names.Keys.Append(1).ToDictionary(id=>id,id=>id | (id==5 ? 0x40 : id is 7 or 10 or 11 or 13 or 15 or 17 or 20 or 23 or 26 ? 0x80 : 0)),fall);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputFile))!);
            File.WriteAllText(outputFile + ".diagnostics.json",JsonSerializer.Serialize(report,new JsonSerializerOptions { WriteIndented=true }));
            merged.Save(outputFile);
            return report;
        }
        finally { File.Delete(temporaryRom); }
    }
}


