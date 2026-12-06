using System.Text.Json;

namespace KingsValley1.Extraction.Presentation;

/// <summary>
/// A stretch of native screen output captured from the user's ROM: the VRAM before it starts and the VRAM
/// changes of every following emulated frame. The cartridge's title presentation uses two of them: the boot
/// introduction (KONAMI logo to title) and the start of a game (PLAY START to the end of the wipe).
/// <see cref="Marker"/> is one frame index that the stream's audit names (for the start stream, the first wipe frame).
/// <see cref="StartTimer"/> and <see cref="EndTimer"/> are the native game timer (<c>E003</c>) before the first frame and
/// after the last one: the pace of the entry stairs depends on it.
/// </summary>
public sealed class NativeFrameStream(byte[] start, byte[] registers, EndingFrame[] frames, int marker, int startTimer, int endTimer)
{
    private const int VramSize = 16384, MaxFrames = 4000;

    public byte[] Start => start;
    public byte[] Registers => registers;
    public IReadOnlyList<EndingFrame> Frames => frames;
    public int Marker => marker;
    public int StartTimer => startTimer;
    public int EndTimer => endTimer;

    /// <summary>Rebuilds the VRAM after <paramref name="frame"/> (−1 is the starting screen).</summary>
    public byte[] VramAt(int frame)
    {
        if (frame < -1 || frame >= frames.Length) throw new ArgumentOutOfRangeException(nameof(frame));
        byte[] vram = start.ToArray();
        for (int i = 0; i <= frame; i++) EndingPresentation.Apply(vram, frames[i]);
        return vram;
    }

    /// <summary>The VDP registers in force after <paramref name="frame"/> (−1 is the starting screen).</summary>
    public byte[] RegistersAt(int frame) => frame < 0 ? registers : frames[frame].Registers;

    public static string AuditName(string stem) => stem + "-audit.json";

    public void Save(string directory, string stem)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, stem + ".vram.bin"), start);
        File.WriteAllBytes(Path.Combine(directory, stem + ".registers.bin"), registers);
        using var writer = new BinaryWriter(File.Create(Path.Combine(directory, stem + ".frames.bin")));
        writer.Write(frames.Length); writer.Write(marker); writer.Write((byte)startTimer); writer.Write((byte)endTimer);
        foreach (var frame in frames)
        {
            writer.Write(frame.Registers, 0, 8);
            writer.Write((ushort)frame.Spans.Length);
            foreach (var span in frame.Spans) { writer.Write((ushort)span.Address); writer.Write((ushort)span.Bytes.Length); writer.Write(span.Bytes); }
        }
    }

    public static bool Exists(string directory, string stem) =>
        new[] { ".vram.bin", ".registers.bin", ".frames.bin", "-audit.json" }.All(suffix => File.Exists(Path.Combine(directory, stem + suffix)));

    public static NativeFrameStream Load(string directory, string stem, string sourceSha1)
    {
        using (var audit = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, AuditName(stem)))))
        {
            var root = audit.RootElement;
            if (root.GetProperty("SourceSha1").GetString() != sourceSha1 || !root.GetProperty("Passed").GetBoolean())
                throw new InvalidDataException($"The native {stem} capture belongs to another cartridge or did not pass.");
        }
        byte[] start = File.ReadAllBytes(Path.Combine(directory, stem + ".vram.bin")), regs = File.ReadAllBytes(Path.Combine(directory, stem + ".registers.bin"));
        if (start.Length != VramSize || regs.Length != 8) throw new InvalidDataException($"The native {stem} capture is incomplete.");
        using var reader = new BinaryReader(File.OpenRead(Path.Combine(directory, stem + ".frames.bin")));
        int count = reader.ReadInt32(), marker = reader.ReadInt32(), startTimer = reader.ReadByte(), endTimer = reader.ReadByte();
        if (count <= 0 || count > MaxFrames || marker < 0 || marker >= count) throw new InvalidDataException($"The native {stem} stream header is invalid.");
        var frames = new EndingFrame[count];
        for (int f = 0; f < count; f++)
        {
            byte[] frameRegs = reader.ReadBytes(8);
            var spans = new EndingSpan[reader.ReadUInt16()];
            for (int s = 0; s < spans.Length; s++)
            {
                int address = reader.ReadUInt16(), length = reader.ReadUInt16();
                if (length == 0 || address + length > VramSize) throw new InvalidDataException($"The native {stem} stream writes outside VRAM.");
                spans[s] = new EndingSpan(address, reader.ReadBytes(length));
            }
            frames[f] = new EndingFrame(spans, frameRegs);
        }
        if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException($"The native {stem} stream has trailing data.");
        return new NativeFrameStream(start, regs, frames, marker, startTimer, endTimer);
    }
}
