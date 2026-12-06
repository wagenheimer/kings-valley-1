using System.Reflection;
using System.Text.Json;
using KingsValley1.Bootstrap;
using KingsValley1.Extraction.Disks;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Presentation;

/// <summary>
/// Plays the disk's captured ending in the session and compares it with the native run the capture recorded:
/// after each managed step the game timer must equal the native timer of that call, and the session must queue the
/// sounds the disk requested on that call. Afterwards the session must play the stage-clear wipe and start the
/// second loop in pyramid 1. The disk's state 4 reads files, so the entry itself is not compared here.
/// </summary>
internal static class ExpandedEndingAudit
{
    public static int Run(byte[] image, string output)
    {
        string content = Path.Combine(output, "content");
        ExpandedContentExtractor.Extract(image, content);
        string presentation = Path.Combine(content, "Presentation");
        using var audit = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(presentation, EndingPresentation.AuditName)));
        int startTimer = audit.RootElement.GetProperty("StartTimer").GetInt32();
        int[] timers = audit.RootElement.GetProperty("Timers").EnumerateArray().Select(t => t.GetInt32()).ToArray();
        var session = new RoomViewerSession(image, Path.Combine(content, "Rooms"));
        var data = EndingPresentation.Load(presentation, session.SourceSha1);
        session.StartPlayerLab(59, enterThroughDoor: true);
        session.DrainSounds().ToArray();
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        typeof(RoomViewerSession).GetField("_ending", flags)!.SetValue(session, new EndingSequence(data));
        typeof(RoomViewerSession).GetField("_worldTick", flags)!.SetValue(session, startTimer);
        var differences = new List<string>();
        for (int call = 0; call < data.Frames.Count; call++)
        {
            session.StepPlayer(0);
            if (session.WorldTick != timers[call]) differences.Add($"call {call + 1}: timer {timers[call]:X2} native, {session.WorldTick:X2} managed");
            int[] expected = data.Events!.Sounds.TryGetValue(call, out var ids) ? ids : [];
            int[] queued = session.DrainSounds().ToArray();
            if (!queued.SequenceEqual(expected)) differences.Add($"call {call + 1}: sounds [{string.Join(",", expected)}] native, [{string.Join(",", queued)}] managed");
        }
        int reserves = session.Reserves, wipes = 0, guard = 0;
        while (guard++ < 400)
        {
            var state = session.LifeState;
            session.StepPlayer(0);
            if (session.LifeState == PlayerLifeState.Wiping) wipes++;
            if (state == PlayerLifeState.Wiping && session.LifeState == PlayerLifeState.Alive) break;
        }
        if (wipes == 0) differences.Add("no stage-clear wipe after the ending");
        if (session.Pyramid != 0 || session.Loop != 1 || session.Ending != null) differences.Add($"after the ending: pyramid {session.Pyramid + 1}, loop {session.Loop}");
        if (session.Reserves != reserves) differences.Add($"reserves {reserves} before the wipe, {session.Reserves} after (InitStage takes the stage-clear life back)");
        bool passed = differences.Count == 0;
        File.WriteAllText(Path.Combine(output, "expanded-ending-audit.json"), JsonSerializer.Serialize(new
        {
            Passed = passed, SourceSha1 = ExpandedDisk.Sha1, Calls = data.Frames.Count, StartTimer = startTimer, WipeSteps = wipes,
            Differences = differences.Take(20).ToArray(),
            Evidence = "Stored disk ending replayed through RoomViewerSession; timers and sounds compared with the native run recorded by the capture."
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Expanded ending audit: {data.Frames.Count} calls, {differences.Count} differences, wipe {wipes} steps, then pyramid {session.Pyramid + 1} loop {session.Loop}.");
        foreach (string d in differences.Take(5)) Console.WriteLine("  " + d);
        return passed ? 0 : 1;
    }
}
