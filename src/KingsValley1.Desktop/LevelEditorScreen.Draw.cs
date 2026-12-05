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
    private readonly RenderTarget2D _target;
    private readonly Texture2D _canvas;
    private readonly Dictionary<int, Texture2D> _tileTextures = [];
    private readonly List<(Rectangle Area, Action Click)> _panelHits = [];
    private CustomLevel? _canvasLevel;
    private int _canvasRoom = -1;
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
        RefreshCanvas();
        _device.SetRenderTarget(_target);
        _device.Clear(Color.Black);
        _panelHits.Clear();
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        DrawTitle(batch);
        batch.Draw(_canvas, Canvas, Color.White);
        DrawOverlays(batch);
        DrawPanel(batch);
        DrawFooter(batch);
        DrawMinimap(batch);
        if (_help) DrawHelp(batch);
        if (_modal != Modal.None)
        {
            _panelHits.Clear(); // only the dialog answers clicks
            DrawModal(batch);
        }
        batch.End();
        _device.SetRenderTarget(null);
        _device.Clear(Color.Black);
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp);
        batch.Draw(_target, _screen, Color.White);
        batch.End();
    }

    /// <summary>Writes the last drawn editor frame (logical resolution) as a BMP, for smoke evidence.</summary>
    public void SaveFrame(string path)
    {
        var pixels = new Color[LogicalWidth * LogicalHeight];
        _target.GetData(pixels);
        RoomViewerGame.WriteBmp(path, pixels, LogicalWidth, LogicalHeight);
    }

    private void RefreshCanvas()
    {
        var level = _editor.Level;
        if (ReferenceEquals(level, _canvasLevel) && _canvasRoom == _editor.Room) return;
        _canvas.SetData(Palette(_session.StagePreviewIndices(LevelConverter.ToNative(Drawable(level)), level.TemplatePyramid, _editor.Room)));
        _canvasLevel = level;
        _canvasRoom = _editor.Room;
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

    private Texture2D TileTexture(int mapId)
    {
        if (_tileTextures.TryGetValue(mapId, out var texture)) return texture;
        texture = new Texture2D(_device, 8, 8);
        texture.SetData(Palette(_session.TileIndices(_editor.Level.TemplatePyramid, mapId)));
        return _tileTextures[mapId] = texture;
    }

    private void DrawTitle(SpriteBatch batch)
    {
        var level = _editor.Level;
        string title = $"{level.Name}{(_editor.IsDirty ? " - UNSAVED" : "")}";
        _font.DrawString(batch, Fit(title, 34), 4, 4, Color.White);
        string room = $"ROOM {_editor.Room + 1}/{level.Rooms}  PYR {level.TemplatePyramid + 1:00}";
        _font.DrawString(batch, room, LogicalWidth - 4 - PixelFont.MeasureWidth(room), 4, Dim);
    }

    private void DrawOverlays(SpriteBatch batch)
    {
        var level = _editor.Level;
        if (_grid)
            for (int i = 1; i < 32; i++)
            {
                // Faint lines, a little stronger every four cells, so the tiles stay readable.
                batch.Draw(_font.Pixel, new Rectangle(Canvas.X + i * 8, Canvas.Y + 8, 1, 176), i % 4 == 0 ? GridMajorColor : GridColor);
                if (i < 23) batch.Draw(_font.Pixel, new Rectangle(Canvas.X, Canvas.Y + i * 8, 256, 1), (i - 1) % 4 == 0 ? GridMajorColor : GridColor);
            }
        foreach (var o in level.Objects.Where(o => o.Room == _editor.Room && o.Kind == ObjectKinds.Mummy))
            if (_mummyTexture(o.Variant) is { } mummy)
                batch.Draw(mummy, new Rectangle(Canvas.X + o.X, Canvas.Y + o.Y, 16, 16), Color.White);
        foreach (var door in level.Doors.Where(d => d.Room == _editor.Room))
        {
            var area = CellRect(door.Left, door.Top, LevelDoor.Width, LevelDoor.Height);
            Outline(batch, area, new Color(120, 200, 255));
            _font.DrawString(batch, door.Slot == EntrySlot ? "IN" : $"{door.Slot + 1}", area.X + 2, area.Y + 2, new Color(120, 200, 255));
            _font.DrawString(batch, $">{door.Destination:00}", area.X + 2, area.Y + 12, new Color(120, 200, 255));
        }
        foreach (var issue in _issues.Where(i => i.Room == _editor.Room && (i.CellX, i.CellY) != (0, 0)))
            Outline(batch, CellRect(issue.CellX, issue.CellY, 1, 1), issue.Severity == IssueSeverity.Error ? ErrorColor : WarningColor);
        if (_editor.SelectedObject is { } index && index < level.Objects.Length)
            foreach (var (x, y) in LevelEditor.Footprint(level.Objects[index])) Outline(batch, CellRect(x, y, 1, 1), Accent);
        if (_editor.SelectedDoor is { } slot && level.Doors.FirstOrDefault(d => d.Slot == slot) is { } selected)
            Outline(batch, CellRect(selected.Left, selected.Top, LevelDoor.Width, LevelDoor.Height), Accent);
        if (_editor.SelectionArea is { } selection)
            Outline(batch, CellRect(selection.X, selection.Y, selection.Width, selection.Height), Accent);
        if (_editor.Clipboard is { } clip && _hover is { } at && _editor.Tool == EditorTool.Select && !_editor.StrokeActive)
            Outline(batch, CellRect(at.X, at.Y, Math.Min(clip.Width, 32 - at.X), Math.Min(clip.Height, 22 - at.Y)), new Color(120, 230, 120) * 0.65f);
        if (_flash is { } flash) Outline(batch, CellRect(flash.X - 1, flash.Y - 1, 3, 3), ErrorColor);
        if (_hover is { } hover) Outline(batch, CellRect(hover.X, hover.Y, 1, 1), Color.White);
        Outline(batch, new Rectangle(Canvas.X - 1, Canvas.Y - 1, Canvas.Width + 2, Canvas.Height + 2), PanelBorder);
    }

    private void DrawPanel(SpriteBatch batch)
    {
        int x = PanelOrigin.X, y = PanelOrigin.Y;
        Box(batch, new Rectangle(x, y - 1, LogicalWidth - x - 4, Canvas.Height + 2));
        x += 3; y += 3;
        _font.DrawString(batch, "TOOLS", x, y, Dim); y += 10;
        foreach (var (tool, label) in new[] { (EditorTool.Paint, "1 PAINT"), (EditorTool.Erase, "2 ERASE"), (EditorTool.Place, "3 PLACE"), (EditorTool.Select, "4 SELECT"), (EditorTool.Fill, "5 FILL") })
        {
            var t = tool;
            Row(batch, x, y, label, _editor.Tool == tool, () => SetTool(t));
            y += 10;
        }
        y += 4;
        if (_editor.Tool == EditorTool.Place)
        {
            _font.DrawString(batch, "OBJECTS", x, y, Dim); y += 10;
            foreach (string kind in _editor.PlaceableKinds)
            {
                string k = kind;
                Row(batch, x, y, KindLabel(kind), _editor.PlaceKind == kind, () => _editor.PlaceKind = k);
                y += 10;
            }
        }
        else
        {
            _font.DrawString(batch, $"TILES  {_editor.PaintTile:X2}", x, y, Dim); y += 10;
            // Tiles at double size, three to a row, when they fit above the selection details; otherwise actual size.
            int big = (_palette.Count + 2) / 3 * TileCellLarge;
            bool large = y + big <= PanelOrigin.Y + SelectionTop - 2;
            int size = large ? 16 : 8, cell = large ? TileCellLarge : 11, columns = large ? 3 : 6;
            for (int i = 0; i < _palette.Count; i++)
            {
                int id = _palette[i];
                var area = new Rectangle(x + i % columns * cell, y + i / columns * cell, size + 2, size + 2);
                batch.Draw(TileTexture(id), new Rectangle(area.X + 1, area.Y + 1, size, size), Color.White);
                Outline(batch, area, _editor.PaintTile == id ? Accent : PanelBorder);
                _panelHits.Add((area, () => { _editor.PaintTile = (byte)id; _editor.Tool = EditorTool.Paint; }));
            }
            // Draw the selected frame last, so a neighbour's frame does not cover it.
            if (_palette.ToList().IndexOf(_editor.PaintTile) is >= 0 and var chosen)
                Outline(batch, new Rectangle(x + chosen % columns * cell, y + chosen / columns * cell, size + 2, size + 2), Accent);
            y += (_palette.Count + columns - 1) / columns * cell + 2;
        }
        y = Math.Max(y + 4, PanelOrigin.Y + SelectionTop);
        DrawSelection(batch, x, y);
    }

    /// <summary>Where the selection details start in the side panel, and the double-size tile cell.</summary>
    private const int SelectionTop = 150, TileCellLarge = 17;

    private void DrawSelection(SpriteBatch batch, int x, int y)
    {
        var level = _editor.Level;
        if (_editor.SelectedObject is { } index && index < level.Objects.Length)
        {
            var o = level.Objects[index];
            _font.DrawString(batch, KindLabel(o.Kind), x, y, Accent);
            _font.DrawString(batch, LevelEditor.DescribeVariant(o.Kind, o.Variant), x, y + 10, Color.White);
            _font.DrawString(batch, ", . CHANGE", x, y + 20, Dim);
        }
        else if (_editor.SelectedDoor is { } slot && level.Doors.FirstOrDefault(d => d.Slot == slot) is { } door)
        {
            _font.DrawString(batch, slot == EntrySlot ? "ENTRY DOOR" : $"EXIT DOOR {slot + 1}", x, y, Accent);
            _font.DrawString(batch, $"GOES TO {door.Destination:00}", x, y + 10, Color.White);
            _font.DrawString(batch, $"DIRECTION {door.Direction}", x, y + 20, Color.White);
            _font.DrawString(batch, ",. D CHANGE", x, y + 30, Dim);
        }
        else if (_editor.SelectionArea is { } area)
        {
            _font.DrawString(batch, $"AREA {area.Width}X{area.Height}", x, y, Accent);
            _font.DrawString(batch, "CTRL+C COPY", x, y + 10, Dim);
            _font.DrawString(batch, "DEL CLEAR", x, y + 20, Dim);
        }
    }

    private void DrawFooter(SpriteBatch batch)
    {
        int y = Canvas.Bottom + 4;
        foreach (string line in Wrap(_message, FooterChars, 2)) { _font.DrawString(batch, line, 4, y, Color.White); y += 9; }
        y += 1;
        int errors = _issues.Count(i => i.Severity == IssueSeverity.Error), warnings = _issues.Count - errors;
        string summary = _issues.Count == 0 ? "READY TO TEST: F5" : $"{errors} ERROR(S)  {warnings} WARNING(S)  N: NEXT";
        _font.DrawString(batch, summary, 4, y, errors > 0 ? ErrorColor : _issues.Count > 0 ? WarningColor : new Color(120, 230, 120));
        y += 10;
        int bottom = LogicalHeight - 11; // the key line
        foreach (var issue in _issues)
        {
            var lines = Wrap($"R{issue.Room + 1} {issue.Message}", FooterChars, 2);
            if (y + lines.Count * 9 > bottom) break;
            foreach (string line in lines) { _font.DrawString(batch, line, 4, y, issue.Severity == IssueSeverity.Error ? ErrorColor : WarningColor); y += 9; }
        }
        DrawCommandBar(batch, LogicalHeight - 11);
    }

    /// <summary>The bottom line: clickable buttons for what otherwise needs a shortcut, so loading a level is visible.</summary>
    private void DrawCommandBar(SpriteBatch batch, int y)
    {
        var commands = new (string Label, Action Click)[]
        {
            ("LEVELS", OpenBrowser),
            ("SAVE", Save),
            ("NEW", () => Guard("start a new level", () => { Replace(BlankLevel(), null); Say("New blank level."); })),
            ("MAP", OpenMap),
            ("TEST", RequestTest),
            ("KEYS", () => _help = !_help),
            ("MENU", LeaveEditor),
        };
        int x = 4;
        foreach (var (label, click) in commands)
        {
            var area = new Rectangle(x, y, PixelFont.MeasureWidth(label) + 7, 10);
            Box(batch, area);
            _font.DrawString(batch, label, area.X + 4, area.Y + 2, label == "LEVELS" ? Accent : Color.White);
            _panelHits.Add((area, click));
            x = area.Right + 3;
        }
    }

    private void DrawHelp(SpriteBatch batch)
    {
        string[] lines =
        [
            "LEVEL EDITOR KEYS", "",
            "1-5        PAINT ERASE PLACE SELECT FILL",
            "MOUSE      LEFT USES TOOL, RIGHT ERASES",
            "TAB/WHEEL  NEXT TILE OR OBJECT",
            ", .        CHANGE SELECTED OBJECT/DOOR",
            "D          CHANGE DOOR DIRECTION",
            "DEL        DELETE SELECTION OR AREA",
            "CTRL+C/V   COPY AREA / PASTE AT MOUSE",
            "Q E / ARROWS  PREVIOUS / NEXT ROOM",
            "CTRL+INS/DEL  ADD / REMOVE ROOM",
            "PGUP PGDN  COPY ANOTHER PYRAMID",
            "CTRL+Z/Y   UNDO / REDO",
            "CTRL+S SAVE  CTRL+O LEVELS  CTRL+N NEW",
            "CTRL+K     CAMPAIGN   H  REACH HINTS",
            "M          LEVEL MAP: ALL ROOMS, GAME PYRAMIDS",
            "N          NEXT PROBLEM   G  GRID",
            "F5         TEST-PLAY (ESC RETURNS)",
            "ESC        BACK TO MENU",
            "PAD  STICK MOVES, A TOOL, B ERASE, X TOOL",
            "     LB RB TILE, Y UNDO, START TEST, BACK LEVELS",
            "     L-STICK CLICK LEVEL MAP"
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

    private static Rectangle CellRect(int x, int y, int width, int height) =>
        new(Canvas.X + x * 8, Canvas.Y + y * 8, width * 8, height * 8);

    private static string KindLabel(string kind) => kind switch
    {
        ObjectKinds.RotatingDoor => "TURN DOOR",
        ObjectKinds.TrapWall => "TRAP WALL",
        LevelEditor.DoorKind => "EXIT DOOR",
        _ => kind.ToUpperInvariant()
    };

    private static string Fit(string text, int chars) => text.Length <= chars ? text : text[..(chars - 1)] + ".";

    /// <summary>The footer text fits left of the rooms box.</summary>
    private const int FooterChars = 43;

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
