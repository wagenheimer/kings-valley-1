namespace KingsValley1.Editor;

/// <summary>One map tile an object puts down, in room cells.</summary>
public readonly record struct ObjectTile(int X, int Y, int Tile);

/// <summary>
/// The map tiles the game's room assembler puts down for an object, so the editor can draw the object (an icon, or a
/// faint preview before it is placed) with the template pyramid's own tile art. Mummies are sprites and trap walls
/// are invisible, so they have no tiles here.
/// </summary>
public static class ObjectTiles
{
    /// <summary>Stair steps drawn when no terrain is given, as in a palette icon.</summary>
    public const int IconSteps = 3;

    /// <param name="solid">
    /// Whether a room cell holds terrain. A stair climbs from its foot until it meets one, as the assembler does; it
    /// stops at the top of the room when it meets none. Null draws <see cref="IconSteps"/> steps and a landing.
    /// </param>
    public static IReadOnlyList<ObjectTile> For(string kind, int variant, int cellX, int cellY, Func<int, int, bool>? solid = null)
    {
        int x = cellX, y = cellY;
        switch (kind)
        {
            case ObjectKinds.Gem:
                return [new(x, y - 1, 0x40), new(x - 1, y, 0x41), new(x, y, 0x40 + ((variant & 0xFF) >> 4)), new(x + 1, y, 0x42)];
            case ObjectKinds.Pickaxe: return [new(x, y, 0x80)];
            case ObjectKinds.Knife: return [new(x, y, 0x30)];
            case ObjectKinds.RotatingDoor:
                int height = ((variant >> 1) & 3) + 2, tile = ((variant >> 8) & 1) == 0 ? 0x50 : 0x52;
                return [.. Enumerable.Range(0, height).SelectMany(row => new ObjectTile[] { new(x, y + row, tile), new(x + 1, y + row, tile + 1) })];
            case ObjectKinds.Stair: return Stair((variant & 1) != 0, x, y, solid);
            default: return [];
        }
    }

    private static List<ObjectTile> Stair(bool right, int x, int y, Func<int, int, bool>? solid)
    {
        var tiles = new List<ObjectTile>();
        for (int step = 0; ; step++)
        {
            bool landing = solid == null ? step == IconSteps : solid(x, y);
            int id = (landing ? 0x15 : 0x20) + (right ? 2 : 0);
            tiles.Add(new(x, y, id));
            tiles.Add(new(x + 1, y, id + 1));
            x += right ? 1 : -1;
            y--;
            if (landing || y < LevelEditor.FirstEditableRow || x < 0 || x + 1 >= LevelEditor.Columns) return tiles;
        }
    }
}
