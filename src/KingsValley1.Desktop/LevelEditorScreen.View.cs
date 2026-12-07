using KingsValley1.Editor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace KingsValley1.Desktop;

/// <summary>
/// The level view between the docks. It shows the room being edited, or the whole level with every room side by
/// side (WHOLE, or Z), as large as the space allows. It is drawn twice: once into the logical layout (for captures,
/// and under dialogs) and once at the window's own resolution, so it stays sharp at any size. Everything in it is
/// laid out in game pixels (a room is 256 x 192) and scaled by one transform; lines keep one window pixel wide.
/// </summary>
internal sealed partial class LevelEditorScreen
{
    private const int RoomWidth = 256, RoomHeight = 192, ViewTop = 54, IssuesHeight = 24;

    private bool _wholeLevel;
    /// <summary>The room and cell under the mouse in any shown room, or null off the level.</summary>
    private (int Room, Point Cell)? _pointerCell;
    private readonly List<Texture2D> _roomTextures = [];
    private readonly List<CustomLevel?> _roomTextureLevels = [];
    private readonly List<Color[]> _roomPixels = [];
    /// <summary>One window (or logical) pixel, in game pixels, for the pass being drawn.</summary>
    private float _px = 1;

    /// <summary>The space between the docks, under the view header and above the problem lines, in logical pixels.</summary>
    private Rectangle ViewArea => new(LeftDock.Right + 4, ViewTop, RightDock.X - 4 - (LeftDock.Right + 4), DockBottom - IssuesHeight - ViewTop);

    private int FirstShownRoom => _wholeLevel ? 0 : _editor.Room;
    private int ShownRooms => _wholeLevel ? _editor.Level.Rooms : 1;

    private void ToggleWholeLevel()
    {
        _wholeLevel = !_wholeLevel;
        Say(_wholeLevel ? "Whole level. Click any room to edit it; Z returns." : "One room at a time. Z shows the whole level.");
    }

    /// <summary>
    /// Where game pixel (0, 0) of the first shown room lands in the window, and window pixels per game pixel. A whole
    /// number keeps pixels even; one room uses it unless it would waste more than about a sixth of the space.
    /// </summary>
    private (Vector2 Origin, float Scale) ScreenView()
    {
        float unit = _screen.Width / (float)LogicalWidth;
        var view = ViewArea;
        float left = _screen.X + view.X * unit, top = _screen.Y + view.Y * unit, width = view.Width * unit, height = view.Height * unit;
        float contentWidth = RoomWidth * ShownRooms;
        float fit = Math.Min(width / contentWidth, height / RoomHeight);
        float whole = MathF.Floor(fit);
        // Rooms side by side leave little height to spare, so they take the whole fit rather than a smaller whole number.
        float scale = ShownRooms == 1 && whole >= 1 && whole >= fit * 0.85f ? whole : fit;
        return (new Vector2(MathF.Round(left + (width - contentWidth * scale) / 2), MathF.Round(top + (height - RoomHeight * scale) / 2)), scale);
    }

    /// <summary>The same placement in the logical layout's pixels.</summary>
    private (Vector2 Origin, float Scale) LogicalView()
    {
        var (origin, scale) = ScreenView();
        float unit = _screen.Width / (float)LogicalWidth;
        return (new Vector2((origin.X - _screen.X) / unit, (origin.Y - _screen.Y) / unit), scale / unit);
    }

    /// <summary>The room and cell under a window position, or null when it is not over a shown room.</summary>
    private (int Room, Point Cell)? CellAt(int windowX, int windowY)
    {
        var (origin, scale) = ScreenView();
        float x = (windowX - origin.X) / scale, y = (windowY - origin.Y) / scale;
        if (x < 0 || y < 0 || x >= RoomWidth * ShownRooms || y >= RoomHeight) return null;
        int room = FirstShownRoom + (int)x / RoomWidth;
        return (room, new Point((int)x % RoomWidth / 8, (int)y / 8));
    }

    /// <summary>
    /// Rebuilds the game picture of each room whose level changed since it was last drawn: the view shows some of
    /// them and the ROOMS list all of them.
    /// </summary>
    private void RefreshRoomTextures()
    {
        var level = _editor.Level;
        CustomLevel? drawable = null;
        for (int room = 0; room < level.Rooms; room++)
        {
            while (_roomTextures.Count <= room)
            {
                _roomTextures.Add(new Texture2D(_device, RoomWidth, RoomHeight));
                _roomTextureLevels.Add(null);
                _roomPixels.Add([]);
            }
            if (ReferenceEquals(_roomTextureLevels[room], level)) continue;
            drawable ??= Drawable(level);
            var pixels = Palette(_session.StagePreviewIndices(LevelConverter.ToNative(drawable), level.TemplatePyramid, room));
            _roomTextures[room].SetData(pixels);
            _roomPixels[room] = pixels;
            _roomTextureLevels[room] = level;
        }
    }

    private void ReleaseRoomTextures()
    {
        foreach (var texture in _roomTextures) texture.Dispose();
        _roomTextures.Clear();
        _roomTextureLevels.Clear();
        _roomPixels.Clear();
        ReleaseRoomThumbnails();
    }

    private void DrawLevelView(SpriteBatch batch, Vector2 origin, float scale)
    {
        _px = 1f / scale;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            transformMatrix: Matrix.CreateScale(scale, scale, 1) * Matrix.CreateTranslation(origin.X, origin.Y, 0));
        for (int i = 0; i < ShownRooms; i++)
        {
            int room = FirstShownRoom + i;
            if (room >= _roomTextures.Count) break;
            batch.Draw(_roomTextures[room], new Vector2(i * RoomWidth, 0), Color.White);
            DrawRoomOverlays(batch, room, i * RoomWidth);
        }
        if (_wholeLevel && ShownRooms > 1)
        {
            for (int i = 1; i < ShownRooms; i++) Fill(batch, i * RoomWidth - _px, 0, 2 * _px, RoomHeight, PanelBorder);
            OutlineF(batch, (_editor.Room - FirstShownRoom) * RoomWidth, 0, RoomWidth, RoomHeight, Accent, Thick);
        }
        OutlineF(batch, -_px, -_px, RoomWidth * ShownRooms + 2 * _px, RoomHeight + 2 * _px, PanelBorder, _px);
        batch.End();
    }

    /// <summary>About two window pixels, never more than one game pixel.</summary>
    private float Thick => Math.Max(_px, Math.Min(1f, 2 * _px));

    private void DrawRoomOverlays(SpriteBatch batch, int room, int left)
    {
        var level = _editor.Level;
        bool current = room == _editor.Room;
        if (_grid)
            for (int i = 1; i < 32; i++)
            {
                // Faint lines, a little stronger every four cells, so the tiles stay readable.
                Fill(batch, left + i * 8, 8, _px, 176, i % 4 == 0 ? GridMajorColor : GridColor);
                if (i < 23) Fill(batch, left, i * 8, RoomWidth, _px, (i - 1) % 4 == 0 ? GridMajorColor : GridColor);
            }
        foreach (var o in level.Objects.Where(o => o.Room == room && o.Kind == ObjectKinds.Mummy))
            if (_mummyTexture(o.Variant) is { } mummy)
                batch.Draw(mummy, new Rectangle(left + o.X, o.Y, 16, 16), Color.White);
        foreach (var o in level.Objects.Where(o => o.Room == room && o.Kind == ObjectKinds.TrapWall))
            DrawObjectAt(batch, left, 0, o.Kind, o.Variant, o.CellX, o.CellY, Color.White);
        DrawDoors(batch, room, left);
        DrawPlacementPreview(batch, room, left);
        foreach (var issue in _issues.Where(i => i.Room == room && (i.CellX, i.CellY) != (0, 0)))
            Cells(batch, left, issue.CellX, issue.CellY, 1, 1, issue.Severity == IssueSeverity.Error ? ErrorColor : WarningColor, Thick);
        if (current)
        {
            if (_editor.SelectedObject is { } index && index < level.Objects.Length)
                foreach (var (x, y) in LevelEditor.Footprint(level.Objects[index])) Cells(batch, left, x, y, 1, 1, Accent, Thick);
            if (_editor.SelectedDoor is { } slot && level.Doors.FirstOrDefault(d => d.Slot == slot) is { } selected)
                Cells(batch, left, selected.Left, selected.Top, LevelDoor.Width, LevelDoor.Height, Accent, Thick);
            if (_editor.SelectionArea is { } area)
                Cells(batch, left, area.X, area.Y, area.Width, area.Height, Accent, Thick);
            if (_editor.Clipboard is { } clip && _hover is { } at && _editor.Tool == EditorTool.Select && !_editor.StrokeActive)
                Cells(batch, left, at.X, at.Y, Math.Min(clip.Width, 32 - at.X), Math.Min(clip.Height, 22 - at.Y), new Color(120, 230, 120) * 0.65f, Thick);
            if (_flash is { } flash) Cells(batch, left, flash.X - 1, flash.Y - 1, 3, 3, ErrorColor, Thick);
            if (_hover is { } hover && _pointerCell == null) Cells(batch, left, hover.X, hover.Y, 1, 1, Color.White, Thick); // pad cursor
        }
        if (_pointerCell is { } under && under.Room == room)
            Cells(batch, left, under.Cell.X, under.Cell.Y, 1, 1, Color.White, Thick);
    }

    private void Cells(SpriteBatch batch, int left, int x, int y, int width, int height, Color color, float thickness) =>
        OutlineF(batch, left + x * 8, y * 8, width * 8, height * 8, color, thickness);

    private void Fill(SpriteBatch batch, float x, float y, float width, float height, Color color) =>
        batch.Draw(_font.Pixel, new Vector2(x, y), null, color, 0, Vector2.Zero, new Vector2(width, height), SpriteEffects.None, 0);

    private void OutlineF(SpriteBatch batch, float x, float y, float width, float height, Color color, float thickness)
    {
        Fill(batch, x, y, width, thickness, color);
        Fill(batch, x, y + height - thickness, width, thickness, color);
        Fill(batch, x, y, thickness, height, color);
        Fill(batch, x + width - thickness, y, thickness, height, color);
    }
}
