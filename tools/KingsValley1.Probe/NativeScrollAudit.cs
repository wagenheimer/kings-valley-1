using System.Text.Json;
using KingsValley1.Bootstrap;
using KingsValley1.Extraction.Presentation;
using Wagenheimer.MsxAudio.Extraction;

/// <summary>
/// Compares the managed room scroll with the original's chkScroll / ScrollPantalla (game state 9). For each case
/// the cartridge boots to the living first-stage gate, Vick's X, room and facing are written, and the game runs
/// without input. The managed session gets the same position. Each native logic call is compared: whether the
/// screen is scrolling, the name-table rows 1-22, the timer, and after the scroll Vick's position and status.
/// </summary>
internal static class NativeScrollAudit
{
    private const int AfterCalls = 24;

    public static int Run(byte[] image, string output)
    {
        string rooms = Path.Combine(output, "Rooms");
        RoomCaptureExtractor.Extract(image, rooms);
        var session = new RoomViewerSession(image, rooms);
        // Every pyramid wider than one room.
        var pyramids = new List<int>();
        var widths = new List<int>();
        for (int pyramid = 0; pyramid < session.PyramidCount; pyramid++)
        {
            session.StartPlayerLab(pyramid);
            widths.Add(session.RoomCount);
            if (session.RoomCount > 1) pyramids.Add(pyramid);
        }
        var cases = new List<(int Pyramid, int Room, int X, int Facing)>();
        foreach (int pyramid in pyramids)
        {
            session.StartPlayerLab(pyramid);
            for (int room = 0; room < session.RoomCount; room++)
            {
                if (room + 1 < session.RoomCount) foreach (int x in new[] { 0xF3, 0xF4, 0xFC }) cases.Add((pyramid, room, x, 2));
                if (room > 0) foreach (int x in new[] { 0x00, 0x01, 0x02 }) cases.Add((pyramid, room, x, 1));
                if (room == 0) cases.Add((pyramid, room, 0xF8, 1));
            }
        }
        var results = new List<object>();
        int failures = 0, scrolls = 0, comparedCalls = 0;
        foreach (var c in cases)
        {
            session.StartPlayerLab(c.Pyramid);
            var door = session.Exits.First();
            var native = BootToPyramid(image, c.Pyramid + 1, 1 << door.Door.Slot);
            if (native == null) { Console.Error.WriteLine($"The native gate of pyramid {c.Pyramid + 1} was not reached."); return 1; }
            native.Write(0xE139, (byte)c.X); native.Write(0xE13A, (byte)c.Room); native.Write(0xE136, (byte)c.Facing);
            var p = session.Player!;
            p.RestorePose(c.Room * 256 + c.X, native.Memory(0xE137), native.Memory(0xE138), native.Memory(0xE134), c.Facing, p.Frame);
            int startTimer = native.Memory(0xE003), managedStart = session.WorldTick;
            var differences = new List<string>();
            bool nativeScrolled = false, managedScrolled = false;
            int nativeScrollCalls = 0, managedScrollCalls = 0, calls = 0;
            for (int call = 0; call < 12 + AfterCalls; call++)
            {
                byte timer = native.Memory(0xE003);
                // A full budget lets each logic call finish inside one Frame (drawRoom overruns 30,000).
                native.Frame(200_000);
                if (native.Memory(0xE003) == timer) { call--; if (++calls > 200) break; continue; }
                session.StepPlayer(0);
                comparedCalls++;
                bool ns = native.Memory(0xE000) == 9, ms = session.Scrolling;
                nativeScrolled |= ns; managedScrolled |= ms;
                if (ns) nativeScrollCalls++;
                if (ms) managedScrollCalls++;
                if (ns != ms) differences.Add($"call {call + 1}: native state {native.Memory(0xE000)}, managed scrolling {ms}");
                if ((native.Memory(0xE003) - startTimer & 255) != (session.WorldTick - managedStart & 255))
                    differences.Add($"call {call + 1}: timer +{native.Memory(0xE003) - startTimer & 255} vs +{session.WorldTick - managedStart & 255}");
                // State 5 calls redraw nothing; compare the screen while scrolling and on the call that ends it.
                byte[] names = native.Vram[(0x3800 + 32)..(0x3800 + 23 * 32)];
                // The call that starts the scroll draws nothing: before it the screen still shows the entry room.
                if (ns && native.Memory(0xE004) <= 0x1C && !names.AsSpan().SequenceEqual(session.ViewNameRows()))
                {
                    byte[] managed = session.ViewNameRows();
                    var cells = Enumerable.Range(0, names.Length).Where(i => names[i] != managed[i]).ToArray();
                    int best = Enumerable.Range(0, 65).OrderBy(k => session.ViewNameRows(k).Zip(names).Count(t => t.First != t.Second)).First();
                    int bestCells = session.ViewNameRows(best).Zip(names).Count(t => t.First != t.Second);
                    differences.Add($"call {call + 1}: managed column {session.ViewColumn}, native nearest column {best} ({bestCells} cells off); differs in {cells.Length} cells, first " + string.Join(" ", cells.Take(6).Select(i => $"r{i / 32 + 1}c{i % 32}:{names[i]:X2}/{managed[i]:X2}")));
                }
                if (!ns && native.Memory(0xE000) == 5)
                {
                    var q = session.Player!;
                    int nx = native.Memory(0xE139), nroom = native.Memory(0xE13A), ny = native.Memory(0xE137), nst = native.Memory(0xE134);
                    if ((q.X & 255) != nx || q.X / 256 != nroom || q.Y != ny || q.Status != nst || session.Room != nroom)
                        differences.Add($"call {call + 1}: native X {nroom}:{nx:X2} Y {ny} status {nst}, managed X {q.X / 256}:{q.X & 255:X2} Y {q.Y} status {q.Status} room {session.Room}");
                }
                if (native.Memory(0xE000) is not (5 or 9)) break;
            }
            if (nativeScrolled) scrolls++;
            bool passed = differences.Count == 0 && nativeScrollCalls == managedScrollCalls;
            if (!passed) failures++;
            results.Add(new { Pyramid = c.Pyramid + 1, c.Room, X = c.X.ToString("X2"), Facing = c.Facing == 2 ? "right" : "left", NativeScrolled = nativeScrolled, ManagedScrolled = managedScrolled, NativeScrollCalls = nativeScrollCalls, ManagedScrollCalls = managedScrollCalls, Passed = passed, Differences = differences.Take(8).ToArray() });
        }
        bool allPassed = failures == 0 && scrolls > 0;
        // Real time: at the normal per-frame budget drawRoom does not fit one frame, so each scroll call
        // runs over into the next frame. Count frames from the trigger back to play.
        var timing = BootToPyramid(image, pyramids[0] + 1, 1 << FirstSlot(session, pyramids[0]))!;
        timing.Write(0xE139, 0xF4); timing.Write(0xE13A, 0); timing.Write(0xE136, 2);
        int scrollFrames = 0, scrollCalls = 0;
        while (timing.Memory(0xE000) != 9 && scrollFrames < 10) { timing.Frame(30_000); scrollFrames++; }
        int framesBefore = scrollFrames; byte lastTimer = timing.Memory(0xE003);
        var framesPerCall = new List<int>(); int sinceCall = 0;
        while (timing.Memory(0xE000) == 9 && scrollFrames < 200)
        {
            timing.Frame(30_000); scrollFrames++; sinceCall++;
            if (timing.Memory(0xE003) != lastTimer) { scrollCalls++; lastTimer = timing.Memory(0xE003); framesPerCall.Add(sinceCall); sinceCall = 0; }
        }
        int realFrames = scrollFrames - framesBefore;
        File.WriteAllText(Path.Combine(output, "scroll-audit.json"), JsonSerializer.Serialize(new
        {
            Passed = allPassed, session.SourceSha1, Pyramids = pyramids.Select(p => p + 1).ToArray(), RoomCounts = widths,
            ScrollFramesAtNormalBudget = realFrames, ScrollCallsAtNormalBudget = scrollCalls, FramesBetweenCallsAtNormalBudget = framesPerCall, Cases = cases.Count, Scrolls = scrolls,
            ComparedCalls = comparedCalls, Failures = failures,
            Evidence = "Native chkScroll/ScrollPantalla inside MiniMsx from injected positions at the first-stage gate; each native logic call compared with one managed step.",
            Results = results
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Native scroll audit: {cases.Count} cases in {pyramids.Count} pyramids, {scrolls} scrolls, {comparedCalls} calls, {failures} failures; real time {realFrames} frames for {scrollCalls} calls.");
        return allPassed ? 0 : 1;
    }

    private static int FirstSlot(RoomViewerSession session, int pyramid)
    {
        session.StartPlayerLab(pyramid);
        return session.Exits.First().Door.Slot;
    }

    /// <summary>Like SetDemo, enters a pyramid through a door (state 4) and waits for Vick to be in control.</summary>
    private static MiniMsx? BootToPyramid(byte[] image, int pyramid, int door)
    {
        var machine = BootToGate(image);
        if (machine == null) return null;
        machine.Write(0xE055, (byte)pyramid); machine.Write(0xE056, (byte)door);
        machine.Write(0xE000, 4); machine.Write(0xE001, 0);
        for (int frame = 0; frame < 3000; frame++)
        {
            machine.Frame(30_000);
            if (frame > 10 && machine.Memory(0xE000) == 5 && machine.Memory(0xE054) == pyramid && machine.Memory(0xE053) == 1 && machine.Memory(0xE132) == 0) return machine;
        }
        return null;
    }

    private static MiniMsx? BootToGate(byte[] image)
    {
        var machine = new MiniMsx(image) { CapturePsg = false, CaptureScc = false };
        machine.Boot(200_000);
        for (int frame = 0; frame < 2400; frame++)
        {
            machine.PressKey(8, 0, frame >= 420 && frame < 480);
            machine.Frame(30_000);
            if (machine.Memory(0xE000) == 5 && machine.Memory(0xE053) == 1 && machine.Memory(0xE132) == 0 && (machine.Memory(0xE002) & 0x40) != 0)
            { machine.ReleaseAllKeys(); return machine; }
        }
        return null;
    }
}
