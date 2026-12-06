using System.Security.Cryptography;
using System.Text.Json;
using KingsValley1.Extraction.Presentation;
using Wagenheimer.MsxAudio.Extraction;

namespace KingsValley1.Bootstrap;

/// <summary>
/// Records the cartridge's native title presentation from the user's ROM, one emulated frame at a time:
/// <list type="bullet">
/// <item><c>title-intro</c>: game state 0 from boot. The KONAMI logo rises, SOFTWARE appears under it, the screen
/// waits and clears, and the title is drawn piece by piece until the menu (state 1).</item>
/// <item><c>title-start</c>: a key on the menu. State 3 starts the music and blinks PLAY START, then state 4's
/// <c>InitStage</c> wipes the screen. The stream ends before the pyramid is drawn; its marker is the first wipe frame.</item>
/// <item><c>title-demo</c>: the idle menu. After its wait, state 2 (<c>SetDemo</c>) starts the demo and state 4 wipes
/// the plain title. The stream starts on the menu and ends before the pyramid is drawn; its marker is the first wipe frame.</item>
/// </list>
/// </summary>
public static class TitleCaptureExtractor
{
    public const string IntroStem = "title-intro", StartStem = "title-start", DemoStem = "title-demo";
    private const ushort GameStatus = 0xE000, SubStatus = 0xE001;
    private const int MaxFrames = 2000, MenuSettleFrames = 30;

    public static void Extract(byte[] rom, string outputDirectory, Action<string>? log = null)
    {
        string sha1 = Convert.ToHexString(SHA1.HashData(rom)).ToLowerInvariant();
        var native = new MiniMsx(rom) { CapturePsg = false, CaptureScc = false };
        native.Boot(200_000);
        if (native.Memory(GameStatus) != 0) throw new InvalidDataException("The cartridge did not boot into its KONAMI logo state.");

        var intro = Record(native, () => native.Memory(GameStatus) == 1, stopBefore: false);
        int[] introOrder = Order(intro.States);
        if (!introOrder.SequenceEqual(new[] { 0, 1, 2, 3, 10 }))
            throw new InvalidDataException("Native title intro audit failed: states " + string.Join(",", introOrder));
        var introStream = new NativeFrameStream(intro.Start, intro.Registers, intro.Frames, intro.States.IndexOf(3), intro.StartTimer, intro.EndTimer);
        Check(introStream, intro.Final, IntroStem);

        for (int frame = 0; frame < MenuSettleFrames; frame++) native.Frame(30_000);
        if (native.Memory(GameStatus) != 1) throw new InvalidDataException("The native menu did not stay on the title.");
        // Native WaitMainMenu reads the keys every call: hold space until the game leaves the menu.
        native.PressKey(8, 0, true);
        var start = Record(native, () => native.Memory(GameStatus) == 4 && native.Memory(SubStatus) == 1, stopBefore: true,
            onFrame: () => { if (native.Memory(GameStatus) != 1) native.ReleaseAllKeys(); });
        native.ReleaseAllKeys();
        int[] startOrder = Order(start.States);
        int wipe = start.States.FindIndex(s => s == 40);
        if (!startOrder.SequenceEqual(new[] { 30, 31, 40 }) || wipe <= 0)
            throw new InvalidDataException("Native title start audit failed: states " + string.Join(",", startOrder));
        var startStream = new NativeFrameStream(start.Start, start.Registers, start.Frames, wipe, start.StartTimer, start.EndTimer);
        Check(startStream, start.Final, StartStem);

        // A second boot left alone: the menu times out into the demo.
        native = new MiniMsx(rom) { CapturePsg = false, CaptureScc = false };
        native.Boot(200_000);
        for (int frame = 0; frame < MaxFrames && native.Memory(GameStatus) != 1; frame++) native.Frame(30_000);
        if (native.Memory(GameStatus) != 1) throw new InvalidDataException("The native menu was not reached for the demo capture.");
        var demo = Record(native, () => native.Memory(GameStatus) == 4 && native.Memory(SubStatus) == 1, stopBefore: true);
        int[] demoOrder = Order(demo.States);
        int demoWipe = demo.States.FindIndex(s => s == 40);
        if (!demoOrder.SequenceEqual(new[] { 10, 20, 40 }) || demoWipe <= 0)
            throw new InvalidDataException("Native title demo audit failed: states " + string.Join(",", demoOrder));
        var demoStream = new NativeFrameStream(demo.Start, demo.Registers, demo.Frames, demoWipe, demo.StartTimer, demo.EndTimer);
        Check(demoStream, demo.Final, DemoStem);

        introStream.Save(outputDirectory, IntroStem);
        startStream.Save(outputDirectory, StartStem);
        demoStream.Save(outputDirectory, DemoStem);
        WriteAudit(outputDirectory, DemoStem, sha1, demo, demoOrder, "Idle menu to the end of the wipe: the menu wait (state 1), SetDemo (state 2) and InitStage's wipe of the title (state 4, sub-state 0).");
        WriteAudit(outputDirectory, IntroStem, sha1, intro, introOrder, "Boot to menu: KONAMI logo, SOFTWARE, wait, clear and title drawing (state 0, sub-states 0..3).");
        WriteAudit(outputDirectory, StartStem, sha1, start, startOrder, "Menu key to the end of the wipe: start music, PLAY START blinking (state 3) and InitStage's wipe (state 4, sub-state 0).");
        log?.Invoke($"Validated native title presentation: intro {intro.Frames.Length} frames, start {start.Frames.Length} frames, demo {demo.Frames.Length} frames.");
    }

    private sealed record Recording(byte[] Start, byte[] Registers, EndingFrame[] Frames, List<int> States, byte[] Final, int StartTimer, int EndTimer);

    /// <summary>Records frames until <paramref name="done"/> holds; with <paramref name="stopBefore"/> that frame is left out.</summary>
    private static Recording Record(MiniMsx native, Func<bool> done, bool stopBefore, Action? onFrame = null)
    {
        byte[] start = native.Vram[..16384], registers = native.VdpRegisters[..8], previous = start.ToArray();
        int startTimer = native.Memory(0xE003), endTimer = startTimer;
        var frames = new List<EndingFrame>();
        var states = new List<int>();
        while (true)
        {
            if (frames.Count >= MaxFrames) throw new InvalidDataException("The native title presentation did not reach its end state.");
            native.Frame(30_000);
            onFrame?.Invoke();
            bool finished = done();
            if (finished && stopBefore) break;
            byte[] vram = native.Vram[..16384];
            frames.Add(new EndingFrame(EndingCaptureExtractor.Diff(previous, vram), native.VdpRegisters[..8]));
            states.Add(native.Memory(GameStatus) * 10 + native.Memory(SubStatus));
            endTimer = native.Memory(0xE003);
            previous = vram;
            if (finished) break;
        }
        return new Recording(start, registers, frames.ToArray(), states, previous, startTimer, endTimer);
    }

    private static int[] Order(List<int> states) => states.Where((s, i) => i == 0 || s != states[i - 1]).ToArray();

    private static void Check(NativeFrameStream stream, byte[] final, string stem)
    {
        if (!stream.VramAt(stream.Frames.Count - 1).AsSpan().SequenceEqual(final))
            throw new InvalidDataException($"The {stem} stream does not rebuild the native final frame.");
    }

    private static void WriteAudit(string directory, string stem, string sha1, Recording recording, int[] order, string evidence)
    {
        File.WriteAllText(Path.Combine(directory, NativeFrameStream.AuditName(stem)), JsonSerializer.Serialize(new
        {
            SourceSha1 = sha1, Passed = true, Frames = recording.Frames.Length, States = order, recording.StartTimer, recording.EndTimer,
            StateFirstFrames = order.Select(s => recording.States.IndexOf(s)).ToArray(),
            ChangedBytes = recording.Frames.Sum(f => f.Spans.Sum(s => s.Bytes.Length)),
            StartSha256 = Convert.ToHexString(SHA256.HashData(recording.Start)).ToLowerInvariant(),
            FinalSha256 = Convert.ToHexString(SHA256.HashData(recording.Final)).ToLowerInvariant(),
            Evidence = "Native cartridge inside MiniMsx, one stored frame per emulated frame. " + evidence
        }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
