using KingsValley1.Editor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace KingsValley1.Desktop;

/// <summary>
/// The level map (M): every room of a level side by side, as the rooms join in the game. It shows the level being
/// edited, and PGUP/PGDN page through the game's own pyramids so they can be looked at without opening them.
/// ENTER opens the shown pyramid as a copy; clicking a room of the edited level edits that room.
/// </summary>
internal sealed partial class LevelEditorScreen
{
    private const int MapGap = 4;

    /// <summary>The game pyramid shown, or null for the level being edited.</summary>
    private int? _mapPyramid;
    private CustomLevel? _mapLevel;
    private readonly List<Texture2D> _mapRooms = [];

    private CustomLevel MapLevel => _mapPyramid is { } pyramid ? FromPyramid(pyramid) : _editor.Level;

    private void OpenMap()
    {
        _mapPyramid = null;
        _modal = Modal.Map;
        Say("Level map. PGUP/PGDN show the game's pyramids, click a room to edit it, ESC or M closes.");
    }

    private void CloseMap()
    {
        _modal = Modal.None;
        _mapPyramid = null;
        ReleaseMapRooms();
    }

    private void ReleaseMapRooms()
    {
        foreach (var texture in _mapRooms) texture.Dispose();
        _mapRooms.Clear();
        _mapLevel = null;
    }

    private void HandleMapKeys(KeyboardState keys)
    {
        if (Pressed(keys, Keys.PageUp) || Pressed(keys, Keys.Left)) PageMap(-1);
        if (Pressed(keys, Keys.PageDown) || Pressed(keys, Keys.Right)) PageMap(1);
        if (Pressed(keys, Keys.Home)) { _mapPyramid = null; }
        if (Pressed(keys, Keys.Enter)) OpenMapPyramid();
        if (Pressed(keys, Keys.Escape) || Pressed(keys, Keys.M)) CloseMap();
    }

    /// <summary>Steps through the game's pyramids; before the first one is the level being edited.</summary>
    private void PageMap(int delta)
    {
        int next = (_mapPyramid ?? -1) + delta;
        _mapPyramid = next < 0 ? null : Math.Min(next, _session.PyramidCount - 1);
    }

    private void OpenMapPyramid()
    {
        if (_mapPyramid is not { } pyramid) { CloseMap(); return; }
        CloseMap();
        OpenPyramid(pyramid);
    }

    private void RefreshMapRooms(CustomLevel level)
    {
        if (ReferenceEquals(level, _mapLevel)) return;
        ReleaseMapRooms();
        var native = LevelConverter.ToNative(Drawable(level));
        for (int room = 0; room < level.Rooms; room++)
        {
            var texture = new Texture2D(_device, 256, 192);
            texture.SetData(Palette(_session.StagePreviewIndices(native, level.TemplatePyramid, room)));
            _mapRooms.Add(texture);
        }
        _mapLevel = level;
    }

    /// <summary>Room frames as large as the dialog allows, side by side and centred.</summary>
    private static IReadOnlyList<Rectangle> MapFrames(Rectangle area, int rooms)
    {
        // Leave room below the pictures for the labels, the counts and two key lines.
        int width = Math.Min(Math.Min(256, (area.Height - 72) * 4 / 3), (area.Width - 12 - (rooms - 1) * MapGap) / rooms);
        int height = width * 3 / 4;
        int x = area.X + (area.Width - (rooms * width + (rooms - 1) * MapGap)) / 2, y = area.Y + 22;
        return [.. Enumerable.Range(0, rooms).Select(r => new Rectangle(x + r * (width + MapGap), y, width, height))];
    }

    private void DrawMap(SpriteBatch batch)
    {
        var level = MapLevel;
        RefreshMapRooms(level);
        var area = new Rectangle(6, 18, LogicalWidth - 12, 236);
        batch.Draw(_font.Pixel, area, new Color(0, 0, 0, 240));
        Outline(batch, area, Accent);
        string title = _mapPyramid is { } p ? $"GAME PYRAMID {p + 1:00} OF {_session.PyramidCount:00}" : "THIS LEVEL: " + level.Name;
        _font.DrawString(batch, Fit(title, CharsFor(area.Width - 12)), area.X + 6, area.Y + 6, Accent);

        var frames = MapFrames(area, level.Rooms);
        for (int room = 0; room < frames.Count; room++)
        {
            var frame = frames[room];
            batch.Draw(_mapRooms[room], frame, Color.White);
            DrawMapObjects(batch, level, room, frame);
            bool editing = _mapPyramid == null && room == _editor.Room;
            Outline(batch, new Rectangle(frame.X - 1, frame.Y - 1, frame.Width + 2, frame.Height + 2), editing ? Accent : PanelBorder);
            _font.DrawCentered(batch, $"ROOM {room + 1}", frame.Center.X, frame.Bottom + 4, editing ? Accent : Dim);
            if (_mapPyramid == null)
            {
                int r = room;
                _panelHits.Add((frame, () => { CloseMap(); _editor.SetRoom(r); Say($"Editing room {r + 1}."); }));
            }
        }

        int y = frames[0].Bottom + 16;
        int gems = level.Objects.Count(o => o.Kind == ObjectKinds.Gem), mummies = level.Objects.Count(o => o.Kind == ObjectKinds.Mummy);
        _font.DrawString(batch, $"{level.Rooms} ROOM(S)  {gems} GEMS  {mummies} MUMMIES  {level.Doors.Length} DOOR(S)", area.X + 6, y, Color.White);
        string keys = _mapPyramid == null
            ? "PGUP/PGDN GAME PYRAMIDS  CLICK A ROOM TO EDIT IT"
            : "PGUP/PGDN MORE  ENTER OPEN A COPY  HOME THIS LEVEL";
        _font.DrawString(batch, keys, area.X + 6, area.Bottom - 21, Dim);
        _font.DrawString(batch, "M OR ESC CLOSES", area.X + 6, area.Bottom - 11, Dim);
    }

    /// <summary>Mummies and doors are not part of the background picture, so they are drawn on top, scaled.</summary>
    private void DrawMapObjects(SpriteBatch batch, CustomLevel level, int room, Rectangle frame)
    {
        float scale = frame.Width / 256f;
        Rectangle Scaled(int x, int y, int w, int h) =>
            new(frame.X + (int)(x * scale), frame.Y + (int)(y * scale), Math.Max(1, (int)(w * scale)), Math.Max(1, (int)(h * scale)));
        foreach (var o in level.Objects.Where(o => o.Room == room && o.Kind == ObjectKinds.Mummy))
            if (_mummyTexture(o.Variant) is { } mummy) batch.Draw(mummy, Scaled(o.X, o.Y, 16, 16), Color.White);
        foreach (var door in level.Doors.Where(d => d.Room == room))
            Outline(batch, Scaled(door.Left * 8, door.Top * 8, LevelDoor.Width * 8, LevelDoor.Height * 8), new Color(120, 200, 255));
    }
}
