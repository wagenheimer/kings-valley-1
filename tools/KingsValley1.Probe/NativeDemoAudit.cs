using System.Text.Json;
using KingsValley1.Bootstrap;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Presentation;
using Wagenheimer.MsxAudio.Extraction;

/// <summary>
/// Compares the managed attract demo with the original: the cartridge boots untouched, waits on its title and
/// plays its own demo (SetDemo, pyramid 5 through the right door, DemoKeyData). Each native gameplay call
/// (frames where the game timer advanced) is compared with one managed session step: Vick's position, room
/// and status, and the timer. The demo must end on the same call, with the same life state.
/// </summary>
internal static class NativeDemoAudit
{
    public static int Run(byte[] image, string output)
    {
        var profile = AttractDemoProfile.FromCartridge(image);
        var machine = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
        machine.Boot(200_000);
        int frame = 0, titleFrame = -1;
        for (; frame < 4000 && machine.Memory(0xE000) != 5; frame++)
        {
            machine.Frame(30_000);
            if (titleFrame < 0 && machine.Memory(0xE000) == 1) titleFrame = frame;
        }
        if (machine.Memory(0xE000) != 5 || machine.Memory(0xE054) != profile.Pyramid)
            throw new InvalidDataException("The native demo did not start gameplay in its pyramid.");
        int demoFrame = frame;
        var native = new List<(int X, int Y, int Status, int Room, int Timer)>();
        int lag = 0;
        while (machine.Memory(0xE000) == 5 && native.Count < 6000)
        {
            byte timer = machine.Memory(0xE003);
            machine.Frame(30_000);
            if (machine.Memory(0xE000) == 5 && machine.Memory(0xE003) == timer) { lag++; continue; }
            native.Add((machine.Memory(0xE139), machine.Memory(0xE137), machine.Memory(0xE134), machine.Memory(0xE13A), machine.Memory(0xE003)));
        }
        // SumaPuntos adds nothing while controlPlayer bit 6 is clear: the demo never scores.
        int nativeScore = machine.Memory(0xE049) | machine.Memory(0xE04A) << 8 | machine.Memory(0xE04B) << 16;
        int nativeEndState = machine.Memory(0xE000), deathFrames = 0;
        while (machine.Memory(0xE000) == 6 && deathFrames < 600) { machine.Frame(30_000); deathFrames++; }
        int afterDeath = machine.Memory(0xE000);

        string rooms = Path.Combine(output, "Rooms");
        RoomCaptureExtractor.Extract(image, rooms);
        var session = new RoomViewerSession(image, rooms);
        session.StartAttractDemo(profile);
        int transit = 0;
        while (session.DoorTransitionActive && transit < 1000) { session.StepPlayer(0); transit++; }
        int startTimer = session.WorldTick;
        int differences = 0, finishedAt = -1;
        var samples = new List<object>();
        for (int call = 0; call < native.Count; call++)
        {
            session.StepPlayer(0);
            var n = native[call]; var p = session.Player!;
            bool equal = (p.X & 255) == n.X && p.Y == n.Y && p.Status == n.Status && p.X / 256 == n.Room && session.WorldTick == n.Timer;
            if (!equal) { differences++; if (samples.Count < 10) samples.Add(new { Call = call + 1, Native = n, Managed = new { X = p.X & 255, p.Y, p.Status, Room = p.X / 256, Timer = session.WorldTick } }); }
        }
        var endLife = session.LifeState;
        int managedScore = session.Score, managedGems = session.GemsCollected;
        for (int call = 0; call < 600 && !session.DemoFinished; call++) { session.StepPlayer(0); if (session.DemoFinished) finishedAt = call + 1; }
        bool passed = differences == 0 && nativeEndState == 6 && afterDeath == 0 && session.DemoFinished
            && endLife == PlayerLifeState.WaitingForDeathMusic && finishedAt == deathFrames && startTimer == native[0].Timer - 1
            && nativeScore == 0 && managedScore == 0;
        File.WriteAllText(Path.Combine(output, "attract-demo-audit.json"), JsonSerializer.Serialize(new
        {
            Passed = passed, session.SourceSha1, profile.Pyramid, profile.EntryDirection, profile.InitialHold,
            RecordedKeys = profile.Keys.Length / 2, TitleFrame = titleFrame, DemoGameplayFrame = demoFrame,
            TitleToDemoFrames = demoFrame - titleFrame, NativeGameplayCalls = native.Count, LagFrames = lag,
            NativeEndState = nativeEndState, NativeDeathFrames = deathFrames, NativeStateAfterDeath = afterDeath,
            ManagedTransitSteps = transit, ManagedStartTimer = startTimer, ManagedEndLife = endLife.ToString(),
            ManagedFinishedAfterDeathSteps = finishedAt, NativeScore = nativeScore, ManagedScore = managedScore,
            ManagedGemsCollected = managedGems, Differences = differences, Samples = samples
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Native attract demo: {native.Count} calls, {differences} differences, ends {endLife}.");
        return passed ? 0 : 1;
    }
}
