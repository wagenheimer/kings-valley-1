using KingsValley1.Editor;
using KingsValley1.Extraction.Presentation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace KingsValley1.Desktop;

/// <summary>
/// Desktop view of the level editor: translates mouse and keys into <see cref="LevelEditor"/> calls.
/// All editing rules live in KingsValley1.Editor; drawing is in LevelEditorScreen.Draw.cs.
/// </summary>
internal sealed partial class LevelEditorScreen : IDisposable
{
    // A desktop workspace in the King's Valley II editor's arrangement: toolbar on top, toolbox on the left,
    // inspector and rooms on the right, the room in the middle at native size, a status line at the bottom.
    // The layout is 300 logical pixels tall; its width follows the window's shape, so on a wide screen the docks
    // move to the edges and the level view between them grows.
    public const int LogicalHeight = 300, MinLogicalWidth = 480, MaxLogicalWidth = 800;
    private int _logicalWidth = MinLogicalWidth;
    private int LogicalWidth => _logicalWidth;

    private readonly RoomViewerSession _session;
    private readonly CustomLevelStore _store;
    private readonly ValidationContext _context;
    private readonly IReadOnlyList<int> _palette;
    private LevelEditor _editor;
    private string? _path;
    private IReadOnlyList<LevelIssue> _issues = [];
    private CustomLevel? _validated;
    private int _issueCursor = -1;
    private bool _grid = true;
    private string _message = "";
    private Point? _hover;
    private KeyboardState _previousKeys;
    private MouseState _previousMouse;
    private Rectangle _screen = new(0, 0, MinLogicalWidth, LogicalHeight);

    /// <summary>Raised with a valid native stage when the user asks to test-play.</summary>
    public event Action<CustomLevel>? TestRequested;
    /// <summary>Test-play from a cell: the level, the room, then the player sprite's top-left in room pixels.</summary>
    public event Action<CustomLevel, int, int, int>? TestFromRequested;
    public event Action? ExitRequested;

    public LevelEditorScreen(GraphicsDevice device, PixelFont font, RoomViewerSession session, string cacheRoot,
        Func<int, Texture2D?> mummyTexture)
    {
        _device = device;
        _font = font;
        _session = session;
        _mummyTexture = mummyTexture;
        _store = new CustomLevelStore(cacheRoot);
        _context = new ValidationContext(session.PyramidCount, session.DrawableTiles, session.MaxMummies);
        _palette = session.TerrainTiles;
        _editor = new LevelEditor(FromPyramid(0));
        _target = new RenderTarget2D(device, LogicalWidth, LogicalHeight);
        RestoredRecovery = TryRestoreRecovery();
        if (!RestoredRecovery) Say("Opened pyramid 01 as a new level. F1 shows the keys, CTRL+O the levels.");
    }

    public LevelEditor Editor => _editor;

    /// <summary>True when the editor reopened unsaved work from the last session instead of a fresh copy.</summary>
    public bool RestoredRecovery { get; }
    public string? Path => _path;

    private LevelEdition Edition => _session.IsExpanded ? LevelEdition.Expanded : LevelEdition.Cartridge;

    private CustomLevel FromPyramid(int pyramid) =>
        LevelConverter.FromNative(_session.OriginalStage(pyramid), Edition, _session.SourceSha1, pyramid);

    public void ShowMessage(string message) => Say(message);

    /// <summary>Takes the current keys and buttons as already handled, so a key that left another screen does not act here.</summary>
    public void ResyncInput()
    {
        _previousKeys = DemoInput.Keyboard();
        _previousMouse = DemoInput.Mouse();
    }

    public void Update(int backBufferWidth, int backBufferHeight)
    {
        var keys = DemoInput.Keyboard();
        var mouse = DemoInput.Mouse();
        Resize(backBufferWidth, backBufferHeight);
        if (_modal != Modal.None) HandleModalKeys(keys);
        else HandleKeys(keys);
        HandleMouse(mouse);
        HandlePad();
        _previousKeys = keys;
        _previousMouse = mouse;
        TickRecovery();
        if (!ReferenceEquals(_validated, _editor.Level))
        {
            _issues = WithHints(LevelValidator.Validate(_editor.Level, _context));
            _validated = _editor.Level;
        }
    }

    /// <summary>
    /// Where the logical frame is shown: as large as the window allows with the aspect ratio kept. A whole-number
    /// scale keeps pixels even, so it is used unless it would leave more than a tenth of the possible size unused.
    /// </summary>
    internal static Rectangle ScreenArea(int width, int height, int logicalWidth)
    {
        float fit = Math.Min(width / (float)logicalWidth, height / (float)LogicalHeight);
        float whole = MathF.Floor(fit);
        float scale = whole >= 1 && whole >= fit * 0.9f ? whole : Math.Max(fit, 0.25f);
        int w = (int)(logicalWidth * scale), h = (int)(LogicalHeight * scale);
        return new Rectangle((width - w) / 2, (height - h) / 2, w, h);
    }

    /// <summary>The logical width that matches the window's shape at 300 logical pixels tall, within the supported range.</summary>
    internal static int LogicalWidthFor(int width, int height) =>
        height <= 0 ? MinLogicalWidth : Math.Clamp((int)MathF.Round(LogicalHeight * width / (float)height), MinLogicalWidth, MaxLogicalWidth);

    private void Resize(int backBufferWidth, int backBufferHeight)
    {
        int logicalWidth = LogicalWidthFor(backBufferWidth, backBufferHeight);
        if (logicalWidth != _logicalWidth)
        {
            _logicalWidth = logicalWidth;
            _target.Dispose();
            _target = new RenderTarget2D(_device, logicalWidth, LogicalHeight);
        }
        _screen = ScreenArea(backBufferWidth, backBufferHeight, logicalWidth);
    }

    private Point ToLogical(int x, int y) => new(
        (int)MathF.Floor((x - _screen.X) * LogicalWidth / (float)_screen.Width),
        (int)MathF.Floor((y - _screen.Y) * LogicalHeight / (float)_screen.Height));

    private bool Pressed(KeyboardState keys, Keys key) => keys.IsKeyDown(key) && !_previousKeys.IsKeyDown(key);

    private void HandleKeys(KeyboardState keys)
    {
        bool ctrl = keys.IsKeyDown(Keys.LeftControl) || keys.IsKeyDown(Keys.RightControl);
        bool shift = keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift);
        if (ctrl)
        {
            if (Pressed(keys, Keys.Z)) { if (shift ? _editor.Redo() : _editor.Undo()) Say(_editor.Status); }
            if (Pressed(keys, Keys.Y) && _editor.Redo()) Say(_editor.Status);
            if (Pressed(keys, Keys.S)) Save();
            if (Pressed(keys, Keys.O)) OpenBrowser();
            if (Pressed(keys, Keys.N)) Guard("start a new level", () => { Replace(BlankLevel(), null); Say("New blank level."); });
            if (Pressed(keys, Keys.C)) { _editor.Copy(); Say(_editor.Status); }
            if (Pressed(keys, Keys.V)) PasteHere();
            if (Pressed(keys, Keys.Insert) || Pressed(keys, Keys.OemPlus) || Pressed(keys, Keys.Add)) { _editor.AddRoom(); Say(_editor.Status); }
            if (Pressed(keys, Keys.Delete) || Pressed(keys, Keys.OemMinus) || Pressed(keys, Keys.Subtract)) { _editor.RemoveRoom(); Say(_editor.Status); }
            return;
        }
        if (Pressed(keys, Keys.D1)) SetTool(EditorTool.Paint);
        if (Pressed(keys, Keys.D2)) SetTool(EditorTool.Erase);
        if (Pressed(keys, Keys.D3)) SetTool(EditorTool.Place);
        if (Pressed(keys, Keys.D4)) SetTool(EditorTool.Select);
        if (Pressed(keys, Keys.D5)) SetTool(EditorTool.Fill);
        if (Pressed(keys, Keys.D) && _editor.SelectedDoor != null) { _editor.CycleDirection(shift ? -1 : 1); Say(_editor.Status); }
        if (Pressed(keys, Keys.Tab)) CycleChoice(shift ? -1 : 1);
        if (Pressed(keys, Keys.Left) || Pressed(keys, Keys.Q)) _editor.SetRoom(_editor.Room - 1);
        if (Pressed(keys, Keys.Right) || Pressed(keys, Keys.E)) _editor.SetRoom(_editor.Room + 1);
        if (Pressed(keys, Keys.Delete) || Pressed(keys, Keys.Back)) { _editor.DeleteSelection(); Say(_editor.Status); }
        if (Pressed(keys, Keys.OemComma)) StepSelection(-1);
        if (Pressed(keys, Keys.OemPeriod)) StepSelection(1);
        if (Pressed(keys, Keys.G)) _grid = !_grid;
        if (Pressed(keys, Keys.Z)) ToggleWholeLevel();
        if (Pressed(keys, Keys.N)) JumpToNextIssue();
        if (Pressed(keys, Keys.H)) RunReachabilityHints();
        if (Pressed(keys, Keys.M)) OpenMap();
        if (Pressed(keys, Keys.F1)) _help = !_help;
        if (Pressed(keys, Keys.PageUp)) OpenPyramid(_editor.Level.TemplatePyramid - 1);
        if (Pressed(keys, Keys.PageDown)) OpenPyramid(_editor.Level.TemplatePyramid + 1);
        if (Pressed(keys, Keys.F5)) RequestTest();
        if (Pressed(keys, Keys.F6)) RequestTestFromCursor();
        if (Pressed(keys, Keys.Escape))
        {
            if (_help) _help = false;
            else if (_editor.SelectionArea != null || _editor.SelectedObject != null || _editor.SelectedDoor != null) _editor.ClearSelection();
            else LeaveEditor();
        }
    }

    private void LeaveEditor() => Guard("leave the editor", () => { _store.ClearRecovery(); ExitRequested?.Invoke(); });

    private void HandleMouse(MouseState mouse)
    {
        MouseTookOver(mouse);
        var logical = ToLogical(mouse.X, mouse.Y);
        _pointer = logical;
        _pointerCell = _modal == Modal.None ? CellAt(mouse.X, mouse.Y) : null;
        _hover = _pointerCell is { } under && under.Room == _editor.Room ? under.Cell : null;
        bool left = mouse.LeftButton == ButtonState.Pressed, right = mouse.RightButton == ButtonState.Pressed;
        bool leftDown = left && _previousMouse.LeftButton != ButtonState.Pressed;
        bool rightDown = right && _previousMouse.RightButton != ButtonState.Pressed;
        if (_modal == Modal.Browser)
        {
            HandleBrowserMouse(mouse, logical, left, leftDown);
            return;
        }
        if (_modal != Modal.None)
        {
            if (leftDown) ClickPanel(logical);
            return;
        }
        int wheel = mouse.ScrollWheelValue - _previousMouse.ScrollWheelValue;
        if (wheel != 0) CycleChoice(wheel > 0 ? -1 : 1);

        if (_editor.StrokeActive)
        {
            // A stroke stays in the room it started in; past its edge it follows along the nearest column.
            if (_pointerCell is { } at)
                _editor.PointerMove(at.Room == _editor.Room ? at.Cell.X : at.Room > _editor.Room ? 31 : 0, at.Cell.Y);
            if (!left && !right) { _editor.PointerUp(); Say(_editor.Status); }
            return;
        }
        if (!leftDown && !rightDown) return;
        if (_pointerCell is { } target)
        {
            if (target.Room != _editor.Room) { _editor.SetRoom(target.Room); _hover = target.Cell; }
            _editor.PointerDown(target.Cell.X, target.Cell.Y, alternate: rightDown);
        }
        else if (leftDown) ClickPanel(logical);
    }

    private void SetTool(EditorTool tool)
    {
        _editor.Tool = tool;
        if (tool == EditorTool.Place) _objectsCategory = true;
        else if (tool == EditorTool.Paint) _objectsCategory = false;
        Say(tool switch
        {
            EditorTool.Paint => "Paint: left button paints the chosen tile, right button erases.",
            EditorTool.Erase => "Erase: clears terrain and removes objects.",
            EditorTool.Place => "Place: click to add the chosen object. TAB or the wheel picks another.",
            EditorTool.Fill => "Fill: click to fill a region of equal tiles with the chosen tile.",
            _ => "Select: drag objects or doors, or drag on empty cells to select an area."
        });
    }

    private void CycleChoice(int delta)
    {
        if (_editor.Tool == EditorTool.Place)
        {
            var kinds = _editor.PlaceableKinds;
            int index = kinds.ToList().IndexOf(_editor.PlaceKind);
            _editor.PlaceKind = kinds[((index + delta) % kinds.Count + kinds.Count) % kinds.Count];
        }
        else if (_palette.Count > 0)
        {
            int index = _palette.ToList().IndexOf(_editor.PaintTile);
            _editor.PaintTile = (byte)_palette[((index + delta) % _palette.Count + _palette.Count) % _palette.Count];
            if (_editor.Tool is not (EditorTool.Paint or EditorTool.Fill)) _editor.Tool = EditorTool.Paint;
        }
    }

    private void StepSelection(int delta)
    {
        if (_editor.SelectedObject != null) _editor.CycleVariant(delta);
        else if (_editor.SelectedDoor != null) _editor.CycleDestination(delta, _session.PyramidCount);
        else if (_editor.Tool == EditorTool.Place) _editor.CyclePlaceVariant(delta);
        else return;
        Say(_editor.Status);
    }

    private void JumpToNextIssue()
    {
        if (_issues.Count == 0) { Say("No problems found."); return; }
        JumpToIssue((_issueCursor + 1) % _issues.Count);
    }

    /// <summary>Shows the room of a problem (in either view) and flashes its cell.</summary>
    private void JumpToIssue(int index)
    {
        if (index < 0 || index >= _issues.Count) return;
        _issueCursor = index;
        var issue = _issues[_issueCursor];
        _editor.SetRoom(issue.Room);
        _hover = new Point(issue.CellX, issue.CellY);
        _flash = new Point(issue.CellX, issue.CellY);
        Say($"{_issueCursor + 1}/{_issues.Count}: {issue.Message}");
    }

    private void RequestTest()
    {
        if (LevelValidator.HasErrors(_issues))
        {
            Say("Fix the errors before testing. N jumps to the next one.");
            return;
        }
        TestRequested?.Invoke(_editor.Level);
    }

    /// <summary>
    /// Test-play with the player standing in the cell under the mouse (or the pad cursor), to try a jump or a stair
    /// without walking there from the entry door. Losing a life restarts at the same place.
    /// </summary>
    private void RequestTestFromCursor()
    {
        var at = _pointerCell ?? (_hover is { } pad ? ((int Room, Point Cell)?)(_editor.Room, pad) : null);
        if (at is not { } cell) { Say("Point at a cell, then F6 tests from there."); return; }
        if (LevelValidator.HasErrors(_issues)) { Say("Fix the errors before testing. N jumps to the next one."); return; }
        TestFromCursor(cell.Room, cell.Cell);
    }

    /// <summary>The player is two cells tall: its feet go in the cell, its head in the one above.</summary>
    internal void TestFromCursor(int room, Point cell) =>
        TestFromRequested?.Invoke(_editor.Level, room, cell.X * 8, (cell.Y - 1) * 8);

    private void Save()
    {
        try
        {
            _path = _store.Save(_editor.Level, _path);
            _editor.MarkSaved();
            _store.ClearRecovery();
            _recovered = null;
            Say("Saved " + System.IO.Path.GetFileName(_path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Say("Save failed: " + ex.Message);
        }
    }

    /// <summary>Pastes at the cell under the mouse, or over the selected area when the mouse is elsewhere.</summary>
    private void PasteHere()
    {
        var at = _hover ?? (_editor.SelectionArea is { } area ? new Point(area.X, area.Y) : (Point?)null);
        if (_editor.Clipboard == null) Say("Nothing copied yet. Select an area and press CTRL+C.");
        else if (at is not { } cell || !_editor.Paste(cell.X, cell.Y)) Say("Point at a cell in the room to paste.");
        else Say(_editor.Status);
    }

    private void OpenPyramid(int pyramid)
    {
        if (pyramid < 0 || pyramid >= _session.PyramidCount) return;
        Guard("open another pyramid", () =>
        {
            Replace(FromPyramid(pyramid), null);
            Say($"Opened pyramid {pyramid + 1:00} as a new level. CTRL+S saves a copy.");
        });
    }

    private void Replace(CustomLevel level, string? path, bool keepRecovery = false)
    {
        if (!keepRecovery) { _store.ClearRecovery(); _recovered = null; }
        var tool = _editor.Tool;
        byte tile = _editor.PaintTile;
        _editor = new LevelEditor(level) { Tool = tool, PaintTile = tile };
        _path = path;
        _issueCursor = -1;
    }

    private void Say(string message) => _message = message;

    public void Dispose()
    {
        _target.Dispose();
        ReleaseRoomTextures();
        foreach (var texture in _tileTextures.Values) texture.Dispose();
        foreach (var entry in _entries.Values) DisposeEntry(entry);
        foreach (var picture in _pictures.Values) picture?.Dispose();
        ReleaseMapRooms();
    }
}
