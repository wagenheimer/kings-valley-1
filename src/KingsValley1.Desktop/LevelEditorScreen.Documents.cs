using KingsValley1.Editor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace KingsValley1.Desktop;

/// <summary>Level browser, the unsaved-changes prompt and recovery autosave.</summary>
internal sealed partial class LevelEditorScreen
{
    private enum Modal { None, Browser, UnsavedPrompt }

    /// <summary>About fifteen seconds at the game's fixed 60 updates per second.</summary>
    private const int RecoveryIntervalFrames = 15 * 60;
    private const int BrowserRows = 17;

    private Modal _modal;
    private Action? _pendingAction;
    private string _pendingWhat = "";
    private IReadOnlyList<StoredLevel> _browserLevels = [];
    private int _browserCursor, _browserScroll;
    private bool _confirmDelete;
    private readonly Dictionary<string, (CustomLevel? Level, Texture2D? Thumbnail)> _thumbnails = [];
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

    // ---- Browser ----

    private void OpenBrowser()
    {
        _browserLevels = _store.List();
        _browserCursor = Math.Min(_browserCursor, _browserLevels.Count);
        _confirmDelete = false;
        _modal = Modal.Browser;
    }

    private void CloseBrowser()
    {
        _modal = Modal.None;
        _confirmDelete = false;
        foreach (var entry in _thumbnails.Values) entry.Thumbnail?.Dispose();
        _thumbnails.Clear();
    }

    private void HandleBrowserKeys(KeyboardState keys)
    {
        int count = _browserLevels.Count + 1; // row 0 is the blank level
        if (_confirmDelete)
        {
            if (Pressed(keys, Keys.Y)) DeleteHighlighted();
            else if (keys.GetPressedKeys().Any(k => !_previousKeys.IsKeyDown(k))) { _confirmDelete = false; Say("Kept the level."); }
            return;
        }
        if (Pressed(keys, Keys.Up)) MoveBrowser(-1, count);
        if (Pressed(keys, Keys.Down)) MoveBrowser(1, count);
        if (Pressed(keys, Keys.PageUp)) MoveBrowser(-BrowserRows, count);
        if (Pressed(keys, Keys.PageDown)) MoveBrowser(BrowserRows, count);
        if (Pressed(keys, Keys.Enter)) OpenHighlighted();
        if ((Pressed(keys, Keys.Delete) || Pressed(keys, Keys.Back)) && _browserCursor > 0)
        {
            _confirmDelete = true;
            Say($"Delete {_browserLevels[_browserCursor - 1].Name}? Y deletes, any other key keeps it.");
        }
        if (Pressed(keys, Keys.Escape)) CloseBrowser();
    }

    private void MoveBrowser(int delta, int count)
    {
        _browserCursor = Math.Clamp(_browserCursor + delta, 0, count - 1);
        if (_browserCursor < _browserScroll) _browserScroll = _browserCursor;
        if (_browserCursor >= _browserScroll + BrowserRows) _browserScroll = _browserCursor - BrowserRows + 1;
    }

    private void OpenHighlighted()
    {
        if (_browserCursor == 0)
        {
            CloseBrowser();
            Guard("start a new level", () =>
            {
                Replace(BlankLevel(), null);
                Say("New blank level. Paint walls and floors, then place gems and mummies.");
            });
            return;
        }
        var entry = _browserLevels[_browserCursor - 1];
        var (level, _) = Thumbnail(entry.Path);
        if (level == null) { Say($"{entry.Name} cannot be read."); return; }
        if (!Compatible(level)) { Say($"{entry.Name} belongs to another cartridge or disk."); return; }
        CloseBrowser();
        Guard("open another level", () =>
        {
            Replace(level, entry.Path);
            Say($"Opened {entry.Name}.");
        });
    }

    private void DeleteHighlighted()
    {
        _confirmDelete = false;
        var entry = _browserLevels[_browserCursor - 1];
        try
        {
            _store.Delete(entry.Path);
            if (_thumbnails.Remove(entry.Path, out var cached)) cached.Thumbnail?.Dispose();
            if (string.Equals(_path, entry.Path, StringComparison.OrdinalIgnoreCase)) { _path = null; _editor.MarkUnsaved(); }
            Say($"Deleted {entry.Name}.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Say("Delete failed: " + ex.Message);
        }
        _browserLevels = _store.List();
        _browserCursor = Math.Min(_browserCursor, _browserLevels.Count);
    }

    private CustomLevel BlankLevel() =>
        LevelTemplates.Blank(Edition, _session.SourceSha1, _editor.Level.TemplatePyramid, _session.PyramidCount);

    private bool Compatible(CustomLevel level) =>
        level.SourceSha1 == _session.SourceSha1 && level.Edition == Edition
        && level.TemplatePyramid < _session.PyramidCount && level.Rooms <= CustomLevel.MaxRoomsFor(Edition);

    /// <summary>The level behind a browser row and a half-size picture of its first room, cached while the browser is open.</summary>
    private (CustomLevel? Level, Texture2D? Thumbnail) Thumbnail(string key)
    {
        if (_thumbnails.TryGetValue(key, out var cached)) return cached;
        CustomLevel? level = null;
        Texture2D? texture = null;
        try
        {
            level = key.Length == 0 ? BlankLevel() : _store.Load(key);
            if (Compatible(level))
            {
                texture = new Texture2D(_device, 256, 192);
                texture.SetData(Palette(_session.StagePreviewIndices(LevelConverter.ToNative(Drawable(level)), level.TemplatePyramid, 0)));
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            texture?.Dispose();
            texture = null;
        }
        return _thumbnails[key] = (level, texture);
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
    }

    private void DrawBrowser(SpriteBatch batch)
    {
        var area = new Rectangle(12, 18, LogicalWidth - 24, 236);
        batch.Draw(_font.Pixel, area, new Color(0, 0, 0, 235));
        Outline(batch, area, Accent);
        _font.DrawString(batch, "LEVELS", area.X + 6, area.Y + 5, Accent);
        int x = area.X + 6, y = area.Y + 18;
        for (int row = _browserScroll; row < Math.Min(_browserLevels.Count + 1, _browserScroll + BrowserRows); row++)
        {
            string label = row == 0 ? "NEW BLANK LEVEL" : Fit(_browserLevels[row - 1].Name, 26);
            int r = row;
            var hit = new Rectangle(x - 2, y - 1, 162, 10);
            if (r == _browserCursor) batch.Draw(_font.Pixel, hit, new Color(60, 60, 120));
            _font.DrawString(batch, label, x, y, r == _browserCursor ? Accent : row == 0 ? new Color(120, 230, 120) : Color.White);
            _panelHits.Add((hit, () => { if (_browserCursor == r) OpenHighlighted(); else _browserCursor = r; }));
            y += 11;
        }
        if (_browserLevels.Count == 0)
            _font.DrawString(batch, "NO SAVED LEVELS YET", x, y + 4, Dim);
        DrawBrowserDetails(batch, area.X + 176, area.Y + 18);
        _font.DrawString(batch, "ENTER OPEN  DEL DELETE  ESC CLOSE  CLICK TWICE OPENS", area.X + 6, area.Bottom - 11, Dim);
    }

    private void DrawBrowserDetails(SpriteBatch batch, int x, int y)
    {
        var picture = new Rectangle(x, y, 128, 96);
        Outline(batch, new Rectangle(x - 1, y - 1, 130, 98), PanelBorder);
        string key = _browserCursor == 0 ? "" : _browserLevels[_browserCursor - 1].Path;
        var (level, thumbnail) = Thumbnail(key);
        if (thumbnail != null) batch.Draw(thumbnail, picture, Color.White);
        else _font.DrawCentered(batch, level == null ? "CANNOT READ" : "OTHER CARTRIDGE", x + 64, y + 44, ErrorColor);
        y += 104;
        if (level == null) return;
        _font.DrawString(batch, Fit(level.Name, 21), x, y, Color.White); y += 10;
        _font.DrawString(batch, $"{level.Rooms} ROOM(S)  PYR {level.TemplatePyramid + 1:00}", x, y, Dim); y += 10;
        _font.DrawString(batch, $"{level.Objects.Count(o => o.Kind == ObjectKinds.Gem)} GEMS  {level.Objects.Count(o => o.Kind == ObjectKinds.Mummy)} MUMMIES", x, y, Dim); y += 10;
        if (_browserCursor > 0)
            _font.DrawString(batch, _browserLevels[_browserCursor - 1].ModifiedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), x, y, Dim);
    }

    private void DrawPrompt(SpriteBatch batch)
    {
        var area = new Rectangle(52, 84, 240, 64);
        batch.Draw(_font.Pixel, area, new Color(0, 0, 0, 240));
        Outline(batch, area, Accent);
        _font.DrawCentered(batch, "UNSAVED CHANGES", area.Center.X, area.Y + 8, Accent);
        _font.DrawCentered(batch, Fit($"Save them before you {_pendingWhat}?", 38), area.Center.X, area.Y + 22, Color.White);
        int x = area.X + 18, y = area.Y + 42;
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
