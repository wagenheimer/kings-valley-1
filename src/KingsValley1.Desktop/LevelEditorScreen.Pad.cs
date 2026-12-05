using KingsValley1.Editor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace KingsValley1.Desktop;

/// <summary>
/// Gamepad parity: the stick or D-pad moves a cell cursor, A uses the tool, B erases, X changes tool,
/// LB/RB change tile or object, LT/RT change room, Y undoes, START test-plays and BACK opens the levels.
/// In dialogs, up/down move, A confirms and B cancels.
/// </summary>
internal sealed partial class LevelEditorScreen
{
    private const int RepeatDelay = 15, RepeatInterval = 5;
    private const float StickThreshold = 0.5f;

    private GamePadState _previousPad;
    private Point _padCursor = new(16, 11);
    private bool _padActive;
    private int _padHeld;
    private bool _padStroke;

    private void HandlePad()
    {
        var pad = GamePad.GetState(PlayerIndex.One);
        if (!pad.IsConnected) { _previousPad = pad; return; }
        var direction = Direction(pad);
        _padHeld = direction == Point.Zero ? 0 : _padHeld + 1;
        bool step = _padHeld == 1 || (_padHeld > RepeatDelay && (_padHeld - RepeatDelay) % RepeatInterval == 0);

        if (_modal != Modal.None) HandlePadDialog(pad, step ? direction : Point.Zero);
        else HandlePadCanvas(pad, step ? direction : Point.Zero);
        _previousPad = pad;
    }

    private bool PadPressed(GamePadState pad, Buttons button) => pad.IsButtonDown(button) && !_previousPad.IsButtonDown(button);

    private static Point Direction(GamePadState pad)
    {
        var stick = pad.ThumbSticks.Left;
        int x = pad.DPad.Left == ButtonState.Pressed || stick.X < -StickThreshold ? -1 : pad.DPad.Right == ButtonState.Pressed || stick.X > StickThreshold ? 1 : 0;
        // The stick's Y axis points up.
        int y = pad.DPad.Up == ButtonState.Pressed || stick.Y > StickThreshold ? -1 : pad.DPad.Down == ButtonState.Pressed || stick.Y < -StickThreshold ? 1 : 0;
        return new Point(x, y);
    }

    private void HandlePadDialog(GamePadState pad, Point move)
    {
        switch (_modal)
        {
            case Modal.Browser:
                if (move.Y != 0) MoveBrowser(move.Y * (_cardView ? CardColumns : 1));
                if (move.X != 0 && _cardView) MoveBrowser(move.X);
                if (PadPressed(pad, Buttons.X)) ToggleBrowserView();
                if (PadPressed(pad, Buttons.A) || PadPressed(pad, Buttons.Start)) ActivateHighlighted();
                else if (PadPressed(pad, Buttons.B) || PadPressed(pad, Buttons.Back)) CloseBrowser();
                break;
            case Modal.Campaign:
                if (move.Y != 0) MoveCampaignCursor(move.Y, pad.IsButtonDown(Buttons.RightShoulder));
                if (PadPressed(pad, Buttons.X)) AddCurrentLevelToCampaign();
                if (PadPressed(pad, Buttons.Start)) PlayCampaign(_campaign!);
                else if (PadPressed(pad, Buttons.B)) { _modal = Modal.None; Say("Campaign saved."); }
                break;
            case Modal.Map:
                if (PadPressed(pad, Buttons.LeftShoulder) || move.X < 0) PageMap(-1);
                if (PadPressed(pad, Buttons.RightShoulder) || move.X > 0) PageMap(1);
                if (PadPressed(pad, Buttons.A)) OpenMapPyramid();
                else if (PadPressed(pad, Buttons.B) || PadPressed(pad, Buttons.LeftStick)) CloseMap();
                break;
            case Modal.UnsavedPrompt:
                if (PadPressed(pad, Buttons.A)) PromptSave();
                else if (PadPressed(pad, Buttons.X)) PromptDiscard();
                else if (PadPressed(pad, Buttons.B)) PromptCancel();
                break;
        }
    }

    private void HandlePadCanvas(GamePadState pad, Point move)
    {
        if (move != Point.Zero)
        {
            _padActive = true;
            _padCursor = new Point(Math.Clamp(_padCursor.X + move.X, 0, 31), Math.Clamp(_padCursor.Y + move.Y, 1, 22));
            if (_editor.StrokeActive) _editor.PointerMove(_padCursor.X, _padCursor.Y);
        }
        if (_padActive) _hover = _padCursor;

        bool aDown = PadPressed(pad, Buttons.A), bDown = PadPressed(pad, Buttons.B);
        if ((aDown || bDown) && !_editor.StrokeActive)
        {
            _padActive = true;
            _editor.PointerDown(_padCursor.X, _padCursor.Y, alternate: bDown);
            _padStroke = true;
        }
        if (_padStroke && !pad.IsButtonDown(Buttons.A) && !pad.IsButtonDown(Buttons.B))
        {
            _padStroke = false;
            if (_editor.StrokeActive) { _editor.PointerUp(); Say(_editor.Status); }
        }
        if (_editor.StrokeActive) return;

        if (PadPressed(pad, Buttons.X)) SetTool((EditorTool)(((int)_editor.Tool + 1) % Enum.GetValues<EditorTool>().Length));
        if (PadPressed(pad, Buttons.LeftShoulder)) CycleChoice(-1);
        if (PadPressed(pad, Buttons.RightShoulder)) CycleChoice(1);
        if (PadPressed(pad, Buttons.LeftTrigger)) _editor.SetRoom(_editor.Room - 1);
        if (PadPressed(pad, Buttons.RightTrigger)) _editor.SetRoom(_editor.Room + 1);
        if (PadPressed(pad, Buttons.Y) && _editor.Undo()) Say(_editor.Status);
        if (PadPressed(pad, Buttons.Start)) RequestTest();
        if (PadPressed(pad, Buttons.Back)) OpenBrowser();
        if (PadPressed(pad, Buttons.LeftStick)) OpenMap();
    }

    /// <summary>Moving the mouse hands the cursor back to it.</summary>
    private void MouseTookOver(MouseState mouse)
    {
        if (mouse.X != _previousMouse.X || mouse.Y != _previousMouse.Y) _padActive = false;
    }
}
