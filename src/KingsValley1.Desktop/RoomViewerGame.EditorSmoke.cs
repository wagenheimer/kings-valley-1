using KingsValley1.Editor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace KingsValley1.Desktop;

/// <summary>
/// <c>--editor-smoke &lt;new directory&gt;</c>: a scripted editor session on the player's own extraction.
/// It edits a copy of pyramid 01, test-plays it, pastes an area, builds a blank two-room level, opens the
/// level browser and the unsaved-changes prompt, and writes BMP captures plus a summary. Levels and the
/// recovery copy go to a user-data folder inside the smoke directory, never the player's level folder.
/// </summary>
internal sealed partial class RoomViewerGame
{
    private readonly string? _editorSmoke;
    private int _smokeFrame;
    private string? _smokeCapture;
    private readonly List<string> _smokeLog = [];

    private void StepEditorSmoke()
    {
        _smokeFrame++;
        if (_editorScreen == null) return;
        var editor = _editorScreen.Editor;
        switch (_smokeFrame)
        {
            case 20: _smokeCapture = "editor-01-opened"; break;
            case 30:
                editor.Tool = EditorTool.Paint;
                editor.PointerDown(3, 9);
                for (int x = 4; x <= 12; x++) editor.PointerMove(x, 9);
                editor.PointerUp();
                editor.Tool = EditorTool.Place;
                editor.PlaceKind = ObjectKinds.Gem;
                editor.PointerDown(8, 8); editor.PointerUp();
                editor.CycleVariant(1);
                editor.PlaceKind = ObjectKinds.Mummy;
                editor.PointerDown(20, 4); editor.PointerUp();
                editor.Tool = EditorTool.Select;
                editor.PointerDown(8, 8); editor.PointerUp();
                Log($"After edits: {editor.History.UndoCount} undo steps, dirty={editor.IsDirty}, objects={editor.Level.Objects.Length}");
                break;
            case 40: _smokeCapture = "editor-02-edited"; break;
            case 50:
                editor.Undo();
                Log($"Undo -> {editor.Level.Objects.Length} objects, redo available={editor.History.CanRedo}");
                editor.Redo();
                break;
            case 60:
                Log("Test-play requested");
                StartTest(editor.Level);
                Log($"Test-play active={_testPlaying}, pyramid={_session!.Pyramid + 1}, custom={_session.UsesCustomStage}");
                break;
            case 200: _smokeCapture = "editor-03-testplay"; break;
            case 210:
                EndTest("Back from test-play.");
                Log($"Returned: active={_testPlaying}, custom={_session!.UsesCustomStage}, objects kept={editor.Level.Objects.Length}, dirty={editor.IsDirty}");
                break;
            case 212:
                _editorScreen.TestFromCursor(0, new Point(5, 8)); // on the floor painted at row 9
                Log($"Test from cursor: active={_testPlaying}, room={_session!.Room}, player={_session.Player?.X},{_session.Player?.Y}");
                break;
            case 224: _smokeCapture = "editor-03b-test-from-cursor"; break;
            case 226: EndTest("Back from testing at the cursor."); break;
            case 230: _smokeCapture = "editor-04-returned"; break;
            case 240:
                editor.Tool = EditorTool.Select;
                editor.ClearSelection();
                editor.PointerDown(2, 15); editor.PointerMove(9, 19); editor.PointerUp();
                editor.Copy();
                editor.Paste(20, 15);
                Log($"Area paste: {editor.Status}, selection={editor.SelectionArea}");
                break;
            case 250: _smokeCapture = "editor-05-area-paste"; break;
            case 260:
                _editorScreen.SmokeCommand("save");
                _editorScreen.SmokeCommand("new-blank");
                editor = _editorScreen.Editor;
                editor.Tool = EditorTool.Paint;
                editor.PaintTile = LevelTemplates.Brick;
                editor.PointerDown(8, 16);
                for (int x = 9; x <= 23; x++) editor.PointerMove(x, 16);
                editor.PointerUp();
                editor.Tool = EditorTool.Place;
                editor.PlaceKind = ObjectKinds.Gem;
                editor.PointerDown(15, 14); editor.PointerUp();
                editor.AddRoom();
                editor.PlaceKind = ObjectKinds.Mummy;
                editor.PointerDown(16, 18); editor.PointerUp();
                editor.SetRoom(0);
                Log($"Blank level: rooms={editor.Level.Rooms}, objects={editor.Level.Objects.Length}, can add={editor.CanAddRoom}");
                break;
            case 270: _smokeCapture = "editor-06-blank-two-rooms"; break;
            case 271: _editorScreen.SmokeCommand("whole"); break;
            case 272: _smokeCapture = "editor-06b-whole-view"; break;
            case 273: ResizeForSmoke(1920, 1080); break;
            case 275: _smokeCapture = "editor-06c-wide-whole-view"; break;
            case 276: _editorScreen.SmokeCommand("whole"); break;
            case 277: _smokeCapture = "editor-06d-wide-room-view"; break;
            case 278: ResizeForSmoke(1024, 848); break;
            case 280:
                _editorScreen.SmokeCommand("save");
                _editorScreen.SmokeCommand("browser");
                for (int i = 0; i < 4; i++) _editorScreen.SmokeCommand("browser-down"); // onto GAME PYRAMID 01
                Log("Browser opened");
                break;
            case 290: _smokeCapture = "editor-07-browser"; break;
            case 293: _editorScreen.SmokeCommand("browser-view"); Log("Browser card view"); break;
            case 296: _smokeCapture = "editor-07a-browser-cards"; break;
            case 300:
                _editorScreen.SmokeCommand("browser-view");
                _editorScreen.SmokeCommand("close-browser");
                _editorScreen.SmokeCommand("hints");
                Log("Reachability hints ran");
                break;
            case 302: _editorScreen.SmokeCommand("help"); break;
            case 303: _smokeCapture = "editor-07b-help"; break;
            case 304: _editorScreen.SmokeCommand("help"); break;
            case 305: _smokeCapture = "editor-08-hints"; break;
            case 306: _editorScreen.SmokeCommand("map"); break;
            case 307: _smokeCapture = "editor-08b-map"; break;
            case 308: _editorScreen.SmokeCommand("map-next"); _editorScreen.SmokeCommand("map-next"); break;
            case 309: _smokeCapture = "editor-08c-map-game-pyramid"; break;
            case 310:
                _editorScreen.SmokeCommand("map-close");
                break;
            case 320:
                _editorScreen.SmokeCommand("play-level");
                Log($"Custom play active={_customPlaying}, pyramid={_session!.Pyramid + 1}");
                break;
            case 460: _smokeCapture = "editor-10-custom-play"; break;
            case 470:
                EndTest("Back from the custom level.");
                Log($"Returned from custom play: active={_customPlaying}, custom={_session!.UsesCustomStage}");
                editor.Tool = EditorTool.Fill;
                editor.PaintTile = LevelTemplates.Brick;
                editor.PointerDown(5, 3); editor.PointerUp();
                _editorScreen.SmokeCommand("leave");
                Log($"Fill then leave: dirty={editor.IsDirty}");
                break;
            case 480: _smokeCapture = "editor-11-unsaved-prompt"; break;
            case 490:
                _editorScreen.SmokeCommand("flush-recovery");
                _editorScreen.SmokeCommand("cancel");
                _editorScreen.SmokeCommand("play-browser");
                Log($"Recovery copy written={File.Exists(Path.Combine(EditorDataRoot, "Levels", "Recovery", "recovery.kv1level"))}");
                Log($"Saved levels={Directory.GetFiles(Path.Combine(EditorDataRoot, "Levels"), "*.kv1level").Length}");
                break;
            case 500: _smokeCapture = "editor-12-play-browser"; break;
            case 510:
                File.WriteAllLines(Path.Combine(_editorSmoke!, "summary.txt"), _smokeLog);
                Exit();
                break;
        }
    }

    /// <summary>Changes the window size mid-script, to capture the editor on a wide screen.</summary>
    private void ResizeForSmoke(int width, int height)
    {
        _graphics.PreferredBackBufferWidth = width;
        _graphics.PreferredBackBufferHeight = height;
        _graphics.ApplyChanges();
        Log($"Window resized to {width}x{height}");
    }

    private void CaptureEditorSmoke(bool editorView)
    {
        if (_editorSmoke == null || _smokeCapture == null) return;
        Directory.CreateDirectory(_editorSmoke);
        string path = Path.Combine(_editorSmoke, _smokeCapture + ".bmp");
        if (editorView && _editorScreen != null)
        {
            _editorScreen.SaveFrame(path);
            if (_smokeCapture.Contains("browser") || _smokeCapture.Contains("view")) SaveWindowFrame(Path.Combine(_editorSmoke, _smokeCapture + "-window.bmp"));
        }
        else if (!editorView && _sceneTarget != null) WriteGpuFrame(path);
        else return;
        Log("Captured " + Path.GetFileName(path));
        _smokeCapture = null;
    }

    /// <summary>The whole window as presented, including the pictures drawn at window resolution.</summary>
    private void SaveWindowFrame(string path)
    {
        int width = GraphicsDevice.PresentationParameters.BackBufferWidth, height = GraphicsDevice.PresentationParameters.BackBufferHeight;
        var pixels = new Color[width * height];
        GraphicsDevice.GetBackBufferData(pixels);
        WriteBmp(path, pixels, width, height);
    }

    /// <summary>The smoke run keeps its levels and recovery copy in its own folder, never the player's.</summary>
    /// <remarks><c>KV1_USER_DATA</c> gives captures their own level folder too.</remarks>
    private string EditorDataRoot => _editorSmoke != null ? Path.Combine(_editorSmoke, "user-data")
        : Environment.GetEnvironmentVariable("KV1_USER_DATA") is { Length: > 0 } userData ? userData : _cacheRoot;

    /// <summary>D-pad or left stick moves and climbs, A jumps or uses the held tool, as the keyboard's arrows and space do.</summary>
    private static int PadGameInput(GamePadState pad)
    {
        var stick = pad.ThumbSticks.Left;
        bool up = pad.DPad.Up == ButtonState.Pressed || stick.Y > 0.5f, down = pad.DPad.Down == ButtonState.Pressed || stick.Y < -0.5f;
        bool left = pad.DPad.Left == ButtonState.Pressed || stick.X < -0.5f, right = pad.DPad.Right == ButtonState.Pressed || stick.X > 0.5f;
        return (up ? 1 : down ? 2 : 0) | (left ? 4 : right ? 8 : 0) | (pad.IsButtonDown(Buttons.A) ? 16 : 0);
    }

    private void Log(string line) => _smokeLog.Add($"frame {_smokeFrame:000}: {line}");

    internal static void WriteBmp(string path, Color[] pixels, int width, int height)
    {
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write((ushort)0x4D42); writer.Write(54 + width * height * 4); writer.Write(0); writer.Write(54);
        writer.Write(40); writer.Write(width); writer.Write(-height); writer.Write((ushort)1); writer.Write((ushort)32);
        writer.Write(0); writer.Write(width * height * 4); writer.Write(0); writer.Write(0); writer.Write(0); writer.Write(0);
        foreach (var pixel in pixels) { writer.Write(pixel.B); writer.Write(pixel.G); writer.Write(pixel.R); writer.Write(pixel.A); }
    }
}
