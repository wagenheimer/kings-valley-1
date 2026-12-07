using KingsValley1.Editor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace KingsValley1.Desktop;

/// <summary>
/// The editor's workspace around the room, arranged like the King's Valley II editor: a toolbar with the file and
/// history commands, a toolbox (terrain or objects, palette, paint mode) on the left, an inspector with the rooms and
/// clipboard on the right, and a status line. Every command is a button; the keys stay as shortcuts.
/// </summary>
internal sealed partial class LevelEditorScreen
{
    private const int DockWidth = 106, DockTop = 40, DockBottom = 287, StatusY = 289;
    private static readonly Rectangle LeftDock = new(2, DockTop, DockWidth, DockBottom - DockTop);
    private Rectangle RightDock => new(LogicalWidth - 2 - DockWidth, DockTop, DockWidth, DockBottom - DockTop);
    private static readonly Color ButtonFill = new(26, 30, 62), ButtonHot = new(46, 52, 100), ButtonOff = new(18, 20, 36),
        SelectedFill = new(72, 60, 18), TestFill = new(25, 111, 57), SectionFill = new(34, 40, 82), SectionText = new(197, 215, 239),
        DoorColor = new(120, 200, 255);

    private Point _pointer = new(-1, -1);
    private bool _objectsCategory;

    private void DrawWorkspace(SpriteBatch batch)
    {
        DrawHeader(batch);
        DrawToolbar(batch);
        DrawDocumentLine(batch);
        DrawLeftDock(batch);
        DrawCanvasHeader(batch);
        DrawIssues(batch);
        DrawRightDock(batch);
        DrawStatusBar(batch);
    }

    // ---- Top: title, toolbar, document line ----

    private void DrawHeader(SpriteBatch batch)
    {
        _font.DrawString(batch, "KING'S VALLEY I", 4, 2, Accent);
        _font.DrawCentered(batch, "LEVEL EDITOR", LogicalWidth / 2, 2, Color.White);
        string edition = Fit(_session.EditionName.ToUpperInvariant(), 32);
        _font.DrawString(batch, edition, LogicalWidth - 4 - PixelFont.MeasureWidth(edition), 2, Dim);
    }

    private void DrawToolbar(SpriteBatch batch)
    {
        const int y = 12, height = 13;
        int x = 4;
        Rectangle Next(string label, int gap = 3)
        {
            var area = new Rectangle(x, y, PixelFont.MeasureWidth(label) + 10, height);
            x = area.Right + gap;
            return area;
        }
        Button(batch, Next("NEW"), "NEW", NewLevel);
        Button(batch, Next("OPEN"), "OPEN", OpenEditBrowser);
        Button(batch, Next("SAVE", 9), "SAVE", Save);
        Button(batch, Next("FROM GAME"), "FROM GAME", OpenGameBrowser);
        Button(batch, Next("UNDO"), "UNDO", () => { if (_editor.Undo()) Say(_editor.Status); }, enabled: _editor.History.CanUndo);
        Button(batch, Next("REDO"), "REDO", () => { if (_editor.Redo()) Say(_editor.Status); }, enabled: _editor.History.CanRedo);

        var test = new Rectangle(LogicalWidth - 4 - 42, y, 42, height);
        Button(batch, test, "TEST", RequestTest, fill: TestFill);
        var check = new Rectangle(test.X - 3 - 40, y, 40, height);
        Button(batch, check, "CHECK", JumpToNextIssue);
    }

    private void DrawDocumentLine(SpriteBatch batch)
    {
        const int y = 28;
        string name = Fit(_editor.Level.Name, 34);
        _font.DrawString(batch, name, 4, y + 2, Color.White);
        string state = _editor.IsDirty ? "/  UNSAVED CHANGES" : "/  SAVED";
        _font.DrawString(batch, state, 4 + PixelFont.MeasureWidth(name) + 8, y + 2, _editor.IsDirty ? Accent : Dim);

        var back = new Rectangle(LogicalWidth - 4 - 34, y, 34, 11);
        Button(batch, back, "BACK", LeaveEditor);
        var keys = new Rectangle(back.X - 3 - 34, y, 34, 11);
        Button(batch, keys, "KEYS", () => _help = !_help, selected: _help);
    }

    // ---- Left: toolbox ----

    private void DrawLeftDock(SpriteBatch batch)
    {
        Box(batch, LeftDock);
        int x = LeftDock.X + 4, width = LeftDock.Width - 8, half = width / 2 - 1;
        int y = Section(batch, LeftDock, LeftDock.Y + 3, "TOOLBOX");
        Button(batch, new Rectangle(x, y, half, 12), "TERRAIN", () => SetTool(EditorTool.Paint), selected: !_objectsCategory);
        Button(batch, new Rectangle(x + half + 2, y, half, 12), "OBJECTS", () => SetTool(EditorTool.Place), selected: _objectsCategory);
        y += 17;
        if (_objectsCategory) y = DrawObjectPalette(batch, x, y, width);
        else y = DrawTilePalette(batch, x, y, width);

        y = Section(batch, LeftDock, y + 4, "PAINT MODE");
        var modes = new (EditorTool Tool, string Label)[]
        {
            (EditorTool.Select, "SELECT"),
            (_objectsCategory ? EditorTool.Place : EditorTool.Paint, _objectsCategory ? "PLACE" : "BRUSH"),
            (EditorTool.Fill, "FILL"),
            (EditorTool.Erase, "ERASE"),
        };
        for (int i = 0; i < modes.Length; i++)
        {
            var (tool, label) = modes[i];
            var area = new Rectangle(x + i % 2 * (half + 2), y + i / 2 * 14, half, 12);
            Button(batch, area, label, () => SetTool(tool), selected: _editor.Tool == tool);
        }

        // Key hints fill what space the palette leaves.
        string[] hints = ["1-5  MODES", "TAB  NEXT ITEM", "RIGHT  ERASES", "F1   ALL KEYS"];
        int hintY = Math.Max(LeftDock.Bottom - 41, y + 30);
        foreach (string hint in hints)
        {
            if (hintY + PixelFont.GlyphHeight > LeftDock.Bottom - 2) break;
            _font.DrawString(batch, hint, x, hintY, Dim);
            hintY += 10;
        }
    }

    /// <summary>The terrain tiles at double size, four to a row; picking one switches to the brush.</summary>
    private int DrawTilePalette(SpriteBatch batch, int x, int y, int width)
    {
        y = Section(batch, LeftDock, y, $"TILES  {_editor.PaintTile:X2}");
        const int cell = 24, size = 16;
        int columns = width / cell;
        for (int i = 0; i < _palette.Count; i++)
        {
            int id = _palette[i];
            var area = new Rectangle(x + i % columns * cell, y + i / columns * cell, size + 4, size + 4);
            batch.Draw(_font.Pixel, area, Color.Black);
            batch.Draw(TileTexture(id), new Rectangle(area.X + 2, area.Y + 2, size, size), Color.White);
            bool chosen = _editor.PaintTile == id && !_objectsCategory;
            Outline(batch, area, chosen ? Accent : area.Contains(_pointer) ? Color.White : PanelBorder);
            _demoTargets["tile:" + id.ToString("X2")] = area;
            _panelHits.Add((area, () => { _editor.PaintTile = (byte)id; if (_editor.Tool is not (EditorTool.Paint or EditorTool.Fill)) SetTool(EditorTool.Paint); }));
        }
        return y + (_palette.Count + columns - 1) / columns * cell;
    }

    /// <summary>
    /// Every object the edition allows, one per row with its picture (in the variant it will be placed with);
    /// picking one switches to placing it.
    /// </summary>
    private int DrawObjectPalette(SpriteBatch batch, int x, int y, int width)
    {
        const int rowHeight = 18;
        foreach (string kind in _editor.PlaceableKinds)
        {
            string k = kind, label = KindLabel(kind);
            var area = new Rectangle(x, y, width, rowHeight);
            bool selected = _editor.PlaceKind == kind && _editor.Tool == EditorTool.Place, hot = area.Contains(_pointer);
            batch.Draw(_font.Pixel, area, selected ? SelectedFill : hot ? ButtonHot : ButtonFill);
            var icon = new Rectangle(area.X + 1, area.Y + 1, 26, rowHeight - 2);
            batch.Draw(_font.Pixel, icon, Color.Black);
            int variant = _editor.PlaceVariantFor(kind);
            DrawObjectIcon(batch, icon, kind, variant);
            Outline(batch, area, selected ? Accent : hot ? Color.White * 0.7f : PanelBorder);
            _font.DrawString(batch, Fit(label, CharsFor(area.Right - icon.Right - 6)), icon.Right + 4, area.Y + (rowHeight - PixelFont.GlyphHeight) / 2,
                selected ? Accent : Color.White);
            _panelHits.Add((area, () => { _editor.PlaceKind = k; _editor.ClearSelection(); SetTool(EditorTool.Place); }));
            _demoTargets.TryAdd("button:" + label, area);
            y += rowHeight;
        }
        return y;
    }

    // ---- Middle: room header and problems ----

    private void DrawCanvasHeader(SpriteBatch batch)
    {
        var level = _editor.Level;
        var view = ViewArea;
        var map = new Rectangle(view.Right - 30, 42, 30, 11);
        Button(batch, map, "MAP", OpenMap);
        var whole = new Rectangle(map.X - 3 - 40, 42, 40, 11);
        Button(batch, whole, "WHOLE", ToggleWholeLevel, selected: _wholeLevel);
        var grid = new Rectangle(whole.X - 3 - 30, 42, 30, 11);
        Button(batch, grid, "GRID", () => _grid = !_grid, selected: _grid);
        string where = _wholeLevel
            ? $"ALL {level.Rooms} ROOMS  PYRAMID {level.TemplatePyramid + 1:00}"
            : $"ROOM {_editor.Room + 1} OF {level.Rooms}  PYRAMID {level.TemplatePyramid + 1:00}";
        _font.DrawString(batch, Fit(where, CharsFor(grid.X - 4 - view.X)), view.X, 44, Dim);
    }

    private void DrawIssues(SpriteBatch batch)
    {
        var view = ViewArea;
        int y = view.Bottom + 3, chars = CharsFor(view.Width);
        int errors = _issues.Count(i => i.Severity == IssueSeverity.Error), warnings = _issues.Count - errors;
        string summary = _issues.Count == 0 ? "NO PROBLEMS: READY TO TEST" : $"{Counted(errors, "ERROR")}  {Counted(warnings, "WARNING")}  CLICK ONE TO SEE IT";
        _font.DrawString(batch, Fit(summary, chars), view.X, y, errors > 0 ? ErrorColor : _issues.Count > 0 ? WarningColor : new Color(120, 230, 120));
        y += 11;
        for (int i = 0; i < _issues.Count; i++)
        {
            var issue = _issues[i];
            var lines = Wrap($"R{issue.Room + 1} {issue.Message}", chars, 2);
            if (y + lines.Count * 9 > DockBottom + 1) break;
            // Each problem is a link: clicking it shows the room and flashes the cell, as NEXT PROBLEM does.
            var area = new Rectangle(view.X - 2, y - 1, view.Width + 4, lines.Count * 9);
            bool hovered = area.Contains(_pointer) && _modal == Modal.None;
            if (hovered || i == _issueCursor) batch.Draw(_font.Pixel, area, new Color(40, 40, 80));
            var color = issue.Severity == IssueSeverity.Error ? ErrorColor : WarningColor;
            foreach (string line in lines)
            {
                _font.DrawString(batch, line, view.X, y, hovered ? Color.White : color);
                y += 9;
            }
            int index = i;
            _panelHits.Add((area, () => JumpToIssue(index)));
        }
    }

    // ---- Right: inspector, rooms, clipboard, checks ----

    private void DrawRightDock(SpriteBatch batch)
    {
        Box(batch, RightDock);
        int x = RightDock.X + 4, width = RightDock.Width - 8;
        int y = Section(batch, RightDock, RightDock.Y + 3, "INSPECTOR");
        _font.DrawCentered(batch, ToolName(), RightDock.Center.X, y, Accent);
        DrawInspector(batch, x, y + 13, width);

        int roomsTop = RightDock.Y + 104;
        y = Section(batch, RightDock, roomsTop, "ROOMS");
        // Add and remove sit in the section bar, so the pictures get the space.
        var remove = new Rectangle(RightDock.Right - 4 - 12, roomsTop, 12, 10);
        var add = new Rectangle(remove.X - 2 - 12, roomsTop, 12, 10);
        Button(batch, add, "+", () => { _editor.AddRoom(); Say(_editor.Status); }, enabled: _editor.CanAddRoom);
        Button(batch, remove, "-", () => { _editor.RemoveRoom(); Say(_editor.Status); }, enabled: _editor.CanRemoveRoom);
        _demoTargets["button:ADD"] = add;
        _demoTargets["button:REMOVE"] = remove;
        y = DrawRooms(batch, x, y, width);
        int half = width / 2 - 1;

        y = Section(batch, RightDock, y + 1, "CLIPBOARD");
        Button(batch, new Rectangle(x, y, half, 12), "COPY", () => { _editor.Copy(); Say(_editor.Status); },
            enabled: _editor.SelectionArea != null || _editor.SelectedObject != null);
        Button(batch, new Rectangle(x + half + 2, y, half, 12), "PASTE", PasteHere, enabled: _editor.Clipboard != null);

        y = Section(batch, RightDock, y + 16, "CHECK");
        var next = new Rectangle(x, y, half, 12);
        var reach = new Rectangle(x + half + 2, y, half, 12);
        Button(batch, next, "PROBLEM", JumpToNextIssue, enabled: _issues.Count > 0);
        Button(batch, reach, "HINTS", RunReachabilityHints);
        _demoTargets["button:NEXT PROBLEM"] = next;
        _demoTargets["button:REACH HINTS"] = reach;
    }

    private string ToolName() => _editor.Tool switch
    {
        EditorTool.Paint => $"BRUSH  TILE {_editor.PaintTile:X2}",
        EditorTool.Place => "PLACE " + KindLabel(_editor.PlaceKind),
        EditorTool.Fill => $"FILL  TILE {_editor.PaintTile:X2}",
        EditorTool.Erase => "ERASE",
        _ => "SELECT"
    };

    /// <summary>What is selected, with buttons for what can be changed; with nothing selected, the level's counts.</summary>
    private void DrawInspector(SpriteBatch batch, int x, int y, int width)
    {
        var level = _editor.Level;
        int half = width / 2 - 1;
        if (_editor.SelectedObject is { } index && index < level.Objects.Length)
        {
            var o = level.Objects[index];
            var icon = new Rectangle(x + width - 34, y - 1, 34, 28);
            batch.Draw(_font.Pixel, icon, Color.Black);
            DrawObjectIcon(batch, icon, o.Kind, o.Variant);
            _font.DrawString(batch, KindLabel(o.Kind), x, y, Color.White);
            foreach (var (line, i) in Wrap(LevelEditor.DescribeVariant(o.Kind, o.Variant), CharsFor(width - 38), 2).Select((l, i) => (l, i)))
                _font.DrawString(batch, line, x, y + 10 + i * 9, Accent);
            DrawStepper(batch, x, y + 30, width);
            Button(batch, new Rectangle(x, y + 44, width, 12), "DELETE", () => { _editor.DeleteSelection(); Say(_editor.Status); });
        }
        else if (_editor.SelectedDoor is { } slot && level.Doors.FirstOrDefault(d => d.Slot == slot) is { } door)
        {
            _font.DrawString(batch, slot == EntrySlot ? "ENTRY DOOR" : $"EXIT DOOR {slot + 1}", x, y, Color.White);
            _font.DrawString(batch, $"GOES TO PYRAMID {door.Destination:00}", x, y + 10, Dim);
            DrawStepper(batch, x, y + 20, width);
            Button(batch, new Rectangle(x, y + 34, half, 12), $"DIR {door.Direction}".ToUpperInvariant(), () => { _editor.CycleDirection(1); Say(_editor.Status); });
            Button(batch, new Rectangle(x + half + 2, y + 34, half, 12), "DELETE", () => { _editor.DeleteSelection(); Say(_editor.Status); });
            // Every door opens as an exit once all the gems are taken, the one Vick came in through as well.
            _font.DrawString(batch, slot == EntrySlot ? "ALSO AN EXIT" : "OPENS: ALL GEMS", x, y + 50, Dim);
        }
        else if (_editor.SelectionArea is { } area)
        {
            _font.DrawString(batch, $"AREA {area.Width} X {area.Height}", x, y, Color.White);
            Button(batch, new Rectangle(x, y + 12, half, 12), "COPY", () => { _editor.Copy(); Say(_editor.Status); });
            Button(batch, new Rectangle(x + half + 2, y + 12, half, 12), "CLEAR", () => { _editor.DeleteSelection(); Say(_editor.Status); });
        }
        else if (_editor.Tool == EditorTool.Place) DrawPlaceInspector(batch, x, y, width);
        else
        {
            _font.DrawString(batch, Counted(level.Rooms, "ROOM"), x, y, Dim);
            _font.DrawString(batch, Counted(level.Objects.Count(o => o.Kind == ObjectKinds.Gem), "GEM"), x, y + 10, Dim);
            _font.DrawString(batch, Counted(level.Objects.Count(o => o.Kind == ObjectKinds.Mummy), "MUMMY", "MUMMIES"), x, y + 20, Dim);
            _font.DrawString(batch, Counted(level.Doors.Length, "DOOR"), x, y + 30, Dim);
            foreach (var (line, i) in Wrap(ToolHint(), CharsFor(width), 4).Select((l, i) => (l, i)))
                _font.DrawString(batch, line, x, y + 43 + i * 9, Color.White * 0.8f);
        }
    }

    /// <summary>What the next click puts down, with its picture and, where it has one, the choice of colour, type or direction.</summary>
    private void DrawPlaceInspector(SpriteBatch batch, int x, int y, int width)
    {
        string kind = _editor.PlaceKind;
        var icon = new Rectangle(x, y, width, 36);
        batch.Draw(_font.Pixel, icon, Color.Black);
        DrawObjectIcon(batch, icon, kind, _editor.PlaceVariant);
        Outline(batch, icon, PanelBorder);
        string describe = kind == LevelEditor.DoorKind ? "FIRST DOOR = IN" : LevelEditor.DescribeVariant(kind, _editor.PlaceVariant);
        if (describe.Length > 0) _font.DrawCentered(batch, Fit(describe, CharsFor(width)), x + width / 2, y + 39, Accent);
        if (LevelEditor.NextVariant(kind, _editor.PlaceVariant, 1) != _editor.PlaceVariant) DrawStepper(batch, x, y + 49, width);
        else foreach (var (line, i) in Wrap(ToolHint(), CharsFor(width), 3).Select((l, i) => (l, i)))
            _font.DrawString(batch, line, x, y + 50 + i * 9, Color.White * 0.8f);
    }

    /// <summary>"1 GEM", "2 GEMS", "0 MUMMIES".</summary>
    internal static string Counted(int count, string one, string? many = null) => $"{count} {(count == 1 ? one : many ?? one + "S")}";

    /// <summary>What a click does with the current tool, shown while nothing is selected.</summary>
    private string ToolHint() => _editor.Tool switch
    {
        EditorTool.Paint => "CLICK OR DRAG TO PAINT. RIGHT BUTTON ERASES.",
        EditorTool.Erase => "CLICK OR DRAG TO ERASE TILES AND OBJECTS.",
        EditorTool.Place => "CLICK A CELL TO ADD ONE. DRAG ONE TO MOVE IT.",
        EditorTool.Fill => "CLICK TO FILL AN AREA OF EQUAL TILES.",
        _ => "CLICK TO SELECT. DRAG TO MOVE, OR MARK AN AREA."
    };

    /// <summary>The variant (or a door's destination) stepper: previous and next.</summary>
    private void DrawStepper(SpriteBatch batch, int x, int y, int width)
    {
        int half = width / 2 - 1;
        Button(batch, new Rectangle(x, y, half, 12), "PREV", () => StepSelection(-1));
        Button(batch, new Rectangle(x + half + 2, y, half, 12), "NEXT", () => StepSelection(1));
    }

    // ---- Bottom: status ----

    private void DrawStatusBar(SpriteBatch batch)
    {
        var bar = new Rectangle(2, StatusY, LogicalWidth - 4, 10);
        batch.Draw(_font.Pixel, bar, SectionFill);
        string room = $"ROOM {_editor.Room + 1}/{_editor.Level.Rooms}";
        int right = bar.Right - 3 - PixelFont.MeasureWidth(room);
        _font.DrawString(batch, room, right, bar.Y + 2, SectionText);
        if (UnderPointer() is { } under)
        {
            right -= PixelFont.MeasureWidth(under) + 12;
            _font.DrawString(batch, under, right, bar.Y + 2, Accent);
        }
        _font.DrawString(batch, Fit(_message, CharsFor(right - bar.X - 14)), bar.X + 3, bar.Y + 2, Color.White);
    }

    /// <summary>The cell under the mouse or pad cursor and what is on it, such as "R2 12,9 GEM" or "R1 3,20 TILE 12".</summary>
    private string? UnderPointer()
    {
        var at = _pointerCell ?? (_hover is { } pad && _modal == Modal.None ? ((int Room, Point Cell)?)(_editor.Room, pad) : null);
        if (at is not { } cell) return null;
        var level = _editor.Level;
        int room = cell.Room, x = cell.Cell.X, y = cell.Cell.Y;
        string what;
        if (level.Objects.LastOrDefault(o => o.Room == room && LevelEditor.Footprint(o).Contains((x, y))) is { } o) what = KindLabel(o.Kind);
        else if (level.Doors.FirstOrDefault(d => d.Room == room && LevelEditor.Footprint(d).Contains((x, y))) is { } door)
            what = door.Slot == EntrySlot ? "ENTRY DOOR" : "EXIT DOOR";
        else
        {
            byte tile = y < TerrainGrid.Rows ? level.Terrain[room * LevelEditor.Columns + x, y] : (byte)0;
            what = tile == 0 ? "EMPTY" : $"TILE {tile:X2}";
        }
        return $"R{room + 1} {x},{y} {what}";
    }

    // ---- Controls ----

    private int Section(SpriteBatch batch, Rectangle dock, int y, string title)
    {
        batch.Draw(_font.Pixel, new Rectangle(dock.X + 2, y, dock.Width - 4, 10), SectionFill);
        _font.DrawString(batch, title, dock.X + 5, y + 2, SectionText);
        return y + 13;
    }

    private void Button(SpriteBatch batch, Rectangle area, string label, Action click, bool selected = false, bool enabled = true, Color? fill = null)
    {
        bool hot = enabled && area.Contains(_pointer);
        batch.Draw(_font.Pixel, area, !enabled ? ButtonOff : selected ? SelectedFill : hot ? ButtonHot : fill ?? ButtonFill);
        Outline(batch, area, selected ? Accent : hot ? Color.White * 0.7f : PanelBorder);
        var color = !enabled ? new Color(90, 90, 110) : selected ? Accent : Color.White;
        _font.DrawCentered(batch, Fit(label, CharsFor(area.Width - 4)), area.Center.X, area.Y + (area.Height - PixelFont.GlyphHeight) / 2, color);
        if (enabled) { _panelHits.Add((area, click)); _demoTargets.TryAdd("button:" + label, area); }
    }

    private void NewLevel() => Guard("start a new level", () => { Replace(BlankLevel(), null); Say("New blank level."); });
}
