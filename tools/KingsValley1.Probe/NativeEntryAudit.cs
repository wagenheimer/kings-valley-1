using System.Reflection;
using System.Text.Json;
using KingsValley1.Bootstrap;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Presentation;
using Wagenheimer.MsxAudio.Extraction;

/// <summary>
/// Compares the entry replayed after a lost life with the original. The cartridge boots to the living
/// first-stage gate and Vick dies (flagVivo cleared). After the death music and the column wipe, native
/// InitStage redraws the pyramid and StartGame (state 4) walks Vick down the entry stairs again. From the call
/// that ends the wipe until 32 calls into play, each native logic call is compared with one managed step:
/// Vick's X, Y and room, whether play has resumed, and the timer.
/// </summary>
internal static class NativeEntryAudit
{
    private const int AfterCalls = 32;

    public static int Run(byte[] image, string output)
    {
        // Once with the death of a mummy contact, once with the player's own F2 key (native suicide check).
        int contact = Run(image, output, suicide: false);
        int suicide = Run(image, Path.Combine(output, "F2"), suicide: true);
        int loop = RunLoop(image, Path.Combine(output, "Loop"));
        int fresh = RunNewGame(image, Path.Combine(output, "NewGame"));
        return contact | suicide | loop | fresh;
    }

    /// <summary>
    /// A new game from the title menu: native state 3 (PLAY START), then StartGame's InitStage and entry. From the
    /// first call of the door wait (sub-state 1), each native logic call is compared with one managed step after
    /// <see cref="RoomViewerSession.StartPlayerLab"/> given the native timer at the end of the wipe: Vick's position,
    /// whether play has resumed, and the timer.
    /// </summary>
    private static int RunNewGame(byte[] image, string output)
    {
        Directory.CreateDirectory(output);
        var native = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
        native.Boot(200_000);
        var nativeCalls = new List<(int State, int Sub, int X, int Y, int Room, int Timer)>();
        bool started = false; int entryTimer = 0;
        for (int frame = 0; frame < 4000; frame++)
        {
            native.PressKey(8, 0, frame >= 420 && frame < 480);
            byte timer = native.Memory(0xE003);
            native.Frame(30_000);
            if (!started && native.Memory(0xE000) == 4 && native.Memory(0xE001) == 1) { started = true; entryTimer = native.Memory(0xE003); }
            if (!started || native.Memory(0xE003) == timer) continue;
            nativeCalls.Add((native.Memory(0xE000), native.Memory(0xE001), native.Memory(0xE139), native.Memory(0xE137), native.Memory(0xE13A), native.Memory(0xE003)));
            if (nativeCalls.Count(c => c.State == 5) >= AfterCalls) break;
        }
        native.ReleaseAllKeys();
        int nativeEntryCalls = nativeCalls.FindIndex(c => c.State == 5);
        if (!started || nativeEntryCalls < 0) { Console.Error.WriteLine("The native new game did not reach play."); return 1; }
        string rooms = Path.Combine(output, "Rooms");
        RoomCaptureExtractor.Extract(image, rooms);
        var session = new RoomViewerSession(image, rooms);
        session.StartPlayerLab(0, enterThroughDoor: true, entryTimer: entryTimer);
        var differences = new List<string>();
        int managedEntryCalls = -1;
        for (int call = 0; call < nativeCalls.Count; call++)
        {
            if (call > 0) session.StepPlayer(0);
            var n = nativeCalls[call];
            var p = session.Player!;
            bool playing = !session.DoorTransitionActive;
            if (playing && managedEntryCalls < 0) managedEntryCalls = call;
            if ((n.State == 5) != playing) differences.Add($"call {call}: native state {n.State}.{n.Sub}, managed {(playing ? "playing" : "entering")}");
            if ((p.X & 255) != n.X || p.Y != n.Y || p.X / 256 != n.Room)
                differences.Add($"call {call}: native {n.Room}:{n.X:X2},{n.Y}, managed {p.X / 256}:{p.X & 255:X2},{p.Y}");
            if (n.Timer != session.WorldTick) differences.Add($"call {call}: timer {n.Timer:X2} vs {session.WorldTick:X2}");
        }
        bool passed = differences.Count == 0 && managedEntryCalls == nativeEntryCalls;
        File.WriteAllText(Path.Combine(output, "new-game-entry-audit.json"), JsonSerializer.Serialize(new
        {
            Passed = passed, session.SourceSha1, NativeEntryCalls = nativeEntryCalls, ManagedEntryCalls = managedEntryCalls,
            ComparedCalls = nativeCalls.Count, Differences = differences.Take(20).ToArray(), DifferenceCount = differences.Count,
            Evidence = "Native title menu, PLAY START and StartGame entry inside MiniMsx; one managed step per native logic call from the door wait."
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Native new-game entry: {nativeEntryCalls} calls native, {managedEntryCalls} managed, {differences.Count} differences.");
        return passed ? 0 : 1;
    }

    /// <summary>
    /// The second loop: native GOAL map, ending (state 10), stage clear and InitStage into pyramid 1 through the door
    /// pyramid 15's exit names. The managed session plays the stored ending from the same timer, then both are
    /// compared call by call from the end of the wipe, with the absolute timer, until 32 calls into play.
    /// </summary>
    private static int RunLoop(byte[] image, string output)
    {
        Directory.CreateDirectory(output);
        string rooms = Path.Combine(output, "Rooms"), presentation = Path.Combine(output, "Presentation");
        RoomCaptureExtractor.Extract(image, rooms);
        EndingCaptureExtractor.Extract(image, presentation);
        var session = new RoomViewerSession(image, rooms);
        session.StartPlayerLab(14, enterThroughDoor: true);
        var exit = session.Exits.Select(e => e.Door).Single(d => d.DestinationPyramid == 1);

        var native = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
        native.Boot(200_000);
        for (int frame = 0; frame <= 900; frame++) { native.PressKey(8, 0, frame >= 420 && frame < 480); native.Frame(30_000); }
        native.ReleaseAllKeys();
        native.Write(0xE054, 15); native.Write(0xE055, 1);
        native.Write(0xE056, (byte)exit.Direction!.Value); native.Write(0xE057, 8);
        native.Write(0xE000, 8); native.Write(0xE001, 0);
        int guard = 0;
        while (native.Memory(0xE000) != 10 && guard++ < 4000) native.Frame(30_000);
        int endingTimer = native.Memory(0xE003), livesBefore = native.Memory(0xE050);
        var nativeCalls = new List<(int State, int Sub, int X, int Y, int Room, int Timer)>();
        bool started = false; int livesAtEntry = -1;
        while (guard++ < 8000)
        {
            byte timer = native.Memory(0xE003);
            native.Frame(30_000);
            if (!started && native.Memory(0xE000) == 4 && native.Memory(0xE001) == 1) { started = true; livesAtEntry = native.Memory(0xE050); }
            if (!started || native.Memory(0xE003) == timer) continue;
            nativeCalls.Add((native.Memory(0xE000), native.Memory(0xE001), native.Memory(0xE139), native.Memory(0xE137), native.Memory(0xE13A), native.Memory(0xE003)));
            if (nativeCalls.Count(c => c.State == 5) >= AfterCalls) break;
        }
        int nativeEntryCalls = nativeCalls.FindIndex(c => c.State == 5);
        if (!started || nativeEntryCalls < 0) { Console.Error.WriteLine("The native second loop did not return to play."); return 1; }

        // The managed GOAL map ends where native state 10 begins: start the stored ending from the same timer.
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var data = EndingPresentation.Load(presentation, session.SourceSha1);
        typeof(RoomViewerSession).GetField("_ending", flags)!.SetValue(session, new EndingSequence(data));
        typeof(RoomViewerSession).GetField("_worldTick", flags)!.SetValue(session, endingTimer);
        int reservesBefore = session.Reserves, wipes = 0;
        while (guard++ < 12000)
        {
            var state = session.LifeState;
            session.StepPlayer(0);
            if (session.LifeState == PlayerLifeState.Wiping) wipes++;
            if (state == PlayerLifeState.Wiping && session.LifeState == PlayerLifeState.Alive) break;
        }
        var differences = new List<string>();
        var trace = new List<string>();
        int managedEntryCalls = -1;
        for (int call = 0; call < nativeCalls.Count; call++)
        {
            if (call > 0) session.StepPlayer(0);
            var n = nativeCalls[call];
            var p = session.Player!;
            bool playing = !session.DoorTransitionActive;
            if (call < 4 || call > nativeEntryCalls - 3 && call < nativeEntryCalls + 3)
                trace.Add($"{call}: N {n.State}.{n.Sub} {n.X:X2},{n.Y} t{n.Timer:X2} | M {p.X & 255:X2},{p.Y} t{session.WorldTick:X2} {(playing ? "play" : "door")}");
            if (playing && managedEntryCalls < 0) managedEntryCalls = call;
            if ((n.State == 5) != playing) differences.Add($"call {call}: native state {n.State}.{n.Sub}, managed {(playing ? "playing" : "entering")}");
            if ((p.X & 255) != n.X || p.Y != n.Y || p.X / 256 != n.Room)
                differences.Add($"call {call}: native {n.Room}:{n.X:X2},{n.Y}, managed {p.X / 256}:{p.X & 255:X2},{p.Y}");
            if (n.Timer != session.WorldTick) differences.Add($"call {call}: timer {n.Timer:X2} vs {session.WorldTick:X2}");
        }
        // Native lives (Vidas) count the life in play; the managed reserves do not.
        int nativeLivesDelta = livesAtEntry - livesBefore, managedLivesDelta = session.Reserves - reservesBefore;
        if (nativeLivesDelta != managedLivesDelta) differences.Add($"lives +{nativeLivesDelta} native, +{managedLivesDelta} managed");
        if (session.Pyramid != 0 || session.Loop != 1) differences.Add($"managed pyramid {session.Pyramid + 1}, loop {session.Loop}");
        bool passed = differences.Count == 0 && managedEntryCalls == nativeEntryCalls;
        File.WriteAllText(Path.Combine(output, "loop-entry-audit.json"), JsonSerializer.Serialize(new
        {
            Passed = passed, session.SourceSha1, EntryDirection = exit.Direction, EndingTimer = endingTimer, NativeEntryCalls = nativeEntryCalls,
            ManagedEntryCalls = managedEntryCalls, ManagedWipeSteps = wipes, NativeLivesDelta = nativeLivesDelta, ManagedLivesDelta = managedLivesDelta,
            ComparedCalls = nativeCalls.Count, Differences = differences.Take(20).ToArray(), Trace = trace, DifferenceCount = differences.Count,
            Evidence = "Native GOAL map, ending, stage clear and StartGame entry inside MiniMsx; the managed session plays the stored ending and its own wipe and entry."
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Native second-loop entry: {nativeEntryCalls} calls native, {managedEntryCalls} managed, lives +{nativeLivesDelta}/+{managedLivesDelta}, {differences.Count} differences.");
        return passed ? 0 : 1;
    }

    private static int Run(byte[] image, string output, bool suicide)
    {
        Directory.CreateDirectory(output);
        var native = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
        native.Boot(200_000);
        bool ready = false;
        for (int frame = 0; frame < 2400 && !ready; frame++)
        {
            native.PressKey(8, 0, frame >= 420 && frame < 480);
            native.Frame(30_000);
            ready = native.Memory(0xE000) == 5 && native.Memory(0xE053) == 1 && native.Memory(0xE132) == 0 && (native.Memory(0xE002) & 0x40) != 0;
        }
        native.ReleaseAllKeys();
        if (!ready) { Console.Error.WriteLine("The native first-stage gate was not reached."); return 1; }
        int gateX = native.Memory(0xE139), gateY = native.Memory(0xE137), gateRoom = native.Memory(0xE13A);
        bool nativeSuicide = false;
        if (suicide)
        {
            // F2 is row 6, bit 6 of the keyboard matrix; tickGame reads it at the end of the play call.
            byte before = native.Memory(0xE003);
            native.PressKey(6, 6, true);
            for (int frame = 0; frame < 8 && native.Memory(0xE003) == before; frame++) native.Frame(200_000);
            native.ReleaseAllKeys();
            nativeSuicide = native.Memory(0xE053) == 0 && native.Memory(0xE003) == ((before + 1) & 255);
        }
        else
        {
            // What the contact routine does (see NativeDeathAudit): death state, silence, then the death music.
            bool revised = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(image)) != "BBBB29B2B4E627E874107FAED8445843380B0414";
            native.Write(0xE000, 6); native.Write(0xE001, 0); native.Write(0xE053, 0);
            for (int address = 0xE010; address < 0xE03A; address++) native.Write((ushort)address, 0);
            native.CallRoutine(revised ? (ushort)0x7AA9 : (ushort)0x7A9E, a: 29, maxInstructions: 100_000);
        }
        // Run until the wipe ends: InitStage sets substatus 1 after redrawing the pyramid.
        var nativeCalls = new List<(int State, int Sub, int X, int Y, int Room, int Timer)>();
        int guard = 0;
        bool started = false;
        var path = new List<string>();
        while (guard++ < 6000)
        {
            byte timer = native.Memory(0xE003);
            native.Frame(200_000);
            string st = $"{native.Memory(0xE000)}.{native.Memory(0xE001)}";
            if (path.Count == 0 || path[^1] != st) path.Add(st);
            if (native.Memory(0xE003) == timer) continue;
            if (!started) { started = native.Memory(0xE000) == 4 && native.Memory(0xE001) == 1; if (!started) continue; }
            nativeCalls.Add((native.Memory(0xE000), native.Memory(0xE001), native.Memory(0xE139), native.Memory(0xE137), native.Memory(0xE13A), native.Memory(0xE003)));
            if (nativeCalls.Count(c => c.State == 5) >= AfterCalls) break;
        }
        int nativeEntryCalls = nativeCalls.FindIndex(c => c.State == 5);
        if (!started || nativeEntryCalls < 0) { Console.Error.WriteLine("The native retry entry did not return to play: " + string.Join(" ", path.Take(40))); return 1; }

        string rooms = Path.Combine(output, "Rooms");
        RoomCaptureExtractor.Extract(image, rooms);
        var session = new RoomViewerSession(image, rooms);
        session.StartPlayerLab(0, enterThroughDoor: true);
        int transit = 0;
        while (session.DoorTransitionActive && transit++ < 2000) session.StepPlayer(0);
        var p0 = session.Player!;
        bool startPose = (p0.X & 255) == gateX && p0.Y == gateY && p0.X / 256 == gateRoom;
        bool managedSuicide = false;
        if (suicide)
        {
            session.StepPlayer(RoomViewerSession.SuicideKey);
            managedSuicide = session.LifeState != PlayerLifeState.Alive && session.DrainSounds().Contains(29);
        }
        else
        {
            var life = (PlayerLifeCycle)typeof(RoomViewerSession).GetField("_life", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(session)!;
            life.TryDie();
        }
        int restartGuard = 0;
        while (restartGuard++ < 2000)
        {
            var state = session.LifeState;
            session.StepPlayer(0);
            if (state == PlayerLifeState.Wiping && session.LifeState == PlayerLifeState.Alive) break;
        }
        var differences = new List<string>();
        var trace = new List<string>();
        int managedEntryCalls = -1;
        int nativeBase = nativeCalls[0].Timer, managedBase = session.WorldTick;
        for (int call = 0; call < nativeCalls.Count; call++)
        {
            if (call > 0) session.StepPlayer(0);
            var n = nativeCalls[call];
            var p = session.Player!;
            bool playing = !session.DoorTransitionActive;
            if (call < 60 || call > nativeEntryCalls - 8 && call < nativeEntryCalls + 4)
                trace.Add($"{call}: N {n.State}.{n.Sub} {n.X:X2},{n.Y} t{n.Timer:X2} | M {p.X & 255:X2},{p.Y} t{session.WorldTick:X2} {(playing ? "play" : "door")}");
            if (playing && managedEntryCalls < 0) managedEntryCalls = call;
            if ((n.State == 5) != playing) differences.Add($"call {call}: native state {n.State}.{n.Sub}, managed {(playing ? "playing" : "entering")}");
            // While the door covers him the original keeps Vick at the stair positions; compare them throughout.
            if ((p.X & 255) != n.X || p.Y != n.Y || p.X / 256 != n.Room)
                differences.Add($"call {call}: native {n.Room}:{n.X:X2},{n.Y} state {n.State}.{n.Sub}, managed {p.X / 256}:{p.X & 255:X2},{p.Y}");
            if (((n.Timer - nativeBase) & 255) != ((session.WorldTick - managedBase) & 255))
                differences.Add($"call {call}: timer +{(n.Timer - nativeBase) & 255} vs +{(session.WorldTick - managedBase) & 255}");
        }
        if (suicide && (!nativeSuicide || !managedSuicide)) differences.Add($"F2 did not end the life in one call: native {nativeSuicide}, managed {managedSuicide}");
        bool passed = startPose && differences.Count == 0 && managedEntryCalls == nativeEntryCalls;
        File.WriteAllText(Path.Combine(output, "entry-audit.json"), JsonSerializer.Serialize(new
        {
            Passed = passed, Death = suicide ? "F2" : "contact", session.SourceSha1, StartPoseMatches = startPose, NativeEntryCalls = nativeEntryCalls,
            ManagedEntryCalls = managedEntryCalls, ComparedCalls = nativeCalls.Count,
            NativeSubstates = nativeCalls.Select(c => c.State * 10 + c.Sub).Where((s, i) => i == 0 || s != nativeCalls[i - 1].State * 10 + nativeCalls[i - 1].Sub).ToArray(),
            Differences = differences.Take(20).ToArray(), Trace = trace, DifferenceCount = differences.Count,
            Evidence = "Native death, wipe and StartGame entry inside MiniMsx (each logic call finished within its frame); one managed step per native logic call from the end of the wipe."
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Native retry entry after {(suicide ? "F2" : "contact")}: {nativeEntryCalls} calls native, {managedEntryCalls} managed, {differences.Count} differences.");
        return passed ? 0 : 1;
    }
}
