using System.Text.Json;
using KingsValley1.Extraction.Disks;
using KingsValley1.Extraction.Presentation;

namespace KingsValley1.Bootstrap;

/// <summary>
/// Records the 1988 disk's own ending (game state 10, $C83F) from the user's disk. The disk program runs the GOAL
/// map of pyramid 60 until it enters state 10, then its per-frame routine ($81B6: timer, state dispatch and the
/// post-frame sprite and sound work) is called once per logic call until the game leaves for stage clear. Every
/// call is stored as the VRAM bytes it changed; the sound requests it makes are recorded through a RAM trampoline
/// on the sound routine ($8EB5), which leaves the routine itself unchanged.
/// </summary>
public static class ExpandedEndingExtractor
{
    private const ushort State = 0xD800, SubState = 0xD801, Timer = 0xD803, FrameRoutine = 0x81B6, SoundRoutine = 0x8EB5;
    private const ushort SoundLog = 0xDF00, SoundCount = 0xDFF0, Trampoline = 0xDF20;
    private const int EndingStatus = 10, StageClearStatus = 8, MaxFrames = 2000;
    private static readonly int[] SubStates = [0, 1, 2, 3, 4, 5, 6, 7];

    public static void Extract(ExpandedDisk disk, string output, Action<string>? log = null)
    {
        var profile = new ExpandedProfiles(disk).WorldMap;
        var machine = ExpandedDiskMachine.Create(disk);
        // The same native GOAL map run the map extractor audits: pyramid 60 towards pyramid 1.
        machine.Write(0xD854, 60); machine.Write(0xD855, 1); machine.Write(0xD856, 1); machine.Write(0xD857, 8);
        machine.CallRoutine(0xBBFC, maxInstructions: 500_000);
        machine.Write(0xD930, (byte)(profile.DestinationUpdateCall - 1)); machine.Write(State, 5);
        machine.CallRoutine(profile.TickRoutine, maxInstructions: 500_000);
        machine.CallRoutine(SoundRoutine, a: 0x20, maxInstructions: 500_000);
        machine.CallRoutine(0x8F4E, maxInstructions: 500_000);
        foreach (ushort address in new ushort[] { 0xD812, 0xD820, 0xD82E }) machine.Write(address, 0);
        machine.CallRoutine(SoundRoutine, a: 0x9C, maxInstructions: 500_000);
        machine.Write(0xD854, 60); machine.Write(0xD855, 1); machine.Write(0xD930, 0);
        machine.Write(0xD940, 0); machine.Write(State, 5); machine.Write(0xD80D, 0);
        for (int call = 1; machine.Memory(State) != EndingStatus; call++)
        {
            if (call > 1200) throw new InvalidDataException("The disk's GOAL map did not reach the ending state.");
            machine.CallRoutine(0x8F4E, maxInstructions: 500_000);
            machine.Write(Timer, unchecked((byte)call));
            machine.CallRoutine(profile.TickRoutine, maxInstructions: 500_000);
        }
        // di / push hl, then append A to the log at $DF01+ and continue the routine with push de.
        byte[] trampoline = [0xF3, 0xE5, 0x21, SoundCount & 255, SoundCount >> 8, 0x34, 0x6E, 0x26, SoundLog >> 8, 0x77, 0xD5, 0xC3, (SoundRoutine + 3) & 255, (SoundRoutine + 3) >> 8];
        for (int i = 0; i < trampoline.Length; i++) machine.Write((ushort)(Trampoline + i), trampoline[i]);
        machine.Write(SoundRoutine, 0xC3); machine.Write(SoundRoutine + 1, Trampoline & 255); machine.Write(SoundRoutine + 2, Trampoline >> 8);

        byte[] start = machine.Vram[..16384], registers = machine.VdpRegisters[..8], previous = start.ToArray();
        var frames = new List<EndingFrame>();
        var sounds = new Dictionary<int, int[]>();
        var subStates = new List<int>();
        var timers = new List<int>();
        int startTimer = machine.Memory(Timer), timerFrame = -1, musicFrame = -1;
        while (true)
        {
            if (frames.Count >= MaxFrames) throw new InvalidDataException("The disk's ending did not return to stage clear.");
            byte timer = machine.Memory(Timer);
            machine.Write(SoundCount, 0);
            machine.CallRoutine(FrameRoutine, maxInstructions: 3_000_000);
            if (machine.Pc != 1) throw new InvalidDataException($"The disk's ending call {frames.Count + 1} did not return.");
            if (machine.Memory(State) != EndingStatus)
            {
                if (machine.Memory(State) != StageClearStatus) throw new InvalidDataException($"The disk's ending left to state {machine.Memory(State)}, not stage clear.");
                break;
            }
            byte[] vram = machine.Vram[..16384];
            frames.Add(new EndingFrame(EndingCaptureExtractor.Diff(previous, vram), machine.VdpRegisters[..8]));
            previous = vram;
            subStates.Add(machine.Memory(SubState));
            timers.Add(machine.Memory(Timer));
            int count = machine.Memory(SoundCount);
            if (count > 0)
            {
                int[] ids = Enumerable.Range(1, count).Select(i => RemakeSound(machine.Memory((ushort)(SoundLog + i)))).ToArray();
                sounds[frames.Count - 1] = ids;
                if (musicFrame < 0 && ids.Contains(EndingMusic)) musicFrame = frames.Count - 1;
            }
            // The per-frame routine advances the timer first; sub-state 0 puts it back while the palace is drawn.
            if (timerFrame < 0 && machine.Memory(Timer) != timer) timerFrame = frames.Count - 1;
        }
        var order = subStates.Where((s, i) => i == 0 || s != subStates[i - 1]).ToArray();
        bool passed = order.SequenceEqual(SubStates) && musicFrame >= 0 && timerFrame > musicFrame
            && sounds.Values.SelectMany(v => v).All(id => Sounds.ContainsKey(id));
        if (!passed)
            throw new InvalidDataException($"Disk ending audit failed: substates {string.Join(",", order)}, music {musicFrame}, timer {timerFrame}, sounds {string.Join(",", sounds.Values.SelectMany(v => v).Distinct())}.");
        var ending = new EndingPresentation(start, registers, frames.ToArray(), musicFrame, -1) { Events = new EndingEvents(timerFrame, sounds) };
        if (!ending.VramAt(frames.Count - 1).AsSpan().SequenceEqual(previous)) throw new InvalidDataException("The disk ending stream does not rebuild the native final frame.");
        Directory.CreateDirectory(output);
        ending.Save(output);
        File.WriteAllText(Path.Combine(output, EndingPresentation.AuditName), JsonSerializer.Serialize(new
        {
            SourceSha1 = ExpandedDisk.Sha1, Passed = true, Frames = frames.Count, SubStatusOrder = order,
            SubStatusFirstFrames = order.Select(s => subStates.IndexOf(s)).ToArray(),
            MusicFrame = musicFrame, MusicId = EndingMusic, TimerFrame = timerFrame, StartTimer = startTimer, Timers = timers,
            SoundCalls = sounds.Count, SoundIds = sounds.Values.SelectMany(v => v).Distinct().Order().ToArray(),
            ChangedBytes = frames.Sum(f => f.Spans.Sum(s => s.Bytes.Length)),
            Evidence = "Disk GOAL map of pyramid 60, then the disk's per-frame routine $81B6 in state 10 ($C83F) inside MiniMsx until stage clear; one stored frame per native logic call."
        }, new JsonSerializerOptions { WriteIndented = true }));
        log?.Invoke($"Validated the disk's native ending: {frames.Count} calls, music on call {musicFrame + 1}.");
    }

    /// <summary>The disk's ending music (native $13 with the music flag).</summary>
    public const int EndingMusic = 19;

    /// <summary>The remake sound ids the disk ending uses, with the native command each one sends.</summary>
    public static readonly IReadOnlyDictionary<int, int> Sounds = new Dictionary<int, int> { [5] = 0x45, [EndingMusic] = 0x93, [22] = 0x16 };

    private static int RemakeSound(int command) =>
        Sounds.FirstOrDefault(pair => pair.Value == command) is { Value: not 0 } match ? match.Key
            : throw new InvalidDataException($"The disk's ending requested an unknown sound command {command:X2}.");
}
