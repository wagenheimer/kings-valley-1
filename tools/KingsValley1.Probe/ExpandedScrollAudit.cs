using System.Text.Json;
using KingsValley1.Bootstrap;
using KingsValley1.Extraction.Disks;
using KingsValley1.Extraction.Presentation;

/// <summary>
/// Compares the managed room scroll with the 1988 disk's own chkScroll ($979B) and scroll state 9 ($83E0). For each
/// case the disk program loads the pyramid with its native stage setup, Vick's X, room, Y and facing are written,
/// and chkScroll runs once; while the disk stays in state 9 each $83E0 call is compared with one managed step:
/// the name-table rows 1-22 on every drawing call, then Vick's X and room when play resumes.
/// </summary>
internal static class ExpandedScrollAudit
{
    private const ushort ChkScroll = 0x979B, ScrollState = 0x83E0, Stub = 0xDF00;

    public static int Run(byte[] image, string output)
    {
        var disk = ExpandedDisk.Open(image);
        string content = Path.Combine(output, "content");
        ExpandedContentExtractor.Extract(image, content);
        var session = new RoomViewerSession(image, Path.Combine(content, "Rooms"));
        var machine = ExpandedDiskMachine.Create(disk);
        // chkScroll ends with pop hl / ret to leave tickGame; a two-instruction caller absorbs that.
        machine.Write(Stub, 0xCD); machine.Write(Stub + 1, ChkScroll & 255); machine.Write(Stub + 2, ChkScroll >> 8); machine.Write(Stub + 3, 0xC9);
        var results = new List<object>();
        int cases = 0, failures = 0, scrolls = 0, compared = 0;
        for (int pyramid = 0; pyramid < session.PyramidCount; pyramid++)
        {
            session.StartPlayerLab(pyramid);
            int rooms = session.RoomCount;
            if (rooms < 2) continue;
            var edges = new List<(int Room, int X, int Facing)>();
            for (int room = 0; room < rooms; room++)
            {
                if (room + 1 < rooms) foreach (int x in new[] { 0xF3, 0xF4, 0xFC }) edges.Add((room, x, 2));
                if (room > 0) foreach (int x in new[] { 0x00, 0x01, 0x02 }) edges.Add((room, x, 1));
            }
            foreach (var edge in edges)
            {
                cases++;
                session.StartPlayerLab(pyramid);
                var player = session.Player!;
                player.RestorePose(edge.Room * 256 + edge.X, player.Y, player.Fraction, 0, edge.Facing, player.Frame);
                ExpandedDiskMachine.Setup(machine, disk.Stages[pyramid]);
                // The audit's stage setup places gems but not knives; the game's map is the session's.
                var live = session.LiveMap!;
                for (int y = 0; y < live.Count; y++) for (int x = 0; x < live[y].Length && x < 96; x++) machine.Write((ushort)(0xCF00 + y * 96 + x), (byte)live[y][x]);
                machine.Write(0xD800, 5); machine.Write(0xD804, 0);
                machine.Write(0xD936, (byte)edge.Facing); machine.Write(0xD937, (byte)player.Y); machine.Write(0xD934, 0);
                machine.Write(0xD939, (byte)edge.X); machine.Write(0xD93A, (byte)edge.Room);
                machine.CallRoutine(Stub, maxInstructions: 100000);
                session.StepPlayer(0);
                compared++;
                var differences = new List<string>();
                bool nativeStarted = machine.Memory(0xD800) == 9, managedStarted = session.Scrolling;
                if (nativeStarted != managedStarted) differences.Add($"start: native state {machine.Memory(0xD800)}, managed scrolling {managedStarted}");
                int nativeCalls = 0, managedCalls = 0;
                if (nativeStarted)
                {
                    scrolls++;
                    for (int call = 0; call < 20 && machine.Memory(0xD800) == 9; call++)
                    {
                        machine.CallRoutine(ScrollState, maxInstructions: 2_000_000);
                        nativeCalls++;
                        session.StepPlayer(0);
                        compared++;
                        if (session.Scrolling) managedCalls++;
                        bool nativeScrolling = machine.Memory(0xD800) == 9;
                        if (nativeScrolling != session.Scrolling) differences.Add($"call {call + 1}: native state {machine.Memory(0xD800)}, managed scrolling {session.Scrolling}");
                        if (nativeScrolling)
                        {
                            byte[] names = machine.Vram[(0x3800 + 32)..(0x3800 + 23 * 32)], managed = session.ViewNameRows();
                            var cells = Enumerable.Range(0, names.Length).Where(i => names[i] != managed[i]).ToArray();
                            if (cells.Length != 0) differences.Add($"call {call + 1}: view column {session.ViewColumn}, {cells.Length} name cells differ: " + string.Join(" ", cells.Take(4).Select(i => $"r{i / 32 + 1}c{i % 32} map {machine.Memory((ushort)(0xCF00 + (i / 32 + 1) * 96 + session.ViewColumn + i % 32)):X2} vram {names[i]:X2}/{managed[i]:X2}")));
                        }
                    }
                    if (machine.Memory(0xD800) == 9) differences.Add("the native scroll did not end");
                    else
                    {
                        int nx = machine.Memory(0xD939), nroom = machine.Memory(0xD93A);
                        var q = session.Player!;
                        byte[] endNames = machine.Vram[(0x3800 + 32)..(0x3800 + 23 * 32)], endManaged = session.ViewNameRows();
                        var endCells = Enumerable.Range(0, endNames.Length).Where(i => endNames[i] != endManaged[i]).ToArray();
                        if (endCells.Length != 0) differences.Add($"end: {endCells.Length} name cells differ: " + string.Join(" ", endCells.Take(4).Select(i => $"r{i / 32 + 1}c{i % 32} vram {endNames[i]:X2}/{endManaged[i]:X2}")));
                        if ((q.X & 255) != nx || q.X / 256 != nroom || session.Room != nroom)
                            differences.Add($"after: native X {nroom}:{nx:X2}, managed {q.X / 256}:{q.X & 255:X2} room {session.Room}");
                    }
                }
                bool passed = differences.Count == 0 && nativeCalls == managedCalls + 1;
                if (!nativeStarted) passed = differences.Count == 0;
                if (!passed) failures++;
                results.Add(new { Pyramid = pyramid + 1, edge.Room, X = edge.X.ToString("X2"), Facing = edge.Facing == 2 ? "right" : "left", NativeScrolled = nativeStarted, NativeCalls = nativeCalls, ManagedCalls = managedCalls, Passed = passed, Differences = differences.Take(6).ToArray() });
            }
        }
        bool allPassed = failures == 0 && scrolls > 0;
        File.WriteAllText(Path.Combine(output, "expanded-scroll-audit.json"), JsonSerializer.Serialize(new
        {
            Passed = allPassed, SourceSha1 = ExpandedDisk.Sha1, Cases = cases, Scrolls = scrolls, ComparedCalls = compared, Failures = failures,
            Evidence = "Disk chkScroll ($979B) and state 9 ($83E0) inside MiniMsx after the native stage setup; each state-9 call compared with one managed step.",
            Results = results
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Expanded scroll audit: {cases} cases, {scrolls} scrolls, {compared} calls, {failures} failures.");
        return allPassed ? 0 : 1;
    }
}
