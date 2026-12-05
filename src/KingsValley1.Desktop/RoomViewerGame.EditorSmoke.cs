using KingsValley1.Editor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace KingsValley1.Desktop;

/// <summary>
/// <c>--editor-smoke &lt;new directory&gt;</c>: a scripted editor session on the player's own extraction.
/// It edits a copy of pyramid 01, test-plays it, returns and writes BMP captures plus a summary.
/// Nothing is saved to the level folder.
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
            case 230: _smokeCapture = "editor-04-returned"; break;
            case 240:
                File.WriteAllLines(Path.Combine(_editorSmoke!, "summary.txt"), _smokeLog);
                Exit();
                break;
        }
    }

    private void CaptureEditorSmoke(bool editorView)
    {
        if (_editorSmoke == null || _smokeCapture == null) return;
        Directory.CreateDirectory(_editorSmoke);
        string path = Path.Combine(_editorSmoke, _smokeCapture + ".bmp");
        if (editorView && _editorScreen != null) _editorScreen.SaveFrame(path);
        else if (!editorView && _sceneTarget != null) WriteGpuFrame(path);
        else return;
        Log("Captured " + Path.GetFileName(path));
        _smokeCapture = null;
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
