using System.Text.Json;
using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Presentation;

// Plays a pyramid without a window and writes the inputs as a KV1_DEMO script, so trailer captures show real
// play of the managed game. For each goal (the nearest gem, then the exit) a breadth-first search over short
// moves finds a path from the current position; the whole run is then replayed from the start, and the tool
// chooses how long to wait before each path so that no life is lost to the mummies.
// Usage: KingsValley1.Autoplay <ROM or disk image> <Rooms directory> <route.json> <output script.json>
// KV1_AUTOPLAY_TRACE=<file> also writes the per-tick trace. --verify <image> <Rooms> <seeds> checks save-state restores.
if (args.Length == 4 && args[0] == "--verify")
    return SnapshotVerifier.Run(File.ReadAllBytes(args[1]), args[2], int.Parse(args[3]));
if (args.Length != 4)
{
    Console.Error.WriteLine("Usage: KingsValley1.Autoplay <ROM or disk image> <Rooms directory> <route.json> <output script.json>");
    return 2;
}
var route = JsonDocument.Parse(File.ReadAllText(args[2]), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }).RootElement;
var options = new RouteOptions(
    route.GetProperty("pyramid").GetInt32() - 1,
    route.TryGetProperty("pyramids", out var count) ? count.GetInt32() : 1,
    route.TryGetProperty("maxDelay", out var md) ? md.GetInt32() : 160,
    route.TryGetProperty("tail", out var t) ? t.GetInt32() : 90);
var player = new AutoPlayer(File.ReadAllBytes(args[0]), args[1], options);
var inputs = player.Play();
if (inputs == null) return 1;
if (Environment.GetEnvironmentVariable("KV1_AUTOPLAY_TRACE") is { Length: > 0 } tracePath)
    File.WriteAllLines(tracePath, player.Trace(inputs));
File.WriteAllText(args[3], "[\n" + string.Join(",\n", AutoPlayer.ToScript(inputs).Select(s => JsonSerializer.Serialize(s))) + "\n]\n");
Console.WriteLine($"Wrote {args[3]}: {inputs.Count} ticks");
return 0;

internal sealed record RouteOptions(int Pyramid, int Pyramids, int MaxDelay, int Tail);

internal sealed class AutoPlayer(byte[] image, string rooms, RouteOptions options)
{
    private const int Up = 1, Down = 2, Left = 4, Right = 8, Action = 16;
    private const int MoveTicks = 8, SearchLimit = 250000, DelayStep = 8, SettleTicks = 30;
    private static readonly int[] Moves = [0, Left, Right, Up | Left, Up | Right, Down | Left, Down | Right, Action | Left, Action | Right, Action];

    private RoomViewerSession Fresh()
    {
        var session = new RoomViewerSession(image, rooms);
        session.StartPlayerLab(options.Pyramid, enterThroughDoor: true);
        return session;
    }

    private static bool Playable(RoomViewerSession s) => s.LifeState == PlayerLifeState.Alive && !s.DoorTransitionActive && s.MapSequence == null && s.Player is { Status: 0 or 3 };

    private static string Describe(RoomViewerSession s) =>
        $"p{s.Pyramid + 1} r{s.Room} x={s.Player?.X} y={s.Player?.Y} gems {s.GemsCollected}/{s.TotalGems} held {s.Held} lives {s.Reserves} {s.LifeState} score {s.Score} done {s.CompletedPyramidCount}";

    public List<int>? Play()
    {
        var inputs = new List<int>();
        int target = options.Pyramids;
        for (int guard = 0; guard < 40; guard++)
        {
            var s = Replay(inputs, out _);
            if (s.CompletedPyramidCount >= target) break;
            // Wait for the door, map and entry to finish before planning.
            while (!Playable(s) && s.LifeState == PlayerLifeState.Alive) { inputs.Add(0); s.StepPlayer(0); }
            bool exit = s.GemsCollected == s.TotalGems;
            int start = s.CompletedPyramidCount, gems = s.GemsCollected;
            Func<RoomViewerSession, bool> goal = exit
                ? x => x.LifeState == PlayerLifeState.Alive && (x.CompletedPyramidCount > start || x.DoorTransitionActive)
                : x => x.LifeState == PlayerLifeState.Alive && x.GemsCollected > gems;
            var path = Search(s.CaptureSaveState(), goal, ignoreMummies: false, SearchLimit / 4);
            var placed = path == null ? null : PlaceWithDelay(inputs, path, goal);
            if (placed == null)
            {
                // Plan the route without the mummies, then let the delay dodge them.
                path = Search(s.CaptureSaveState(), goal, ignoreMummies: true, SearchLimit);
                placed = path == null ? null : PlaceWithDelay(inputs, path, goal);
            }
            if (path == null) { Console.Error.WriteLine($"No path to {(exit ? "the exit" : "a gem")} from {Describe(s)}"); return null; }
            if (placed == null) { Console.Error.WriteLine($"Every delay loses a life on the way to {(exit ? "the exit" : "a gem")} from {Describe(s)}"); return null; }
            inputs = placed;
            Console.WriteLine($"{(exit ? "exit" : "gem ")} reached at tick {inputs.Count}: {Describe(Replay(inputs, out _))}");
            if (exit)
            {
                var after = Replay(inputs, out _);
                while (after.CompletedPyramidCount <= start && inputs.Count < 100000) { inputs.Add(0); after.StepPlayer(0); }
            }
        }
        inputs.AddRange(Enumerable.Repeat(0, options.Tail));
        Console.WriteLine($"Run complete: {Describe(Replay(inputs, out _))}");
        return inputs;
    }

    private RoomViewerSession Replay(List<int> inputs, out int livesLost)
    {
        var s = Fresh();
        int lives = s.Reserves;
        foreach (int input in inputs) s.StepPlayer(input);
        livesLost = lives - s.Reserves + (s.LifeState == PlayerLifeState.Alive ? 0 : 1);
        return s;
    }

    /// <summary>Tries the path after 0, 8, 16... idle ticks; the first that reaches the goal alive and stays alive a moment wins.</summary>
    private List<int>? PlaceWithDelay(List<int> prefix, List<int> path, Func<RoomViewerSession, bool> goal)
    {
        for (int delay = 0; delay <= options.MaxDelay; delay += DelayStep)
        {
            var s = Fresh();
            foreach (int input in prefix) s.StepPlayer(input);
            int lives = s.Reserves;
            var run = new List<int>(prefix);
            bool Lost() => s.Reserves < lives || s.LifeState != PlayerLifeState.Alive;
            bool ok = true;
            for (int i = 0; i < delay && ok; i++) { run.Add(0); s.StepPlayer(0); ok = !Lost(); }
            bool reached = false;
            foreach (int input in path)
            {
                if (!ok) break;
                run.Add(input); s.StepPlayer(input); ok = !Lost();
                if (goal(s)) { reached = true; break; }
            }
            if (!ok || !reached) continue;
            // Stay alive until the next goal can be planned, then a moment longer.
            for (int i = 0; i < 400 && ok && !s.DoorTransitionActive && !Playable(s); i++) { run.Add(0); s.StepPlayer(0); ok = !Lost(); }
            for (int i = 0; i < SettleTicks && ok && !s.DoorTransitionActive; i++) { s.StepPlayer(0); ok = !Lost(); }
            if (ok) return run;
        }
        return null;
    }

    /// <summary>Breadth-first over short moves (waiting included) from an exact snapshot, so mummies move as in play and deaths are pruned.</summary>
    private List<int>? Search(SessionSaveState start, Func<RoomViewerSession, bool> goal, bool ignoreMummies, int limit)
    {
        var s = Fresh();
        s.IgnoreMummyContact = ignoreMummies;
        var queue = new Queue<(SessionSaveState State, List<int> Path)>();
        var seen = new HashSet<(int, int, int, int, int, int)>();
        queue.Enqueue((start, []));
        int expanded = 0;
        while (queue.Count > 0 && expanded++ < limit)
        {
            var (state, path) = queue.Dequeue();
            foreach (int move in Moves)
            {
                s.RestoreSaveState(state);
                int lives = s.Reserves;
                var next = new List<int>(path);
                bool reached = false;
                for (int i = 0; i < MoveTicks; i++)
                {
                    int input = (move & Action) != 0 && i >= 2 ? move & ~Action : move;
                    next.Add(input); s.StepPlayer(input);
                    if (goal(s)) { reached = true; break; }
                }
                // Finish a stair climb, jump or fall before the next choice.
                for (int i = 0; i < 400 && !reached && s.Player is { Status: not 0 } && s.LifeState == PlayerLifeState.Alive; i++)
                {
                    int input = s.Player.Status == 3 ? move & (Up | Down | Left | Right) : 0;
                    next.Add(input); s.StepPlayer(input);
                    if (goal(s)) reached = true;
                }
                if (reached) return next;
                if (s.Reserves < lives || s.LifeState != PlayerLifeState.Alive || s.Player == null) continue;
                // Digging changes the map without moving the player, so it is part of the state's identity.
                var key = (s.Player.X >> 1, s.Player.Y >> 1, s.Room, (int)s.Held, s.Player.Digging?.Version ?? 0, s.GemsCollected);
                if (!seen.Add(key)) continue;
                queue.Enqueue((s.CaptureSaveState(), next));
            }
        }
        return null;
    }

    /// <summary>One line per tick, matching the game's KV1_TRACE fields, to compare a replay in the real game.</summary>
    public IEnumerable<string> Trace(List<int> inputs)
    {
        var s = Fresh();
        foreach (int input in inputs)
        {
            s.StepPlayer(input);
            yield return $"{input} {s.Player?.X},{s.Player?.Y} st{s.Player?.Status} {s.LifeState} gems{s.GemsCollected} " +
                string.Join(";", s.Mummies.Where(m => m.Visible).Select(m => $"{m.X},{m.Y}"));
        }
    }

    /// <summary>Ticks as KV1_DEMO hold/wait steps; the cursor is hidden for gameplay.</summary>
    public static List<object> ToScript(List<int> inputs)
    {
        var script = new List<object> { new { hideCursor = true } };
        for (int i = 0; i < inputs.Count;)
        {
            int j = i;
            while (j < inputs.Count && inputs[j] == inputs[i]) j++;
            var keys = new List<string>();
            if ((inputs[i] & Up) != 0) keys.Add("Up");
            if ((inputs[i] & Down) != 0) keys.Add("Down");
            if ((inputs[i] & Left) != 0) keys.Add("Left");
            if ((inputs[i] & Right) != 0) keys.Add("Right");
            if ((inputs[i] & Action) != 0) keys.Add("Space");
            script.Add(keys.Count == 0 ? new { wait = j - i } : new { hold = keys, frames = j - i });
            i = j;
        }
        script.Add(new { end = true });
        return script;
    }
}

/// <summary>Random play that, every few dozen ticks, saves the session, plays on, then restores the save into a new
/// session (through JSON, like a save slot) and checks the replay produces the same trace tick by tick.</summary>
internal static class SnapshotVerifier
{
    private static readonly int[] Inputs = [0, 4, 8, 5, 9, 6, 10, 20, 24, 16, 1, 2];

    public static int Run(byte[] image, string rooms, int seeds)
    {
        int failures = 0, checks = 0;
        var probe = new RoomViewerSession(image, rooms);
        for (int seed = 1; seed <= seeds; seed++)
        {
            var random = new Random(seed);
            int pyramid = random.Next(probe.PyramidCount);
            var session = new RoomViewerSession(image, rooms);
            session.StartPlayerLab(pyramid, enterThroughDoor: seed % 2 == 0);
            var script = new List<int>();
            for (int i = 0; i < 1500; i++) { int input = Inputs[random.Next(Inputs.Length)]; for (int k = 0; k < 6; k++) script.Add(input); }
            for (int tick = 0; tick < script.Count; tick++)
            {
                if (tick % 97 == 40 && session.Player != null)
                {
                    checks++;
                    string json = JsonSerializer.Serialize(session.CaptureSaveState());
                    var future = script.Skip(tick).Take(240).ToList();
                    var expected = Trace(session, future, out var after);
                    var restored = new RoomViewerSession(image, rooms);
                    restored.RestoreSaveState(JsonSerializer.Deserialize<SessionSaveState>(json)!);
                    var actual = Trace(restored, future, out _);
                    int diff = Enumerable.Range(0, Math.Min(expected.Count, actual.Count)).FirstOrDefault(i => expected[i] != actual[i], -1);
                    if (diff >= 0 || expected.Count != actual.Count)
                    {
                        failures++;
                        Console.WriteLine($"seed {seed} pyramid {pyramid + 1} tick {tick}: differs after {diff} ticks{Environment.NewLine}  expected {expected[Math.Max(diff, 0)]}{Environment.NewLine}  actual   {actual[Math.Max(diff, 0)]}");
                    }
                    session = after;
                    tick += future.Count - 1;
                    continue;
                }
                if (session.Player == null) break;
                session.StepPlayer(script[tick]);
            }
        }
        Console.WriteLine($"{checks} restore checks, {failures} mismatches");
        return failures == 0 ? 0 : 1;
    }

    private static List<string> Trace(RoomViewerSession s, List<int> inputs, out RoomViewerSession session)
    {
        var lines = new List<string>();
        foreach (int input in inputs)
        {
            if (s.Player == null) break;
            s.StepPlayer(input);
            lines.Add($"p{s.Pyramid} r{s.Room} {s.Player?.X},{s.Player?.Y} st{s.Player?.Status} f{s.Player?.Frame} {s.LifeState} res{s.Reserves} sc{s.Score} gems{s.GemsCollected} held{s.Held} done{s.CompletedPyramidCount} door{s.DoorTransitionActive} map{s.MapSequence?.Phase} " +
                string.Join(";", s.Mummies.Select(m => $"{m.X},{m.Y},{m.Status},{m.Timer},{m.Frame}")) + " k:" +
                string.Join(";", s.Knives.Select(k => $"{k.X},{k.Y},{k.Status}")) + " t:" + string.Join(";", s.TrapWalls.Select(w => $"{w.State},{w.Y}")));
        }
        session = s;
        return lines;
    }
}
