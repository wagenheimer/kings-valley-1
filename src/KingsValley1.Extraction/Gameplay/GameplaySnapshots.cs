namespace KingsValley1.Extraction.Gameplay;

// Exact, JSON-friendly copies of every mutable gameplay field. A session restored from these steps on
// identically to the one that captured them: mummies, knives in flight, doors, traps and timers included.

public sealed record MummySnapshot(int JumpIndex, int Movement, int SpriteY, bool Descending, int X, int Y, int Fraction,
    int Status, int Timer, int Control, int Facing, int Frame, int Stress, int RelativeHeight, int StairDirection, bool Visible);

public sealed record PickaxeSnapshot(int X, int Y, int HoleX, int HoleY, int Remaining, int Wait, int Frame, bool Complete,
    int Version, int[][] VisualTiles);

public sealed record KnifeThrowSnapshot(int Wait, int Frame, bool Released, bool Complete, bool FailedLaunch);

public sealed record PlayerSnapshot(int DoorPush, int BlockingTile, int Previous, int Control, int JumpIndex, int Movement,
    int Tick, int ActionWait, bool Descending, bool VerticalJump, int StairDirection, bool KnifeReleased, bool ToolConsumed,
    int X, int Y, int Fraction, int Facing, int Status, int Frame, PickaxeSnapshot? Digging, KnifeThrowSnapshot? Throwing);

public sealed record KnifeFlightSnapshot(int LaunchX, int LaunchY, int LaunchFraction, int Status, int Facing, int X, int Y,
    int Fraction, int Counter, int Backing, int BackingRight, bool SpriteVisible, int SpriteX, int SpriteY, int SpritePattern,
    int Version, int[][] VisualTiles);

/// <summary>Item state beyond the basic save fields: pending gems, knife backgrounds and moved knives.</summary>
/// <param name="KnifeBacking">Pairs of object index and the tile under that knife.</param>
/// <param name="KnifePositions">Object index, y, x and room of every knife, which moves when thrown.</param>
public sealed record ItemsSnapshot(int[][] KnifeBacking, int[] Pending, int? HeldKnifeIndex, int Version, int[][] KnifePositions);

public sealed record ExitDoorSnapshot(int Status, int Frame, bool Entered, bool Entering);

public sealed record ExitTransitSnapshot(int X, int Y, int Fraction, int Frame, bool Visible, int Phase, int Wait, bool Incoming);

public sealed record TrapWallSnapshot(int State, int Y);

public sealed record RotatingDoorSnapshot(int Direction, int Frame, bool Active, int[][] VisualTiles);

public sealed record LifeSnapshot(PlayerLifeState State, int Reserves, int MusicRemaining, int WipeColumns, int Version);

public sealed record ExtraLifeSnapshot(int Score, byte NativeCounter);

public sealed record WorldMapSnapshot(int InitialTimer, int SourcePyramid, WorldMapPhase Phase, int Timer, int Calls,
    int WipeColumns, bool DisplayDestination, bool BackgroundDestination, byte Color, int GoalWait);

internal static class VisualTileCodec
{
    public static int[][] Encode(IReadOnlyDictionary<(int X, int Y), byte> tiles) =>
        tiles.OrderBy(t => t.Key.Y).ThenBy(t => t.Key.X).Select(t => new[] { t.Key.X, t.Key.Y, (int)t.Value }).ToArray();

    public static void Decode(int[][] encoded, Dictionary<(int X, int Y), byte> target)
    {
        target.Clear();
        foreach (var entry in encoded)
        {
            if (entry.Length != 3) throw new InvalidDataException("A visual tile entry needs x, y and pattern.");
            target[(entry[0], entry[1])] = (byte)entry[2];
        }
    }
}
