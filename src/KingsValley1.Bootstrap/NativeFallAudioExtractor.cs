using System.Security.Cryptography;
using Wagenheimer.MsxAudio.Extraction;
using Wagenheimer.MsxAudio.Mixing;
using Wagenheimer.MsxAudio.Songs;
using Wagenheimer.MsxAudio.Vgm;

namespace KingsValley1.Bootstrap;

public sealed record NativeFallAudioReport(string RomSha1, string EntryId, int OriginalId,
    int StopCommand, int CapturedTicks, int CycleTicks, double LoopStartSeconds,
    double LoopSeconds, float Peak, bool RepeatedPsgEventsMatch, bool LandingStopsChannel,
    string Termination, string InitialState);

/// <summary>Captures the cartridge's RAM-generated falling stream without recreating its pitch algorithm.</summary>
public static class NativeFallAudioExtractor
{
    private static readonly HashSet<string> Supported = new(StringComparer.Ordinal)
    {
        "dda0d1bf4da8b159d08add8b7f4dc75da3e6e242", "bbbb29b2b4e627e874107faed8445843380b0414",
        "43dc3911b9a336bb7b17bdbe6e48464e01f2c425", "a4383f789482a9e868a9f136aa722129673c2a81"
    };

    /// <summary>
    /// Appends original ID 1 as a measured loop. Stop the clip when the actor lands (native command 2),
    /// dies, leaves gameplay, or another effect takes over. Cancellation leaves the library unchanged.
    /// </summary>
    public static NativeFallAudioReport Append(byte[] rom, MsxAudioLibrary library,
        CancellationToken cancellationToken = default, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(rom);
        ArgumentNullException.ThrowIfNull(library);
        cancellationToken.ThrowIfCancellationRequested();
        string sha = Convert.ToHexString(SHA1.HashData(rom)).ToLowerInvariant();
        if (!Supported.Contains(sha)) throw new InvalidDataException("No verified native falling-audio profile matches this cartridge.");
        if (library.Manifest.Identity?.RomSha1 is { } expected && !string.Equals(expected,sha,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The falling stream and audio library must use the same cartridge.");
        bool early = sha == "bbbb29b2b4e627e874107faed8445843380b0414";
        ushort setMusic = (ushort)(early ? 0x7A9E : 0x7AA9);
        ushort player = (ushort)(early ? 0x7B37 : 0x7B36);
        var machine = new MiniMsx(rom,RomMapper.Linear) { CapturePsg=true, CaptureScc=false, RefreshRate=60 };
        machine.TriggerSound(setMusic,32);
        for (int tick=0; tick<3; tick++) { machine.CallAddress(player); machine.Advance(); }
        foreach (ushort address in new ushort[] {0xE012,0xE020,0xE02E}) machine.Write(address,0);
        // The native setProtaCae path clears this flag before requesting sound 1.
        // The native player then copies and advances its own ROM seed; no frequency data is authored here.
        machine.Write(0xE03B,0);
        machine.ResetCapture(includeChipState:true);
        machine.TriggerSound(setMusic,1);
        var observer = new DriverStateObserver(new DriverObservationOptions
        {
            ActiveAddresses=[0xE012,0xE020,0xE02E],
            StateRanges=[new DriverMemoryRange { Address=0xE010, Length=47 }], Required=true
        });
        DriverLoop? loop=null;
        string initialState=string.Empty;
        int ticks=0;
        // Covers three occurrences of the observed native 8192-tick arithmetic cycle.
        // This is an extraction failure bound, never an invented audible cutoff.
        const int maximumTicks=20000;
        for (int tick=1; tick<=maximumTicks; tick++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            machine.CallAddress(player);
            machine.Advance();
            ticks=tick;
            if (tick==1) initialState=Convert.ToHexString(Enumerable.Range(0xE03B,4).Select(a=>machine.Memory((ushort)a)).ToArray());
            var state=observer.Observe(a=>machine.Memory((ushort)a),(long)tick*machine.SamplesPerFrame);
            if (state.Finished) throw new InvalidDataException("The native falling stream unexpectedly terminated before a verified cycle.");
            if (state.Loop is { } measured) { loop=measured; break; }
        }
        if (loop is not { } cycle) throw new InvalidDataException("The native falling stream did not repeat its complete state within the extraction bound.");
        var full=machine.BuildVgm("fall",ticks*machine.SamplesPerFrame);
        var first=Period(full,cycle.StartSample,cycle.DurationSamples);
        var second=Period(full,cycle.StartSample+cycle.DurationSamples,cycle.DurationSamples);
        if (first.Length==0 || !first.SequenceEqual(second))
            throw new InvalidDataException("Repeated falling-driver states did not produce identical native PSG event cycles.");
        long end=cycle.StartSample+cycle.DurationSamples;
        var vgm=VgmFile.FromEvents(full.Events.Where(e=>e.Sample<end),end,full.AyClock,"fall");
        vgm.SetLoop(cycle.StartSample/44100.0,cycle.DurationSamples/44100.0);
        cancellationToken.ThrowIfCancellationRequested();
        var pcm=MsxSoundRenderer.Render(vgm,new AudioProfile { Oversample=1 },8000);
        cancellationToken.ThrowIfCancellationRequested();
        if (pcm.Peak<=0 || !pcm.Samples.Any(s=>Math.Abs((int)s)>2))
            throw new InvalidDataException("The native falling stream produced no audible PSG output.");
        // Landing is a silent native stream, not a new sound asset. Verify that it releases channel 3.
        machine.TriggerSound(setMusic,2);
        machine.CallAddress(player);
        machine.Advance();
        bool landingStops=machine.Memory(0xE02E)==0;
        if (!landingStops) throw new InvalidDataException("Native landing command did not stop the falling channel.");
        cancellationToken.ThrowIfCancellationRequested();
        if (library.FindByOriginalId(1) is not null || library.Find("fall") is not null)
            throw new InvalidDataException("The audio library already contains a falling stream.");
        library.AddClip("fall","fall",vgm,1,"sfx","native-dynamic-ram","termination:driver-cycle",
            "stop:native-command-2","rom:setProtaCae/updateSfxCaer");
        var report=new NativeFallAudioReport(sha,"fall",1,2,ticks,
            checked((int)(cycle.DurationSamples/machine.SamplesPerFrame)),vgm.LoopStartSeconds,vgm.LoopSeconds,
            pcm.Peak,true,landingStops,"driver-cycle",initialState);
        log?.Invoke(FormattableString.Invariant($"AUDIO: fall, native cycle={report.CycleTicks} ticks, peak={report.Peak:F4}, landing stop verified"));
        return report;
    }

    private static (long Sample,byte Register,byte Value)[] Period(VgmFile vgm,long start,long length) =>
        vgm.Events.Where(e=>e.Sample>=start && e.Sample<start+length && e.Kind==VgmEventKind.Psg)
            .Select(e=>(e.Sample-start,e.P0,e.P1)).ToArray();
}
