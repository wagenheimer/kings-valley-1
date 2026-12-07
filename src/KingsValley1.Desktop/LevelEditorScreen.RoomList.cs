using KingsValley1.Editor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace KingsValley1.Desktop;

/// <summary>
/// The ROOMS list: each room's own game picture (play area only, doors included), two to a row. Like the level
/// browser's pictures it is drawn again at the window's resolution, box-filtered to the pixels the frame really has,
/// so a reduced room stays readable instead of losing every other row.
/// </summary>
internal sealed partial class LevelEditorScreen
{
    private const int ThumbTop = 8, ThumbRows = 168, ThumbGap = 4;

    private readonly List<(int Room, Rectangle Box)> _sharpRooms = [];
    private readonly Dictionary<int, (CustomLevel Level, int Width, int Height, Texture2D Texture)> _roomThumbnails = [];

    /// <summary>Click a room to edit it. Returns the y below the list.</summary>
    private int DrawRooms(SpriteBatch batch, int x, int y, int width)
    {
        var level = _editor.Level;
        int frameWidth = (width - ThumbGap) / 2, frameHeight = (frameWidth - 2) * ThumbRows / RoomWidth + 2;
        for (int room = 0; room < level.Rooms; room++)
        {
            int r = room;
            var frame = new Rectangle(x + room % 2 * (frameWidth + ThumbGap), y + room / 2 * (frameHeight + ThumbGap), frameWidth, frameHeight);
            var inner = new Rectangle(frame.X + 1, frame.Y + 1, frame.Width - 2, frame.Height - 2);
            batch.Draw(_font.Pixel, frame, Color.Black);
            // The reduced picture in the layout's own pixels, for captures; the sharp pass draws over it.
            if (room < _roomTextures.Count)
                batch.Draw(_roomTextures[room], inner, new Rectangle(0, ThumbTop, RoomWidth, ThumbRows), Color.White);
            _sharpRooms.Add((room, inner));
            bool current = r == _editor.Room;
            Outline(batch, frame, current ? Accent : frame.Contains(_pointer) ? Color.White : PanelBorder);
            _panelHits.Add((frame, () => _editor.SetRoom(r)));
            _demoTargets["room:" + (r + 1)] = frame;
        }
        return y + (level.Rooms + 1) / 2 * (frameHeight + ThumbGap);
    }

    /// <summary>Room pictures at window resolution, then their number plates on top.</summary>
    private void DrawSharpRooms(SpriteBatch batch)
    {
        if (_sharpRooms.Count == 0) return;
        float sx = _screen.Width / (float)LogicalWidth, sy = _screen.Height / (float)LogicalHeight;
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp);
        foreach (var (room, box) in _sharpRooms)
        {
            if (room >= _roomPixels.Count || _roomPixels[room].Length == 0) continue;
            var area = new Rectangle(_screen.X + (int)MathF.Round(box.X * sx), _screen.Y + (int)MathF.Round(box.Y * sy),
                (int)MathF.Round(box.Width * sx), (int)MathF.Round(box.Height * sy));
            if (area.Width < 1 || area.Height < 1) continue;
            batch.Draw(RoomThumbnail(room, area.Width, area.Height), area, Color.White);
        }
        batch.End();

        // Number plates in logical pixels, scaled like the rest of the layout.
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            transformMatrix: Matrix.CreateScale(sx, sy, 1) * Matrix.CreateTranslation(_screen.X, _screen.Y, 0));
        foreach (var (room, box) in _sharpRooms)
        {
            bool current = room == _editor.Room;
            string label = $"{room + 1}";
            var plate = new Rectangle(box.X, box.Y, PixelFont.MeasureWidth(label) + 4, 9);
            batch.Draw(_font.Pixel, plate, new Color(0, 0, 0, 210));
            _font.DrawString(batch, label, plate.X + 2, plate.Y + 1, current ? Accent : Color.White);
        }
        batch.End();
        _sharpRooms.Clear();
    }

    /// <summary>The room's play area with its doors, reduced to exactly <paramref name="width"/> x <paramref name="height"/>.</summary>
    private Texture2D RoomThumbnail(int room, int width, int height)
    {
        var level = _editor.Level;
        if (_roomThumbnails.TryGetValue(room, out var cached) && ReferenceEquals(cached.Level, level) && cached.Width == width && cached.Height == height)
            return cached.Texture;
        if (_roomThumbnails.TryGetValue(room, out var old)) old.Texture.Dispose();

        var picture = new Color[RoomWidth * ThumbRows];
        Array.Copy(_roomPixels[room], ThumbTop * RoomWidth, picture, 0, picture.Length);
        foreach (var door in level.Doors.Where(d => d.Room == room))
            PaintDoor(picture, door, door.Slot == EntrySlot ? OpenDoorFrame : ClosedDoorFrame);
        var texture = new Texture2D(_device, width, height);
        texture.SetData(Downscale(picture, RoomWidth, ThumbRows, width, height));
        _roomThumbnails[room] = (level, width, height, texture);
        return texture;
    }

    private void PaintDoor(Color[] picture, LevelDoor door, int frame)
    {
        var tiles = _session.ExitDoorTiles(frame);
        for (int i = 0; i < LevelDoor.Width * LevelDoor.Height && i < tiles.Count; i++)
        {
            var tile = TilePixels(tiles[i]);
            int left = (door.Left + i % LevelDoor.Width) * 8, top = (door.Top + i / LevelDoor.Width) * 8 - ThumbTop;
            for (int py = 0; py < 8; py++)
                for (int px = 0; px < 8; px++)
                {
                    int x = left + px, y = top + py;
                    if (x is >= 0 and < RoomWidth && y is >= 0 and < ThumbRows) picture[y * RoomWidth + x] = tile[py * 8 + px];
                }
        }
    }

    private void ReleaseRoomThumbnails()
    {
        foreach (var entry in _roomThumbnails.Values) entry.Texture.Dispose();
        _roomThumbnails.Clear();
        _sharpRooms.Clear();
    }
}
