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
        return contact | suicide;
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
