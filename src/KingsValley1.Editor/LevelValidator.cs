using KingsValley1.Extraction.Rooms;

namespace KingsValley1.Editor;

public enum IssueSeverity { Error, Warning }

public sealed record LevelIssue(IssueSeverity Severity, string Message, int Room, int CellX, int CellY);

/// <summary>What the active edition can draw and link to, taken from the player's own extraction.</summary>
public sealed record ValidationContext(int PyramidCount, IReadOnlySet<int> DrawableTiles, int MaxMummies);

/// <summary>Structural and gameplay checks. Errors block test-play; warnings only inform.</summary>
public static class LevelValidator
{
    public static IReadOnlyList<LevelIssue> Validate(CustomLevel level, ValidationContext context)
    {
        var issues = new List<LevelIssue>();
        CheckDoors(level, context, issues);
        CheckTerrain(level, context, issues);
        CheckObjects(level, context, issues);
        CheckAssembly(level, issues);
        return issues;
    }

    public static bool HasErrors(IEnumerable<LevelIssue> issues) => issues.Any(i => i.Severity == IssueSeverity.Error);

    private static void CheckDoors(CustomLevel level, ValidationContext context, List<LevelIssue> issues)
    {
        if (level.Rooms > CustomLevel.MaxRoomsFor(level.Edition))
            issues.Add(new(IssueSeverity.Error, $"This edition holds at most {CustomLevel.MaxRoomsFor(level.Edition)} rooms.", level.Rooms - 1, 0, 0));
        if (level.Doors.IsEmpty)
            issues.Add(new(IssueSeverity.Error, "No exit door: the player has no entry.", 0, 0, 0));
        foreach (var door in level.Doors)
        {
            var at = (door.Room, Math.Max(0, door.Left), Math.Max(0, door.Top));
            if (door.Destination < 1 || door.Destination > context.PyramidCount)
                issues.Add(new(IssueSeverity.Error, $"Door {door.Slot + 1} leads to missing pyramid {door.Destination}.", at.Item1, at.Item2, at.Item3));
            if (door.Direction is not (1 or 2 or 4 or 8))
                issues.Add(new(IssueSeverity.Error, $"Door {door.Slot + 1} has an invalid direction.", at.Item1, at.Item2, at.Item3));
            if (door.Left < 0 || door.Left + LevelDoor.Width > 32 || door.Top < 1 || door.Top + LevelDoor.Height > 23)
                issues.Add(new(IssueSeverity.Error, $"Door {door.Slot + 1} does not fit in its room.", at.Item1, at.Item2, at.Item3));
        }
    }

    private static void CheckTerrain(CustomLevel level, ValidationContext context, List<LevelIssue> issues)
    {
        for (int y = 0; y < TerrainGrid.Rows; y++)
            for (int x = 0; x < level.Terrain.Width; x++)
                if (!context.DrawableTiles.Contains(level.Terrain[x, y]))
                {
                    issues.Add(new(IssueSeverity.Error, $"Tile {level.Terrain[x, y]:X2} cannot be drawn by this edition.", x / 32, x % 32, y));
                    return;
                }
    }

    private static void CheckObjects(CustomLevel level, ValidationContext context, List<LevelIssue> issues)
    {
        var kinds = ObjectKinds.For(level.Edition);
        foreach (var o in level.Objects)
        {
            if (!kinds.Contains(o.Kind))
                issues.Add(new(IssueSeverity.Error, $"This edition has no {o.Kind}.", o.Room, o.CellX, o.CellY));
            if (o.Room < 0 || o.Room >= level.Rooms || o.X is < 0 or > 248 || o.Y is < 0 or > 184)
                issues.Add(new(IssueSeverity.Error, $"A {o.Kind} lies outside the level.", Math.Clamp(o.Room, 0, level.Rooms - 1), 0, 0));
        }
        if (!level.Objects.Any(o => o.Kind == ObjectKinds.Gem))
            issues.Add(new(IssueSeverity.Warning, "No gems: the exit opens immediately.", 0, 0, 0));
        foreach (var group in level.Objects.GroupBy(o => (o.Room, o.CellX, o.CellY)).Where(g => g.Count() > 1))
            issues.Add(new(IssueSeverity.Warning, "Two objects share one cell.", group.Key.Room, group.Key.CellX, group.Key.CellY));
        int mummies = level.Objects.Count(o => o.Kind == ObjectKinds.Mummy);
        if (mummies > context.MaxMummies)
            issues.Add(new(IssueSeverity.Warning, $"{mummies} mummies: no original pyramid uses more than {context.MaxMummies}.", 0, 0, 0));
    }

    private static void CheckAssembly(CustomLevel level, List<LevelIssue> issues)
    {
        if (TryAssemble(level)) return;
        // Find the first record the native assembler rejects, so the editor can point at it.
        var withoutStairs = level with { Objects = [.. level.Objects.Where(o => o.Kind != ObjectKinds.Stair)] };
        foreach (var stair in level.Objects.Where(o => o.Kind == ObjectKinds.Stair))
            if (!TryAssemble(withoutStairs with { Objects = withoutStairs.Objects.Add(stair) }))
            {
                issues.Add(new(IssueSeverity.Error, "A stair never reaches a floor.", stair.Room, stair.CellX, stair.CellY));
                return;
            }
        foreach (var o in withoutStairs.Objects)
            if (!TryAssemble(level with { Objects = [o] }))
            {
                issues.Add(new(IssueSeverity.Error, $"A {o.Kind} extends outside the map.", o.Room, o.CellX, o.CellY));
                return;
            }
        issues.Add(new(IssueSeverity.Error, "The game cannot assemble this level.", 0, 0, 0));
    }

    public static bool TryAssemble(CustomLevel level)
    {
        try
        {
            NativeRoomAssembler.Assemble(LevelConverter.ToNative(level), initializeKnives: true);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }
}
