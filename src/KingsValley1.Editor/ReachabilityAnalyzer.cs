using KingsValley1.Extraction.Gameplay;
using KingsValley1.Extraction.Rooms;

namespace KingsValley1.Editor;

public sealed record ReachabilityReport(IReadOnlyList<LevelObject> UnreachableGems, int StandingPlaces, bool Truncated);

/// <summary>
/// Hints whether every gem can be reached, by driving the game's own <see cref="PlayerMotion"/> from the doors:
/// walking, falling, jumping and stairs. It ignores digging, knives, mummies, trap walls and turning doors, so a
/// gem reported here may still be reachable with the pickaxe; the editor shows the result as a warning, never an error.
/// </summary>
public static class ReachabilityAnalyzer
{
    private const int Up = 1, Down = 2, Left = 4, Right = 8, Jump = 16;
    private const int MaxSettleFrames = 600, MaxWalkFrames = 64, MaxPlaces = 40_000;

    private static readonly int[][] Moves =
    [
        [Left], [Right], [Jump | Left], [Jump | Right], [Jump],
        [Up | Left], [Up | Right], [Down | Left], [Down | Right], [Up], [Down]
    ];

    public static ReachabilityReport Analyze(CustomLevel level, MotionProfile motion, PickupRules pickup)
    {
        int[][] map = NativeRoomAssembler.Assemble(LevelConverter.ToNative(level), initializeKnives: true).Compose();
        var gems = level.Objects.Where(o => o.Kind == ObjectKinds.Gem).ToList();
        var touched = new bool[gems.Count];
        var places = new HashSet<(int X, int Y)>();
        var queue = new Queue<(int X, int Y)>();

        void Visit(int x, int y)
        {
            for (int i = 0; i < gems.Count; i++)
                if (!touched[i] && gems[i].Room == x / 256 && pickup.Touches(x & 255, y, gems[i].X, gems[i].Y)) touched[i] = true;
        }

        foreach (var door in level.Doors)
            foreach (int dx in new[] { 8, -16, 32 })
                if (Settle(map, motion, door.Room * 256 + door.X + dx, door.Y - 8, Visit) is { } start && places.Add(start))
                    queue.Enqueue(start);

        bool truncated = false;
        while (queue.Count > 0)
        {
            if (places.Count > MaxPlaces) { truncated = true; break; }
            var (x, y) = queue.Dequeue();
            foreach (var move in Moves)
                if (Run(map, motion, x, y, move[0], Visit) is { } next && places.Add(next))
                    queue.Enqueue(next);
        }
        return new ReachabilityReport([.. gems.Where((_, i) => !touched[i])], places.Count, truncated);
    }

    /// <summary>Drops a player at a point and lets it fall until it stands.</summary>
    private static (int, int)? Settle(int[][] map, MotionProfile motion, int x, int y, Action<int, int> visit)
    {
        if (x < 0 || x > 767 - 16 || y < 0 || y > 191 - 16) return null;
        var player = new PlayerMotion(map, motion, x, y);
        return Finish(player, visit);
    }

    /// <summary>Holds one input from a standing place, then releases it until the player stands again.</summary>
    private static (int, int)? Run(int[][] map, MotionProfile motion, int x, int y, int input, Action<int, int> visit)
    {
        var player = new PlayerMotion(map, motion, x, y);
        bool walking = (input & (Jump | Up | Down)) == 0;
        int frames = 0;
        do
        {
            player.Step(input);
            visit(player.X, player.Y);
            frames++;
            if (walking && player.Status == 0 && player.X != x && (player.X & 3) == 0) break;
            if (!walking && frames > 1 && player.Status == 0) break;
        }
        while (frames < (walking ? MaxWalkFrames : MaxSettleFrames));
        if (player.X == x && player.Y == y && player.Status == 0) return null;
        // Stairs need the direction held to the end; jumps and walks just release.
        int hold = player.Status == 3 ? input : 0;
        return Finish(player, visit, hold);
    }

    private static (int, int)? Finish(PlayerMotion player, Action<int, int> visit, int hold = 0)
    {
        for (int frames = 0; frames < MaxSettleFrames; frames++)
        {
            if (player.Status == 0 && frames > 0) break;
            player.Step(hold);
            visit(player.X, player.Y);
        }
        if (player.Status != 0 || player.Y > 191 - 16 || player.X < 0 || player.X > 767 - 16) return null;
        return (player.X, player.Y);
    }
}
