using KingsValley1.Editor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Wagenheimer.MsxGraphics.Video;

namespace KingsValley1.Desktop;

internal sealed partial class LevelEditorScreen
{
    private static readonly Color PanelFill = new(16, 16, 40), PanelBorder = new(70, 70, 140), Accent = new(255, 220, 80),
        Dim = new(150, 150, 170), ErrorColor = new(255, 80, 80), WarningColor = new(255, 170, 60), GridColor = Color.White * 0.09f, GridMajorColor = Color.White * 0.16f;

    private readonly GraphicsDevice _device;
    private readonly PixelFont _font;
    private readonly Func<int, Texture2D?> _mummyTexture;
    private RenderTarget2D _target;
    private readonly Dictionary<(int Template, int Id), Texture2D> _tileTextures = [];
    private readonly Dictionary<(int Template, int Id), Color[]> _tilePixels = [];
    private readonly List<(Rectangle Area, Action Click)> _panelHits = [];
    // Named controls of the last frame, in logical pixels, for scripted demos (button:LABEL, tile:HEX, row:N).
    private readonly Dictionary<string, Rectangle> _demoTargets = new(StringComparer.OrdinalIgnoreCase);
    private bool _help;
    private Point? _flash;

    /// <summary>Test-play enters through the lowest used slot, as the gameplay lab does.</summary>
    private int? EntrySlot => _editor.Level.Doors.IsEmpty ? null : _editor.Level.Doors.Min(d => d.Slot);

    private void ClickPanel(Point logical)
    {
        foreach (var (area, click) in _panelHits)
            if (area.Contains(logical)) { click(); return; }
    }

    public void Draw(SpriteBatch batch)
    {
        RefreshRoomTextures();
        _device.SetRenderTarget(_target);
        _device.Clear(Color.Black);
        _panelHits.Clear();
        _demoTargets.Clear();
        _sharpQueue.Clear();
        _sharpRooms.Clear();
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        DrawWorkspace(batch);
        batch.End();
        // The level in the layout's own pixels: what the smoke captures show, and what is seen under a dialog.
        var (logicalOrigin, logicalScale) = LogicalView();
        DrawLevelView(batch, logicalOrigin, logicalScale);
        bool covered = _help || _modal != Modal.None;
        if (covered)
        {
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
            if (_help) DrawHelp(batch);
            if (_modal != Modal.None)
            {
                _panelHits.Clear(); // only the dialog answers clicks
                DrawModal(batch);
            }
            batch.End();
        }
        FrameCapture.BindScreen(_device);
        _device.Clear(Color.Black);
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp);
        batch.Draw(_target, _screen, Color.White);
        batch.End();
        // The level again at the window's own resolution, sharp at any size, unless a dialog covers it.
        if (!covered)
        {
            var (screenOrigin, screenScale) = ScreenView();
            DrawLevelView(batch, screenOrigin, screenScale);
            DrawSharpRooms(batch);
        }
        DrawSharpPictures(batch);
    }

    /// <summary>Writes the last drawn editor frame (logical resolution) as a BMP, for smoke evidence.</summary>
    public void SaveFrame(string path)
    {
        var pixels = new Color[LogicalWidth * LogicalHeight];
        _target.GetData(pixels);
        RoomViewerGame.WriteBmp(path, pixels, LogicalWidth, LogicalHeight);
    }

    /// <summary>The game's assembler refuses broken stairs; draw what it can and let validation explain the rest.</summary>
    private static CustomLevel Drawable(CustomLevel level)
    {
        if (LevelValidator.TryAssemble(level)) return level;
        var withoutStairs = level with { Objects = [.. level.Objects.Where(o => o.Kind != ObjectKinds.Stair)] };
        return LevelValidator.TryAssemble(withoutStairs) ? withoutStairs : level with { Objects = [] };
    }

    private static Color[] Palette(byte[] indices, bool transparent = false) => indices.Select(i =>
    {
        if (transparent && i == 0) return Color.Transparent;
        var c = Tms9918.Palette[i];
        return new Color(c.R, c.G, c.B);
    }).ToArray();

    /// <summary>One map tile in the current template pyramid's patterns and colours.</summary>
    private Texture2D TileTexture(int mapId)
    {
        var key = (_editor.Level.TemplatePyramid, mapId);
        if (_tileTextures.TryGetValue(key, out var texture)) return texture;
        texture = new Texture2D(_device, 8, 8);
        texture.SetData(TilePixels(mapId));
        return _tileTextures[key] = texture;
    }

    private Color[] TilePixels(int mapId)
    {
        var key = (_editor.Level.TemplatePyramid, mapId);
        if (_tilePixels.TryGetValue(key, out var pixels)) return pixels;
        return _tilePixels[key] = Palette(_session.TileIndices(_editor.Level.TemplatePyramid, mapId));
    }

    private void DrawHelp(SpriteBatch batch)
    {
        string[] lines =
        [
            "LEVEL EDITOR KEYS", "",
            "1-5        PAINT ERASE PLACE SELECT FILL",
            "MOUSE      LEFT USES TOOL, RIGHT ERASES",
            "TAB/WHEEL  NEXT TILE OR OBJECT",
            ", .        CHANGE COLOUR, TYPE, STAIR WAY, DOOR",
            "D          CHANGE DOOR DIRECTION",
            "DEL        DELETE SELECTION OR AREA",
            "CTRL+C/V   COPY AREA / PASTE AT MOUSE",
            "Q E / ARROWS  PREVIOUS / NEXT ROOM",
            "CTRL+INS/DEL  ADD / REMOVE ROOM",
            "PGUP PGDN  COPY ANOTHER PYRAMID",
            "CTRL+Z/Y   UNDO / REDO",
            "CTRL+S SAVE  CTRL+O LEVELS  CTRL+N NEW",
            "H          REACH HINTS",
            "M          LEVEL MAP: ALL ROOMS, GAME PYRAMIDS",
            "N          NEXT PROBLEM   G  GRID",
            "Z          WHOLE LEVEL: EVERY ROOM SIDE BY SIDE",
            "F5         TEST-PLAY (ESC RETURNS)",
            "F6         TEST-PLAY FROM THE CELL UNDER THE MOUSE",
            "ESC        BACK TO MENU",
            "PAD  STICK MOVES, A TOOL, B ERASE, X TOOL",
            "     LB RB TILE, Y UNDO, START TEST, BACK LEVELS",
            "     L-STICK CLICK LEVEL MAP, R-STICK CLICK WHOLE LEVEL"
        ];
        var area = new Rectangle(6, 6, LogicalWidth - 12, lines.Length * 10 + 12);
        batch.Draw(_font.Pixel, area, new Color(0, 0, 0, 230));
        Outline(batch, area, Accent);
        for (int i = 0; i < lines.Length; i++) _font.DrawString(batch, lines[i], area.X + 8, area.Y + 7 + i * 10, i == 0 ? Accent : Color.White);
    }

    private void Row(SpriteBatch batch, int x, int y, string label, bool selected, Action click)
    {
        var area = new Rectangle(x - 1, y - 1, 70, 9);
        if (selected) batch.Draw(_font.Pixel, area, new Color(60, 60, 120));
        _font.DrawString(batch, label, x + 1, y, selected ? Accent : Color.White);
        _demoTargets.TryAdd("button:" + label, area);
        _panelHits.Add((area, click));
    }

    private void Box(SpriteBatch batch, Rectangle area)
    {
        batch.Draw(_font.Pixel, area, PanelFill);
        Outline(batch, area, PanelBorder);
    }

    private void Outline(SpriteBatch batch, Rectangle r, Color color)
    {
        batch.Draw(_font.Pixel, new Rectangle(r.X, r.Y, r.Width, 1), color);
        batch.Draw(_font.Pixel, new Rectangle(r.X, r.Bottom - 1, r.Width, 1), color);
        batch.Draw(_font.Pixel, new Rectangle(r.X, r.Y, 1, r.Height), color);
        batch.Draw(_font.Pixel, new Rectangle(r.Right - 1, r.Y, 1, r.Height), color);
    }

    private static string KindLabel(string kind) => kind switch
    {
        ObjectKinds.RotatingDoor => "TURN DOOR",
        ObjectKinds.TrapWall => "TRAP WALL",
        LevelEditor.DoorKind => "EXIT DOOR",
        _ => kind.ToUpperInvariant()
    };

    private static string Fit(string text, int chars) => text.Length <= chars ? text : text[..(chars - 1)] + ".";

    /// <summary>How many characters fit in <paramref name="pixels"/> of width.</summary>
    private static int CharsFor(int pixels) => (pixels + 1) / PixelFont.AdvanceX;

    /// <summary>
    /// Breaks text at spaces into lines of at most <paramref name="chars"/> characters; a word longer than a line is
    /// split. Past <paramref name="maxLines"/> the last line ends with a dot, as <see cref="Fit"/> does.
    /// </summary>
    internal static IReadOnlyList<string> Wrap(string text, int chars, int maxLines = int.MaxValue)
    {
        var lines = new List<string>();
        string rest = text.Trim();
        while (rest.Length > 0)
        {
            if (lines.Count == maxLines - 1) { lines.Add(Fit(rest, chars)); break; }
            if (rest.Length <= chars) { lines.Add(rest); break; }
            int cut = rest.LastIndexOf(' ', chars);
            if (cut <= 0) cut = chars;
            lines.Add(rest[..cut].TrimEnd());
            rest = rest[cut..].TrimStart();
        }
        return lines;
    }
}
