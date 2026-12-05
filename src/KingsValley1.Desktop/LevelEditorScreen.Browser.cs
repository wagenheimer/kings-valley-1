using KingsValley1.Editor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace KingsValley1.Desktop;

/// <summary>
/// The level and campaign browser. In edit mode it opens documents; in play mode (CUSTOM LEVELS in the menu)
/// it plays the highlighted level or campaign.
/// </summary>
internal sealed partial class LevelEditorScreen
{
    private enum RowKind { NewLevel, NewCampaign, Campaign, Level, Pyramid }
    private sealed record BrowserRow(RowKind Kind, string Label, string Path);
    private sealed record BrowserEntry(CustomLevel? Level, Texture2D? Thumbnail, CustomCampaign? Campaign, string Detail);

    private const int BrowserRows = 17;

    private IReadOnlyList<BrowserRow> _rows = [];
    private int _browserCursor, _browserScroll;
    private bool _confirmDelete, _playMode;
    private readonly Dictionary<string, BrowserEntry> _entries = [];

    /// <summary>Raised with the levels to play in order, when the user plays a level or campaign from the browser.</summary>
    public event Action<IReadOnlyList<CustomLevel>, string>? PlayRequested;

    /// <summary>Shows the browser in play mode: ENTER plays, ESC leaves the screen.</summary>
    public void OpenPlayBrowser()
    {
        _playMode = true;
        OpenBrowser();
        Say("Pick a level or campaign to play. ENTER plays, ESC returns to the menu.");
    }

    private void OpenBrowser()
    {
        var rows = new List<BrowserRow>();
        if (!_playMode)
        {
            rows.Add(new(RowKind.NewLevel, "NEW BLANK LEVEL", ""));
            rows.Add(new(RowKind.NewCampaign, "NEW CAMPAIGN", ""));
        }
        rows.AddRange(_store.ListCampaigns().Select(c => new BrowserRow(RowKind.Campaign, "CAMPAIGN " + c.Campaign.Name, c.Path)));
        rows.AddRange(_store.List().Select(l => new BrowserRow(RowKind.Level, l.Name, l.Path)));
        if (!_playMode) // the game's own levels, opened as a copy
            rows.AddRange(Enumerable.Range(0, _session.PyramidCount).Select(p => new BrowserRow(RowKind.Pyramid, $"GAME PYRAMID {p + 1:00}", p.ToString(System.Globalization.CultureInfo.InvariantCulture))));
        _rows = rows;
        _browserCursor = Math.Clamp(_browserCursor, 0, Math.Max(0, rows.Count - 1));
        _confirmDelete = false;
        _modal = Modal.Browser;
    }

    private void CloseBrowser()
    {
        _modal = Modal.None;
        _confirmDelete = false;
        foreach (var entry in _entries.Values) entry.Thumbnail?.Dispose();
        _entries.Clear();
        if (_playMode) { _playMode = false; ExitRequested?.Invoke(); }
    }

    private BrowserRow? Highlighted => _browserCursor < _rows.Count ? _rows[_browserCursor] : null;

    private void HandleBrowserKeys(KeyboardState keys)
    {
        if (_confirmDelete)
        {
            if (Pressed(keys, Keys.Y)) DeleteHighlighted();
            else if (keys.GetPressedKeys().Any(k => !_previousKeys.IsKeyDown(k))) { _confirmDelete = false; Say("Kept it."); }
            return;
        }
        if (Pressed(keys, Keys.Up)) MoveBrowser(-1);
        if (Pressed(keys, Keys.Down)) MoveBrowser(1);
        if (Pressed(keys, Keys.PageUp)) MoveBrowser(-BrowserRows);
        if (Pressed(keys, Keys.PageDown)) MoveBrowser(BrowserRows);
        if (Pressed(keys, Keys.Enter) || Pressed(keys, Keys.F5)) ActivateHighlighted();
        if ((Pressed(keys, Keys.Delete) || Pressed(keys, Keys.Back)) && !_playMode && Highlighted is { Kind: RowKind.Level or RowKind.Campaign } row)
        {
            _confirmDelete = true;
            Say($"Delete {row.Label}? Y deletes, any other key keeps it.");
        }
        if (Pressed(keys, Keys.Escape)) CloseBrowser();
    }

    private void MoveBrowser(int delta)
    {
        if (_rows.Count == 0) return;
        _browserCursor = Math.Clamp(_browserCursor + delta, 0, _rows.Count - 1);
        if (_browserCursor < _browserScroll) _browserScroll = _browserCursor;
        if (_browserCursor >= _browserScroll + BrowserRows) _browserScroll = _browserCursor - BrowserRows + 1;
    }

    private void ActivateHighlighted()
    {
        if (Highlighted is not { } row) return;
        switch (row.Kind)
        {
            case RowKind.NewLevel:
                CloseBrowser();
                Guard("start a new level", () => { Replace(BlankLevel(), null); Say("New blank level. Paint walls and floors, then place gems and mummies."); });
                break;
            case RowKind.NewCampaign:
                CloseBrowser();
                OpenCampaign(NewCampaign(), null);
                break;
            case RowKind.Pyramid:
                CloseBrowser();
                OpenPyramid(PyramidOf(row));
                break;
            case RowKind.Campaign:
                var campaign = Entry(row).Campaign;
                if (campaign == null) { Say($"{row.Label} cannot be read."); return; }
                if (_playMode) PlayCampaign(campaign);
                else { CloseBrowser(); OpenCampaign(campaign, row.Path); }
                break;
            default:
                var level = Entry(row).Level;
                if (level == null) { Say($"{row.Label} cannot be read."); return; }
                if (!Compatible(level)) { Say($"{row.Label} belongs to another cartridge or disk."); return; }
                if (_playMode) { PlayLevels([level], level.Name); return; }
                CloseBrowser();
                Guard("open another level", () => { Replace(level, row.Path); Say($"Opened {level.Name}."); });
                break;
        }
    }

    private void DeleteHighlighted()
    {
        _confirmDelete = false;
        if (Highlighted is not { } row) return;
        try
        {
            if (row.Kind == RowKind.Campaign) _store.DeleteCampaign(row.Path);
            else
            {
                _store.Delete(row.Path);
                if (string.Equals(_path, row.Path, StringComparison.OrdinalIgnoreCase)) { _path = null; _editor.MarkUnsaved(); }
            }
            if (_entries.Remove(row.Path, out var cached)) cached.Thumbnail?.Dispose();
            Say($"Deleted {row.Label}.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Say("Delete failed: " + ex.Message);
        }
        OpenBrowser();
    }

    /// <summary>Plays levels in order. A single level ends the game when the player leaves it.</summary>
    private void PlayLevels(IReadOnlyList<CustomLevel> levels, string title)
    {
        var issues = levels.SelectMany((l, i) => LevelValidator.Validate(l, CampaignValidator.LevelContext(_context, levels.Count, i)))
            .Where(i => i.Severity == IssueSeverity.Error).ToList();
        if (issues.Count > 0) { Say($"Cannot play {title}: {issues[0].Message}"); return; }
        PlayRequested?.Invoke(levels, title);
    }

    private static int PyramidOf(BrowserRow row) => int.Parse(row.Path, System.Globalization.CultureInfo.InvariantCulture);

    private CustomLevel BlankLevel() =>
        LevelTemplates.Blank(Edition, _session.SourceSha1, _editor.Level.TemplatePyramid, _session.PyramidCount);

    private bool Compatible(CustomLevel level) =>
        level.SourceSha1 == _session.SourceSha1 && level.Edition == Edition
        && level.TemplatePyramid < _session.PyramidCount && level.Rooms <= CustomLevel.MaxRoomsFor(Edition);

    /// <summary>What a browser row holds, with a half-size picture of its (first) level, cached while the browser is open.</summary>
    private BrowserEntry Entry(BrowserRow row)
    {
        string key = row.Kind + "|" + row.Path;
        if (_entries.TryGetValue(key, out var cached)) return cached;
        CustomLevel? level = null;
        CustomCampaign? campaign = null;
        string detail = "";
        try
        {
            switch (row.Kind)
            {
                case RowKind.NewLevel: level = BlankLevel(); break;
                case RowKind.NewCampaign: detail = "AN ORDERED LIST OF LEVELS"; break;
                case RowKind.Pyramid: level = FromPyramid(PyramidOf(row)); detail = "THE GAME'S OWN LEVEL. ENTER OPENS A COPY"; break;
                case RowKind.Campaign:
                    campaign = _store.LoadCampaign(row.Path);
                    var levels = _store.LoadCampaignLevels(campaign);
                    level = levels.FirstOrDefault();
                    var issues = CampaignValidator.Validate(campaign, levels, _context);
                    detail = issues.FirstOrDefault(i => i.Severity == IssueSeverity.Error) is { } error ? error.Message : $"{levels.Count} LEVEL(S), READY TO PLAY";
                    break;
                default: level = _store.Load(row.Path); break;
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
        return _entries[key] = new BrowserEntry(level, Picture(level), campaign, detail);
    }

    private Texture2D? Picture(CustomLevel? level)
    {
        if (level == null || !Compatible(level)) return null;
        try
        {
            var texture = new Texture2D(_device, 256, 192);
            texture.SetData(Palette(_session.StagePreviewIndices(LevelConverter.ToNative(Drawable(level)), level.TemplatePyramid, 0)));
            return texture;
        }
        catch (InvalidDataException) { return null; }
    }

    private void DrawBrowser(SpriteBatch batch)
    {
        var area = new Rectangle(12, 18, LogicalWidth - 24, 236);
        batch.Draw(_font.Pixel, area, new Color(0, 0, 0, 235));
        Outline(batch, area, Accent);
        _font.DrawString(batch, _playMode ? "PLAY CUSTOM LEVELS" : "LEVELS AND CAMPAIGNS", area.X + 6, area.Y + 5, Accent);
        int x = area.X + 6, y = area.Y + 18;
        for (int index = _browserScroll; index < Math.Min(_rows.Count, _browserScroll + BrowserRows); index++)
        {
            var row = _rows[index];
            int r = index;
            var hit = new Rectangle(x - 2, y - 1, 162, 10);
            if (r == _browserCursor) batch.Draw(_font.Pixel, hit, new Color(60, 60, 120));
            var color = r == _browserCursor ? Accent : row.Kind switch
            {
                RowKind.NewLevel or RowKind.NewCampaign => new Color(120, 230, 120),
                RowKind.Pyramid => new Color(230, 190, 120),
                RowKind.Campaign => new Color(120, 200, 255),
                _ => Color.White
            };
            _font.DrawString(batch, Fit(row.Label, 26), x, y, color);
            _panelHits.Add((hit, () => { if (_browserCursor == r) ActivateHighlighted(); else _browserCursor = r; }));
            y += 11;
        }
        if (_rows.Count == 0) _font.DrawString(batch, "NOTHING SAVED YET", x, y + 4, Dim);
        if (Highlighted is { } highlighted) DrawBrowserDetails(batch, highlighted, area.X + 176, area.Y + 18);
        string keys = _playMode ? "ENTER PLAY  ESC MENU  2 CLICKS PLAY" : "ENTER OPEN  DEL DELETE  ESC CLOSE  2 CLICKS OPEN";
        _font.DrawString(batch, keys, area.X + 6, area.Bottom - 11, Dim);
    }

    private void DrawBrowserDetails(SpriteBatch batch, BrowserRow row, int x, int y)
    {
        Outline(batch, new Rectangle(x - 1, y - 1, 130, 98), PanelBorder);
        var entry = Entry(row);
        if (entry.Thumbnail != null) batch.Draw(entry.Thumbnail, new Rectangle(x, y, 128, 96), Color.White);
        else if (row.Kind != RowKind.NewCampaign)
            _font.DrawCentered(batch, entry.Level == null ? "CANNOT READ" : "OTHER CARTRIDGE", x + 64, y + 44, ErrorColor);
        y += 104;
        if (entry.Campaign is { } campaign)
        {
            _font.DrawString(batch, Fit(campaign.Name, 21), x, y, Color.White); y += 10;
        }
        else if (entry.Level is { } level)
        {
            _font.DrawString(batch, Fit(level.Name, 21), x, y, Color.White); y += 10;
            _font.DrawString(batch, $"{level.Rooms} ROOM(S)  PYR {level.TemplatePyramid + 1:00}", x, y, Dim); y += 10;
            _font.DrawString(batch, $"{level.Objects.Count(o => o.Kind == ObjectKinds.Gem)} GEMS  {level.Objects.Count(o => o.Kind == ObjectKinds.Mummy)} MUMMIES", x, y, Dim); y += 10;
        }
        var detail = Wrap(entry.Detail, 21, 3);
        for (int i = 0; i < detail.Count; i++) _font.DrawString(batch, detail[i], x, y + i * 10, Dim);
    }
}
