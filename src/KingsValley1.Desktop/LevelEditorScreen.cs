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
    public const int LogicalWidth = 344, LogicalHeight = 282;
    private static readonly Rectangle Canvas = new(4, 16, 256, 192);
    private static readonly Point PanelOrigin = new(266, 16);

    private readonly RoomViewerSession _session;
    private readonly CustomLevelStore _store;
    private readonly ValidationContext _context;
    private readonly IReadOnlyList<int> _palette;
    private LevelEditor _editor;
    private string? _path;
    private IReadOnlyList<LevelIssue> _issues = [];
    private CustomLevel? _validated;
    private int _issueCursor = -1, _browseCursor = -1;
    private bool _grid = true, _confirmDiscard;
    private string _message = "";
    private Point? _hover;
    private KeyboardState _previousKeys;
    private MouseState _previousMouse;
    private int _scale = 1;
    private Point _offset;

    /// <summary>Raised with a valid native stage when the user asks to test-play.</summary>
    public event Action<CustomLevel>? TestRequested;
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
        _canvas = new Texture2D(device, 256, 192);
        Say("Opened pyramid 01 as a new level. F1 shows the keys.");
    }

    public LevelEditor Editor => _editor;
    public string? Path => _path;

    private LevelEdition Edition => _session.IsExpanded ? LevelEdition.Expanded : LevelEdition.Cartridge;

    private CustomLevel FromPyramid(int pyramid) =>
        LevelConverter.FromNative(_session.OriginalStage(pyramid), Edition, _session.SourceSha1, pyramid);

    public void ShowMessage(string message) => Say(message);

    /// <summary>Takes the current keys and buttons as already handled, so a key that left another screen does not act here.</summary>
    public void ResyncInput()
    {
        _previousKeys = Keyboard.GetState();
        _previousMouse = Mouse.GetState();
    }

    public void Update(int backBufferWidth, int backBufferHeight)
    {
        var keys = Keyboard.GetState();
        var mouse = Mouse.GetState();
        _scale = Math.Max(1, Math.Min(backBufferWidth / LogicalWidth, backBufferHeight / LogicalHeight));
        _offset = new((backBufferWidth - LogicalWidth * _scale) / 2, (backBufferHeight - LogicalHeight * _scale) / 2);
        HandleKeys(keys);
        HandleMouse(mouse);
        _previousKeys = keys;
        _previousMouse = mouse;
        if (!ReferenceEquals(_validated, _editor.Level))
        {
            _issues = LevelValidator.Validate(_editor.Level, _context);
            _validated = _editor.Level;
        }
    }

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
            if (Pressed(keys, Keys.O)) OpenNextStored();
            return;
        }
        if (Pressed(keys, Keys.D1)) SetTool(EditorTool.Paint);
        if (Pressed(keys, Keys.D2)) SetTool(EditorTool.Erase);
        if (Pressed(keys, Keys.D3)) SetTool(EditorTool.Place);
        if (Pressed(keys, Keys.D4)) SetTool(EditorTool.Select);
        if (Pressed(keys, Keys.Tab)) CycleChoice(shift ? -1 : 1);
        if (Pressed(keys, Keys.Left) || Pressed(keys, Keys.Q)) _editor.SetRoom(_editor.Room - 1);
        if (Pressed(keys, Keys.Right) || Pressed(keys, Keys.E)) _editor.SetRoom(_editor.Room + 1);
        if (Pressed(keys, Keys.Delete) || Pressed(keys, Keys.Back)) { _editor.DeleteSelection(); Say(_editor.Status); }
        if (Pressed(keys, Keys.OemComma)) StepSelection(-1);
        if (Pressed(keys, Keys.OemPeriod)) StepSelection(1);
        if (Pressed(keys, Keys.G)) _grid = !_grid;
        if (Pressed(keys, Keys.N)) JumpToNextIssue();
        if (Pressed(keys, Keys.F1)) _help = !_help;
        if (Pressed(keys, Keys.PageUp)) OpenPyramid(_editor.Level.TemplatePyramid - 1);
        if (Pressed(keys, Keys.PageDown)) OpenPyramid(_editor.Level.TemplatePyramid + 1);
        if (Pressed(keys, Keys.F5)) RequestTest();
        if (Pressed(keys, Keys.Escape))
        {
            if (_help) _help = false;
            else if (ConfirmDiscard("Unsaved changes: press ESC again to leave")) ExitRequested?.Invoke();
        }
    }

    private void HandleMouse(MouseState mouse)
    {
        var logical = new Point((mouse.X - _offset.X) / _scale, (mouse.Y - _offset.Y) / _scale);
        _hover = Canvas.Contains(logical) ? new Point((logical.X - Canvas.X) / 8, (logical.Y - Canvas.Y) / 8) : null;
        bool left = mouse.LeftButton == ButtonState.Pressed, right = mouse.RightButton == ButtonState.Pressed;
        bool leftDown = left && _previousMouse.LeftButton != ButtonState.Pressed;
        bool rightDown = right && _previousMouse.RightButton != ButtonState.Pressed;
        int wheel = mouse.ScrollWheelValue - _previousMouse.ScrollWheelValue;
        if (wheel != 0) CycleChoice(wheel > 0 ? -1 : 1);

        if (_editor.StrokeActive)
        {
            if (_hover is { } cell) _editor.PointerMove(cell.X, cell.Y);
            if (!left && !right) { _editor.PointerUp(); Say(_editor.Status); }
            return;
        }
        if (!leftDown && !rightDown) return;
        if (_hover is { } target) { _editor.PointerDown(target.X, target.Y, alternate: rightDown); _confirmDiscard = false; }
        else if (leftDown) ClickPanel(logical);
    }

    private void SetTool(EditorTool tool)
    {
        _editor.Tool = tool;
        Say(tool switch
        {
            EditorTool.Paint => "Paint: left button paints the chosen tile, right button erases.",
            EditorTool.Erase => "Erase: clears terrain and removes objects.",
            EditorTool.Place => "Place: click to add the chosen object. TAB or the wheel picks another.",
            _ => "Select: click an object or door, drag to move it, DEL removes it."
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
            if (_editor.Tool != EditorTool.Paint) _editor.Tool = EditorTool.Paint;
        }
    }

    private void StepSelection(int delta)
    {
        if (_editor.SelectedObject != null) _editor.CycleVariant(delta);
        else if (_editor.SelectedDoor != null) _editor.CycleDestination(delta, _session.PyramidCount);
        else return;
        Say(_editor.Status);
    }

    private void JumpToNextIssue()
    {
        if (_issues.Count == 0) { Say("No problems found."); return; }
        _issueCursor = (_issueCursor + 1) % _issues.Count;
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

    private void Save()
    {
        try
        {
            _path = _store.Save(_editor.Level, _path);
            _editor.MarkSaved();
            Say("Saved " + System.IO.Path.GetFileName(_path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Say("Save failed: " + ex.Message);
        }
    }

    private void OpenNextStored()
    {
        if (!ConfirmDiscard("Unsaved changes: press CTRL+O again to discard them")) return;
        var levels = _store.List();
        if (levels.Count == 0) { Say("No saved levels yet. CTRL+S saves this one."); return; }
        _browseCursor = (_browseCursor + 1) % levels.Count;
        var entry = levels[_browseCursor];
        try
        {
            var level = _store.Load(entry.Path);
            if (level.SourceSha1 != _session.SourceSha1 || level.TemplatePyramid >= _session.PyramidCount
                || level.Terrain.Width != _session.OriginalStage(level.TemplatePyramid).Width)
            {
                Say($"{entry.Name} belongs to another cartridge or disk.");
                return;
            }
            Replace(level, entry.Path);
            Say($"Opened {entry.Name} ({_browseCursor + 1}/{levels.Count}).");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Say("Open failed: " + ex.Message);
        }
    }

    private void OpenPyramid(int pyramid)
    {
        if (pyramid < 0 || pyramid >= _session.PyramidCount) return;
        if (!ConfirmDiscard("Unsaved changes: press PAGE again to open another pyramid")) return;
        Replace(FromPyramid(pyramid), null);
        Say($"Opened pyramid {pyramid + 1:00} as a new level. CTRL+S saves a copy.");
    }

    private void Replace(CustomLevel level, string? path)
    {
        var tool = _editor.Tool;
        byte tile = _editor.PaintTile;
        _editor = new LevelEditor(level) { Tool = tool, PaintTile = tile };
        _path = path;
        _issueCursor = -1;
    }

    private bool ConfirmDiscard(string warning)
    {
        if (!_editor.IsDirty || _confirmDiscard) { _confirmDiscard = false; return true; }
        _confirmDiscard = true;
        Say(warning);
        return false;
    }

    private void Say(string message) => _message = message;

    public void Dispose()
    {
        _target.Dispose();
        _canvas.Dispose();
        foreach (var texture in _tileTextures.Values) texture.Dispose();
    }
}
