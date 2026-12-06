using System.Text.Json;

namespace KingsValley1.Extraction.Presentation;

/// <summary>VRAM bytes that changed on one native logic call, starting at <see cref="Address"/>.</summary>
public sealed record EndingSpan(int Address, byte[] Bytes);

/// <summary>One native logic call of the ending: the VRAM changes and the VDP registers after it.</summary>
public sealed record EndingFrame(EndingSpan[] Spans, byte[] Registers);

/// <summary>
/// Per-call extras of an ending whose program differs from the cartridge's: the first frame on which the native
/// timer advances, and the sounds started on each frame (remake sound ids).
/// </summary>
public sealed record EndingEvents(int TimerFrame, Dictionary<int, int[]> Sounds);

/// <summary>
/// The cartridge's native ending, captured from the user's ROM by the bootstrap: the VRAM when the ending
/// starts (the GOAL map) and the changes of each following native logic call. Playback applies one frame per
/// session step. <see cref="MusicFrame"/> is the call that starts the in-game music; <see cref="BonusFrame"/>
/// is the call that shows SPECIAL BONUS, adds a life and awards 10,000 points; −1 when the ending has no bonus
/// (the expanded disk). <see cref="Events"/> holds the disk's per-call timer and sounds.
/// </summary>
public sealed class EndingPresentation(byte[] start, byte[] registers, EndingFrame[] frames, int musicFrame, int bonusFrame)
{
    public const string VramName = "ending.vram.bin", RegistersName = "ending.registers.bin";
    public const string FramesName = "ending.frames.bin", AuditName = "ending-audit.json", EventsName = "ending-events.json";
    private const int VramSize = 16384;

    public byte[] Start => start;
    public byte[] Registers => registers;
    public IReadOnlyList<EndingFrame> Frames => frames;
    public int MusicFrame => musicFrame;
    public int BonusFrame => bonusFrame;
    public EndingEvents? Events { get; init; }

    /// <summary>Rebuilds the VRAM after <paramref name="frame"/> (−1 is the starting screen).</summary>
    public byte[] VramAt(int frame)
    {
        if (frame < -1 || frame >= frames.Length) throw new ArgumentOutOfRangeException(nameof(frame));
        byte[] vram = start.ToArray();
        for (int i = 0; i <= frame; i++) Apply(vram, frames[i]);
        return vram;
    }

    public static void Apply(byte[] vram, EndingFrame frame)
    {
        foreach (var span in frame.Spans) span.Bytes.CopyTo(vram, span.Address);
    }

    public void Save(string directory)
    {
        File.WriteAllBytes(Path.Combine(directory, VramName), start);
        File.WriteAllBytes(Path.Combine(directory, RegistersName), registers);
        using var writer = new BinaryWriter(File.Create(Path.Combine(directory, FramesName)));
        writer.Write(frames.Length); writer.Write(musicFrame); writer.Write(bonusFrame);
        foreach (var frame in frames)
        {
            writer.Write(frame.Registers, 0, 8);
            writer.Write((ushort)frame.Spans.Length);
            foreach (var span in frame.Spans) { writer.Write((ushort)span.Address); writer.Write((ushort)span.Bytes.Length); writer.Write(span.Bytes); }
        }
        if (Events != null) File.WriteAllText(Path.Combine(directory, EventsName), JsonSerializer.Serialize(Events));
    }

    public static bool Exists(string directory) =>
        new[] { VramName, RegistersName, FramesName, AuditName }.All(name => File.Exists(Path.Combine(directory, name)));

    public static EndingPresentation Load(string directory, string sourceSha1)
    {
        using (var audit = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, AuditName))))
        {
            var root = audit.RootElement;
            if (root.GetProperty("SourceSha1").GetString() != sourceSha1 || !root.GetProperty("Passed").GetBoolean())
                throw new InvalidDataException("The native ending capture belongs to another cartridge or did not pass.");
        }
        byte[] start = File.ReadAllBytes(Path.Combine(directory, VramName)), regs = File.ReadAllBytes(Path.Combine(directory, RegistersName));
        if (start.Length != VramSize || regs.Length != 8) throw new InvalidDataException("The native ending capture is incomplete.");
        using var reader = new BinaryReader(File.OpenRead(Path.Combine(directory, FramesName)));
        int count = reader.ReadInt32(), music = reader.ReadInt32(), bonus = reader.ReadInt32();
        if (count <= 0 || count > 4000 || music < 0 || music >= count || (bonus != -1 && (bonus <= music || bonus >= count))) throw new InvalidDataException("The native ending stream header is invalid.");
        var frames = new EndingFrame[count];
        for (int f = 0; f < count; f++)
        {
            byte[] frameRegs = reader.ReadBytes(8);
            var spans = new EndingSpan[reader.ReadUInt16()];
            for (int s = 0; s < spans.Length; s++)
            {
                int address = reader.ReadUInt16(), length = reader.ReadUInt16();
                if (length == 0 || address + length > VramSize) throw new InvalidDataException("The native ending stream writes outside VRAM.");
                spans[s] = new EndingSpan(address, reader.ReadBytes(length));
            }
            frames[f] = new EndingFrame(spans, frameRegs);
        }
        if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException("The native ending stream has trailing data.");
        EndingEvents? events = null;
        string eventsPath = Path.Combine(directory, EventsName);
        if (File.Exists(eventsPath))
        {
            events = JsonSerializer.Deserialize<EndingEvents>(File.ReadAllBytes(eventsPath)) ?? throw new InvalidDataException("The native ending events are empty.");
            if (events.TimerFrame < 0 || events.TimerFrame >= count || events.Sounds.Keys.Any(f => f < 0 || f >= count)) throw new InvalidDataException("The native ending events are out of range.");
        }
        return new EndingPresentation(start, regs, frames, music, bonus) { Events = events };
    }
}

/// <summary>Plays an <see cref="EndingPresentation"/> one native call per <see cref="Step"/>.</summary>
public sealed class EndingSequence(EndingPresentation data)
{
    private readonly byte[] _vram = data.Start.ToArray();
    private byte[] _registers = data.Registers;

    /// <summary>Native calls played so far.</summary>
    public int Calls { get; private set; }
    public bool Complete => Calls >= data.Frames.Count;
    public byte[] Vram => _vram;
    public byte[] Registers => _registers;
    public EndingPresentation Data => data;
    public bool MusicStarted => Calls == data.MusicFrame + 1;
    public bool BonusAwarded => Calls == data.BonusFrame + 1;
    /// <summary>
    /// The cartridge's timer stands still while the wipe draws the scene and Vick is placed (sub-states 0 and 1) and
    /// advances on every call from sub-state 2 on, two calls after the music starts. The disk records its own first frame.
    /// </summary>
    public bool TimerRunning => Calls >= (data.Events?.TimerFrame ?? data.MusicFrame + 2) + 1;
    /// <summary>The sounds the last played call started (only for endings captured with <see cref="EndingEvents"/>).</summary>
    public int[] Sounds => Calls > 0 && data.Events?.Sounds.TryGetValue(Calls - 1, out var ids) == true ? ids : [];

    public void Step()
    {
        if (Complete) return;
        var frame = data.Frames[Calls++];
        EndingPresentation.Apply(_vram, frame);
        _registers = frame.Registers;
    }

    /// <summary>Fast-forwards to <paramref name="calls"/> (used when restoring a save state).</summary>
    public void Seek(int calls)
    {
        if (calls < 0 || calls > data.Frames.Count) throw new ArgumentOutOfRangeException(nameof(calls));
        while (Calls < calls) Step();
    }
}
