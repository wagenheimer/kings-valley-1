using KingsValley1.Editor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace KingsValley1.Desktop;

/// <summary>
/// Objects and doors drawn with the template pyramid's own tiles and sprites: the palette icons, the inspector's
/// picture of what will be placed, the doors in the room (which the game only shows once every gem is taken), and the
/// faint preview of the object under the mouse before it is placed.
/// </summary>
internal sealed partial class LevelEditorScreen
{
    private const int ClosedDoorFrame = 0, OpenDoorFrame = 2;
    private static readonly Color EntryColor = new(120, 230, 120), PreviewTint = Color.White * 0.45f;

    /// <summary>Draws an object with its top-left cell at game pixel (<paramref name="left"/> + x * 8, y * 8).</summary>
    private void DrawObjectAt(SpriteBatch batch, float left, float top, string kind, int variant, int cellX, int cellY, Color tint,
        Func<int, int, bool>? solid = null, float scale = 1)
    {
        Vector2 At(int x, int y) => new(left + x * 8 * scale, top + y * 8 * scale);
        switch (kind)
        {
            case ObjectKinds.Mummy:
                if (_mummyTexture(variant) is { } mummy)
                    batch.Draw(mummy, At(cellX, cellY), null, tint, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
                break;
            case ObjectKinds.TrapWall:
                // Invisible in the room until it springs: a brick with a red frame marks it.
                batch.Draw(TileTexture(0x12), At(cellX, cellY), null, tint, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
                var p = At(cellX, cellY);
                OutlineF(batch, p.X, p.Y, 8 * scale, 8 * scale, ErrorColor * (tint.A / 255f), Math.Max(_px, scale));
                break;
            case LevelEditor.DoorKind:
                DrawDoorTiles(batch, At(cellX, cellY), ClosedDoorFrame, tint, scale);
                break;
            default:
                foreach (var t in ObjectTiles.For(kind, variant, cellX, cellY, solid))
                    batch.Draw(TileTexture(t.Tile), At(t.X, t.Y), null, tint, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
                break;
        }
    }

    private void DrawDoorTiles(SpriteBatch batch, Vector2 topLeft, int frame, Color tint, float scale = 1)
    {
        var tiles = _session.ExitDoorTiles(frame);
        for (int i = 0; i < LevelDoor.Width * LevelDoor.Height && i < tiles.Count; i++)
            batch.Draw(TileTexture(tiles[i]), topLeft + new Vector2(i % LevelDoor.Width, i / LevelDoor.Width) * 8 * scale, null, tint, 0,
                Vector2.Zero, scale, SpriteEffects.None, 0);
    }

    /// <summary>The cells an icon covers, so it can be centred: (left, top, width, height) in cells.</summary>
    private static Rectangle IconCells(string kind, int variant)
    {
        switch (kind)
        {
            case ObjectKinds.Mummy: return new Rectangle(0, 0, 2, 2);
            case ObjectKinds.TrapWall: return new Rectangle(0, 0, 1, 1);
            case LevelEditor.DoorKind: return new Rectangle(0, 0, LevelDoor.Width, LevelDoor.Height);
        }
        var tiles = ObjectTiles.For(kind, variant, 0, 0);
        if (tiles.Count == 0) return new Rectangle(0, 0, 1, 1);
        int minX = tiles.Min(t => t.X), minY = tiles.Min(t => t.Y);
        return new Rectangle(minX, minY, tiles.Max(t => t.X) - minX + 1, tiles.Max(t => t.Y) - minY + 1);
    }

    /// <summary>An object's picture centred in a box of the logical layout: doubled when it fits, halved when it must shrink.</summary>
    private void DrawObjectIcon(SpriteBatch batch, Rectangle box, string kind, int variant, Color? tint = null)
    {
        var cells = IconCells(kind, variant);
        int width = cells.Width * 8, height = cells.Height * 8;
        float scale = 2 * width <= box.Width && 2 * height <= box.Height ? 2 : width <= box.Width && height <= box.Height ? 1 : 0.5f;
        float left = box.X + (box.Width - width * scale) / 2 - cells.X * 8 * scale, top = box.Y + (box.Height - height * scale) / 2 - cells.Y * 8 * scale;
        DrawObjectAt(batch, MathF.Round(left), MathF.Round(top), kind, variant, 0, 0, tint ?? Color.White, scale: scale);
    }

    /// <summary>Every door in the room as the game draws it, with a plate saying where it is entered or where it leads.</summary>
    private void DrawDoors(SpriteBatch batch, int room, int left)
    {
        foreach (var door in _editor.Level.Doors.Where(d => d.Room == room))
        {
            bool entry = door.Slot == EntrySlot;
            float x = left + door.Left * 8, y = door.Top * 8;
            DrawDoorTiles(batch, new Vector2(x, y), entry ? OpenDoorFrame : ClosedDoorFrame, Color.White);
            var color = entry ? EntryColor : DoorColor;
            Plate(batch, entry ? "IN" : "OUT", x + 20, y - 10, color);
            Plate(batch, $"TO {door.Destination:00}", x + 20, y + 24 + 1, color);
            OutlineF(batch, x, y, LevelDoor.Width * 8, LevelDoor.Height * 8, color * 0.8f, _px);
        }
    }

    /// <summary>A short label on a dark plate, centred on <paramref name="centerX"/>.</summary>
    private void Plate(SpriteBatch batch, string text, float centerX, float y, Color color)
    {
        int width = PixelFont.MeasureWidth(text) + 4;
        float x = MathF.Round(centerX - width / 2f);
        Fill(batch, x, y, width, 9, new Color(0, 0, 0, 200));
        OutlineF(batch, x, y, width, 9, color * 0.7f, _px);
        _font.DrawString(batch, text, (int)x + 2, (int)y + 1, color);
    }

    /// <summary>What a click would put down, faint, under the mouse (or the pad cursor) while placing.</summary>
    private void DrawPlacementPreview(SpriteBatch batch, int room, int left)
    {
        if (_editor.Tool != EditorTool.Place || _editor.StrokeActive || _modal != Modal.None) return;
        var at = _pointerCell ?? (_hover is { } pad ? (_editor.Room, pad) : null);
        if (at is not { } cell || cell.Room != room) return;
        int x = cell.Cell.X, y = cell.Cell.Y;
        if (y < LevelEditor.FirstEditableRow || y > LevelEditor.LastEditableRow) return;
        // Clicking an object (or a door with the door tool) picks it up rather than adding one.
        if (room == _editor.Room && (_editor.ObjectAt(x, y) != null || (_editor.PlaceKind == LevelEditor.DoorKind && _editor.DoorAt(x, y) != null))) return;
        var level = _editor.Level;
        bool Solid(int cx, int cy) => cx is >= 0 and < LevelEditor.Columns && cy >= 0 && cy < TerrainGrid.Rows && level.Terrain[room * LevelEditor.Columns + cx, cy] != 0;
        DrawObjectAt(batch, left, 0, _editor.PlaceKind, _editor.PlaceVariant, x, y, PreviewTint, Solid);
    }
}
