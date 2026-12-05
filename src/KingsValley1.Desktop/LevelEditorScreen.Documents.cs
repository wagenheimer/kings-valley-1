using KingsValley1.Editor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace KingsValley1.Desktop;

/// <summary>Level browser, the unsaved-changes prompt and recovery autosave.</summary>
internal sealed partial class LevelEditorScreen
{
    private enum Modal { None, Browser, UnsavedPrompt, Campaign, Map }

    /// <summary>About fifteen seconds at the game's fixed 60 updates per second.</summary>
    private const int RecoveryIntervalFrames = 15 * 60;

    private Modal _modal;
    private Action? _pendingAction;
    private string _pendingWhat = "";
    private long _frames, _lastRecoveryFrame;
    private CustomLevel? _recovered;

    /// <summary>Runs <paramref name="action"/> now, or after the user saves or discards unsaved changes.</summary>
    private void Guard(string what, Action action)
    {
        if (!_editor.IsDirty) { action(); return; }
        _pendingAction = action;
        _pendingWhat = what;
        _modal = Modal.UnsavedPrompt;
    }

    private void HandleModalKeys(KeyboardState keys)
    {
        if (_modal == Modal.UnsavedPrompt) HandlePromptKeys(keys);
        else if (_modal == Modal.Campaign) HandleCampaignKeys(keys);
        else if (_modal == Modal.Map) HandleMapKeys(keys);
        else HandleBrowserKeys(keys);
    }

    private void HandlePromptKeys(KeyboardState keys)
    {
        if (Pressed(keys, Keys.S) || Pressed(keys, Keys.Enter)) PromptSave();
        else if (Pressed(keys, Keys.D)) PromptDiscard();
        else if (Pressed(keys, Keys.Escape) || Pressed(keys, Keys.C)) PromptCancel();
    }

    private void PromptSave()
    {
        Save();
        if (!_editor.IsDirty) RunPending();
    }

    private void PromptDiscard()
    {
        _store.ClearRecovery();
        _recovered = null;
        RunPending();
    }

    private void PromptCancel()
    {
        _modal = Modal.None;
        _pendingAction = null;
        Say("Kept editing.");
    }

    private void RunPending()
    {
        var action = _pendingAction;
        _pendingAction = null;
        _modal = Modal.None;
        action?.Invoke();
    }

    // ---- Recovery ----

    private void TickRecovery()
    {
        _frames++;
        if (_frames - _lastRecoveryFrame >= RecoveryIntervalFrames) FlushRecovery();
    }

    /// <summary>Writes unsaved work to the recovery file if it changed since the last write.</summary>
    public void FlushRecovery()
    {
        _lastRecoveryFrame = _frames;
        if (!_editor.IsDirty || ReferenceEquals(_editor.Level, _recovered)) return;
        try
        {
            _store.SaveRecovery(_editor.Level, _path);
            _recovered = _editor.Level;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Say("Recovery copy failed: " + ex.Message);
        }
    }

    /// <summary>Reopens work a crash or a closed window left unsaved.</summary>
    private bool TryRestoreRecovery()
    {
        if (_store.LoadRecovery() is not { } recovery) return false;
        if (!Compatible(recovery.Level)) return false;
        Replace(recovery.Level, recovery.SourcePath, keepRecovery: true);
        _editor.MarkUnsaved();
        _recovered = recovery.Level;
        Say("Recovered unsaved work. CTRL+S saves it, CTRL+O opens another level.");
        return true;
    }

    // ---- Drawing ----

    private void DrawModal(SpriteBatch batch)
    {
        if (_modal == Modal.Browser) DrawBrowser(batch);
        else if (_modal == Modal.UnsavedPrompt) DrawPrompt(batch);
        else if (_modal == Modal.Campaign) DrawCampaign(batch);
        else if (_modal == Modal.Map) DrawMap(batch);
    }

    private void DrawPrompt(SpriteBatch batch)
    {
        const int width = 280;
        var question = Wrap($"Save them before you {_pendingWhat}?", CharsFor(width - 16), 3);
        var area = new Rectangle((LogicalWidth - width) / 2, 84, width, 54 + question.Count * 10);
        batch.Draw(_font.Pixel, area, new Color(0, 0, 0, 240));
        Outline(batch, area, Accent);
        _font.DrawCentered(batch, "UNSAVED CHANGES", area.Center.X, area.Y + 8, Accent);
        for (int i = 0; i < question.Count; i++)
            _font.DrawCentered(batch, question[i], area.Center.X, area.Y + 22 + i * 10, Color.White);
        int x = area.X + 48, y = area.Bottom - 22; // the three buttons span 183 pixels
        foreach (var (label, action) in new (string, Action)[] { ("S SAVE", PromptSave), ("D DISCARD", PromptDiscard), ("ESC CANCEL", PromptCancel) })
        {
            var hit = new Rectangle(x - 3, y - 2, PixelFont.MeasureWidth(label) + 6, 11);
            Outline(batch, hit, PanelBorder);
            _font.DrawString(batch, label, x, y, Color.White);
            _panelHits.Add((hit, action));
            x += PixelFont.MeasureWidth(label) + 18;
        }
    }

    /// <summary>One pixel per two-by-two cell block, with gems, mummies and doors as dots. Click to change rooms.</summary>
    private void DrawMinimap(SpriteBatch batch)
    {
        var level = _editor.Level;
        var box = new Rectangle(266, Canvas.Bottom + 3, LogicalWidth - 270, 40);
        Box(batch, box);
        _font.DrawString(batch, "ROOMS", box.X + 3, box.Y + 3, Dim);
        for (int room = 0; room <= Math.Min(level.Rooms, CustomLevel.MaxRoomsFor(level.Edition) - 1); room++)
        {
            var frame = new Rectangle(box.X + 3 + room * 23, box.Y + 14, 18, 13);
            if (room == level.Rooms)
            {
                Outline(batch, frame, PanelBorder);
                _font.DrawCentered(batch, "+", frame.Center.X, frame.Y + 3, Dim);
                _panelHits.Add((frame, () => { _editor.AddRoom(); Say(_editor.Status); }));
                continue;
            }
            int r = room;
            batch.Draw(_font.Pixel, frame, Color.Black);
            for (int y = 1; y < 23; y += 2)
                for (int x = 0; x < 32; x += 2)
                    if (level.Terrain[r * 32 + x, y] != 0 || level.Terrain[r * 32 + x + 1, y] != 0 || (y < 22 && level.Terrain[r * 32 + x, y + 1] != 0))
                        batch.Draw(_font.Pixel, new Rectangle(frame.X + 1 + x / 2, frame.Y + 1 + y / 2, 1, 1), Dim);
            foreach (var o in level.Objects.Where(o => o.Room == r))
                batch.Draw(_font.Pixel, new Rectangle(frame.X + 1 + o.CellX / 2, frame.Y + 1 + o.CellY / 2, 1, 1),
                    o.Kind == ObjectKinds.Gem ? Accent : o.Kind == ObjectKinds.Mummy ? ErrorColor : Color.White);
            foreach (var d in level.Doors.Where(d => d.Room == r))
                batch.Draw(_font.Pixel, new Rectangle(frame.X + 1 + d.Left / 2, frame.Y + 1 + d.Top / 2, 2, 2), new Color(120, 200, 255));
            Outline(batch, frame, r == _editor.Room ? Accent : PanelBorder);
            _panelHits.Add((frame, () => _editor.SetRoom(r)));
        }
    }
}
