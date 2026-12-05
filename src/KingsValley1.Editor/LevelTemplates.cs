using System.Collections.Immutable;

namespace KingsValley1.Editor;

/// <summary>Project-authored starting points. A blank level contains no original layout.</summary>
public static class LevelTemplates
{
    public const byte Brick = 0x12;
    public const int CeilingRow = 1, FloorRow = 21;

    /// <summary>Brick ceiling and floor, plus outer walls where requested.</summary>
    public static byte ShellTile(int x, int y, bool leftWall, bool rightWall) =>
        y == CeilingRow || y == FloorRow || (leftWall && x == 0) || (rightWall && x == 31) ? Brick : (byte)0;

    /// <summary>
    /// One walled room with an entry door on the floor. Graphics come from <paramref name="templatePyramid"/>
    /// of the player's own extraction; the door leads to the next pyramid.
    /// </summary>
    public static CustomLevel Blank(LevelEdition edition, string sourceSha1, int templatePyramid, int pyramidCount, string name = "New level")
    {
        var cells = new byte[32 * TerrainGrid.Rows];
        for (int y = 0; y < TerrainGrid.Rows; y++)
            for (int x = 0; x < 32; x++)
                cells[y * 32 + x] = ShellTile(x, y, leftWall: true, rightWall: true);
        // Door art is 5x3 cells standing on the floor: top row 18, left column 2.
        var door = new LevelDoor(0, 0, 2 * 8 + 16, 18 * 8 + 8, templatePyramid + 2 > pyramidCount ? 1 : templatePyramid + 2, 1);
        return new CustomLevel(name, "", edition, sourceSha1, templatePyramid, null,
            new TerrainGrid(32, cells), [door], ImmutableArray<LevelObject>.Empty);
    }
}
