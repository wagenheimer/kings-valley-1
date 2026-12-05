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
    /// <summary>A row's contents. <c>Thumbnail</c> shows every room with the game's own artwork, reduced with averaging.</summary>
    private sealed record BrowserEntry(CustomLevel? Level, Texture2D? Thumbnail, CustomCampaign? Campaign, string Detail);

    private const int BrowserRows = 20;
    // Two large cards per row, so a whole level (every room side by side) stays readable, as in the KV2 browser.
    private const int CardColumns = 2, CardRows = 2, CardWidth = 212, CardHeight = 112, ThumbWidth = 204, ThumbHeight = 86;
    private const int ScrollbarWidth = 7;

    // Schematic colours, indexed by ThumbnailPixel.
    private static readonly Color[] SchematicColors =
    [
        Color.Transparent,          // outside
        new(14, 20, 34),            // empty
        new(111, 182, 216),         // stair
        new(200, 145, 60),          // diggable brick
        new(140, 150, 180),         // solid wall
        new(190, 120, 255),         // rotating door or trap wall
        new(155, 227, 123),         // knife or pickaxe
        new(255, 90, 90),           // mummy
        new(255, 211, 78),          // gem
        new(245, 245, 245),         // exit door
    ];

    private IReadOnlyList<BrowserRow> _rows = [];
    private int _browserCursor, _browserScroll;
    private bool _confirmDelete, _playMode, _cardView = true, _draggingScrollbar;
    private Rectangle _scrollTrack;
    private readonly Dictionary<string, BrowserEntry> _entries = [];
    private readonly Dictionary<string, Texture2D?> _pictures = [];

    /// <summary>Raised with the levels to play in order, when the user plays a level or campaign from the browser.</summary>
    public event Action<IReadOnlyList<CustomLevel>, string>? PlayRequested;

    /// <summary>Shows the browser in play mode: ENTER plays, ESC leaves the screen.</summary>
    public void OpenPlayBrowser()
    {
        _playMode = true;
        OpenBrowser();
        Say("Pick a level or campaign to play. ENTER plays, ESC returns to the menu.");
    }

    /// <summary>FROM GAME: the browser with the game's own pyramids highlighted, each opened as a copy.</summary>
    private void OpenGameBrowser()
    {
        OpenBrowser();
        int first = _rows.ToList().FindIndex(r => r.Kind == RowKind.Pyramid);
        if (first >= 0) { _browserCursor = first; KeepCursorVisible(); }
        Say("The game's own pyramids: ENTER opens a copy to edit.");
    }

    /// <summary>Shows the browser in edit mode, the editor's starting point: saved levels, the game's pyramids and new ones.</summary>
    public void OpenEditBrowser()
    {
        OpenBrowser();
        Say("Pick a level to edit: yours, a GAME PYRAMID (opens a copy) or a new one. ESC edits pyramid 01.");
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
        foreach (var entry in _entries.Values) DisposeEntry(entry);
        _entries.Clear();
        foreach (var picture in _pictures.Values) picture?.Dispose();
        _pictures.Clear();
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
        int step = _cardView ? CardColumns : 1, page = _cardView ? CardColumns * CardRows : BrowserRows;
        if (Pressed(keys, Keys.Up)) MoveBrowser(-step);
        if (Pressed(keys, Keys.Down)) MoveBrowser(step);
        if (_cardView && Pressed(keys, Keys.Left)) MoveBrowser(-1);
        if (_cardView && Pressed(keys, Keys.Right)) MoveBrowser(1);
        if (Pressed(keys, Keys.PageUp)) MoveBrowser(-page);
        if (Pressed(keys, Keys.PageDown)) MoveBrowser(page);
        if (Pressed(keys, Keys.V)) ToggleBrowserView();
        if (Pressed(keys, Keys.Enter) || Pressed(keys, Keys.F5)) ActivateHighlighted();
        if ((Pressed(keys, Keys.Delete) || Pressed(keys, Keys.Back)) && !_playMode && Highlighted is { Kind: RowKind.Level or RowKind.Campaign } row)
        {
            _confirmDelete = true;
            Say($"Delete {row.Label}? Y deletes, any other key keeps it.");
        }
        if (Pressed(keys, Keys.Escape)) CloseBrowser();
    }

    /// <summary>The wheel scrolls the list or the cards; the scrollbar can be clicked or dragged; other clicks pick rows.</summary>
    private void HandleBrowserMouse(MouseState mouse, Point logical, bool left, bool leftDown)
    {
        int wheel = mouse.ScrollWheelValue - _previousMouse.ScrollWheelValue;
        if (wheel != 0) ScrollBrowser(wheel > 0 ? -1 : 1);
        if (leftDown && _scrollTrack.Contains(logical)) _draggingScrollbar = true;
        if (_draggingScrollbar)
        {
            if (!left) { _draggingScrollbar = false; return; }
            var (lines, visible) = BrowserLines();
            float at = (logical.Y - _scrollTrack.Y) / (float)Math.Max(1, _scrollTrack.Height);
            _browserScroll = Math.Clamp((int)MathF.Round(at * lines - visible / 2f), 0, Math.Max(0, lines - visible));
            return;
        }
        if (leftDown) ClickPanel(logical);
    }

    /// <summary>How many list rows (or card rows) there are, and how many fit on screen.</summary>
    private (int Lines, int Visible) BrowserLines() => _cardView
        ? ((_rows.Count + CardColumns - 1) / CardColumns, CardRows)
        : (_rows.Count, BrowserRows);

    private void ScrollBrowser(int delta)
    {
        var (lines, visible) = BrowserLines();
        _browserScroll = Math.Clamp(_browserScroll + delta, 0, Math.Max(0, lines - visible));
    }

    private void DrawScrollbar(SpriteBatch batch, Rectangle track)
    {
        _scrollTrack = track;
        var (lines, visible) = BrowserLines();
        batch.Draw(_font.Pixel, track, new Color(20, 22, 44));
        Outline(batch, track, PanelBorder);
        if (lines <= visible) return;
        int height = Math.Max(10, track.Height * visible / lines);
        int y = track.Y + (track.Height - height) * _browserScroll / Math.Max(1, lines - visible);
        var thumb = new Rectangle(track.X + 1, y, track.Width - 2, height);
        bool hot = _draggingScrollbar || thumb.Contains(_pointer);
        batch.Draw(_font.Pixel, thumb, hot ? Accent : new Color(110, 110, 170));
    }

    private void MoveBrowser(int delta)
    {
        if (_rows.Count == 0) return;
        _browserCursor = Math.Clamp(_browserCursor + delta, 0, _rows.Count - 1);
        KeepCursorVisible();
    }

    /// <summary>Switches between the list (small thumbnails) and cards (full-size schematics). V, X on a gamepad, or the header.</summary>
    private void ToggleBrowserView()
    {
        _cardView = !_cardView;
        KeepCursorVisible();
        Say(_cardView ? "Card view: arrows move, V returns to the list." : "List view: V shows larger cards.");
    }

    // The scroll counts list rows, or card rows in the card view.
    private void KeepCursorVisible()
    {
        int line = _cardView ? _browserCursor / CardColumns : _browserCursor, visible = _cardView ? CardRows : BrowserRows;
        if (line < _browserScroll) _browserScroll = line;
        if (line >= _browserScroll + visible) _browserScroll = line - visible + 1;
        int lines = _cardView ? (_rows.Count + CardColumns - 1) / CardColumns : _rows.Count;
        _browserScroll = Math.Clamp(_browserScroll, 0, Math.Max(0, lines - visible));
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
            string key = row.Kind + "|" + row.Path;
            if (_entries.Remove(key, out var cached)) DisposeEntry(cached);
            if (_pictures.Remove(key, out var picture)) picture?.Dispose();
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

    private static void DisposeEntry(BrowserEntry entry) => entry.Thumbnail?.Dispose();

    /// <summary>What a browser row holds, with schematic pictures of its (first) level, cached while the browser is open.</summary>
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
                case RowKind.NewCampaign: detail = "YOUR SAVED LEVELS PLAYED ONE AFTER THE OTHER, LIKE THE 15 PYRAMIDS OF THE GAME"; break;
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
        var thumbnail = ArtThumbnail(level, ThumbWidth, ThumbHeight) ?? (level == null ? null : Schematic(LevelThumbnail.Of(level)));
        return _entries[key] = new BrowserEntry(level, thumbnail, campaign, detail);
    }

    private Texture2D? Schematic(LevelThumbnail? image)
    {
        if (image == null) return null;
        var texture = new Texture2D(_device, image.Width, image.Height);
        texture.SetData(image.Pixels.Select(p => SchematicColors[(int)p]).ToArray());
        return texture;
    }

    /// <summary>
    /// Every room of the level side by side, drawn as the game draws it (play area only, without the score lines),
    /// then reduced to fit the box by averaging each block of pixels, so the thumbnail stays sharp and readable.
    /// </summary>
    private Texture2D? ArtThumbnail(CustomLevel? level, int maxWidth, int maxHeight)
    {
        if (level == null || !Compatible(level)) return null;
        try
        {
            const int top = 8, rows = 168;
            var native = LevelConverter.ToNative(Drawable(level));
            int width = 256 * level.Rooms;
            var full = new Color[width * rows];
            for (int room = 0; room < level.Rooms; room++)
            {
                var pixels = Palette(_session.StagePreviewIndices(native, level.TemplatePyramid, room));
                for (int y = 0; y < rows; y++) Array.Copy(pixels, (y + top) * 256, full, y * width + room * 256, 256);
            }
            float scale = Math.Min(maxWidth / (float)width, maxHeight / (float)rows);
            int w = Math.Max(1, (int)(width * scale)), h = Math.Max(1, (int)(rows * scale));
            var texture = new Texture2D(_device, w, h);
            texture.SetData(Downscale(full, width, rows, w, h));
            return texture;
        }
        catch (InvalidDataException) { return null; }
    }

    /// <summary>Box-filter reduction: each target pixel is the average of the source pixels it covers.</summary>
    internal static Color[] Downscale(Color[] source, int width, int height, int targetWidth, int targetHeight)
    {
        var result = new Color[targetWidth * targetHeight];
        for (int y = 0; y < targetHeight; y++)
        {
            int y0 = y * height / targetHeight, y1 = Math.Max(y0 + 1, (y + 1) * height / targetHeight);
            for (int x = 0; x < targetWidth; x++)
            {
                int x0 = x * width / targetWidth, x1 = Math.Max(x0 + 1, (x + 1) * width / targetWidth);
                int r = 0, g = 0, b = 0, n = 0;
                for (int sy = y0; sy < y1; sy++)
                    for (int sx = x0; sx < x1; sx++)
                    {
                        var c = source[sy * width + sx];
                        r += c.R; g += c.G; b += c.B; n++;
                    }
                result[y * targetWidth + x] = new Color(r / n, g / n, b / n);
            }
        }
        return result;
    }

    /// <summary>The game-accurate picture of the highlighted row, made only when it is shown.</summary>
    private Texture2D? DetailPicture(BrowserRow row, BrowserEntry entry)
    {
        string key = row.Kind + "|" + row.Path;
        if (!_pictures.TryGetValue(key, out var picture)) _pictures[key] = picture = ArtThumbnail(entry.Level, 256, 192);
        return picture;
    }

    private void DrawBrowser(SpriteBatch batch)
    {
        var area = new Rectangle(12, 18, LogicalWidth - 24, LogicalHeight - 36);
        batch.Draw(_font.Pixel, area, new Color(0, 0, 0, 240));
        Outline(batch, area, Accent);
        _font.DrawString(batch, _playMode ? "PLAY CUSTOM LEVELS" : "LEVELS AND CAMPAIGNS", area.X + 6, area.Y + 5, Accent);
        _font.DrawString(batch, "CAMPAIGN: LEVELS PLAYED IN SEQUENCE", area.X + 6 + PixelFont.MeasureWidth(_playMode ? "PLAY CUSTOM LEVELS" : "LEVELS AND CAMPAIGNS") + 12, area.Y + 5, Dim);
        string view = _cardView ? "V: LIST" : "V: CARDS";
        var toggle = new Rectangle(area.Right - 8 - PixelFont.MeasureWidth(view), area.Y + 3, PixelFont.MeasureWidth(view) + 4, 11);
        Outline(batch, toggle, PanelBorder);
        _font.DrawString(batch, view, toggle.X + 2, toggle.Y + 2, Dim);
        _panelHits.Add((toggle, ToggleBrowserView));
        if (_cardView) DrawBrowserCards(batch, area);
        else DrawBrowserList(batch, area);
        int trackX = _cardView ? area.X + 6 + CardColumns * (CardWidth + 4) : area.X + 188;
        DrawScrollbar(batch, new Rectangle(trackX, area.Y + 18, ScrollbarWidth, area.Height - 32));
        if (_rows.Count == 0) _font.DrawString(batch, "NOTHING SAVED YET", area.X + 6, area.Y + 22, Dim);
        string keys = _playMode ? "ENTER PLAY  ESC MENU  V VIEW" : "ENTER OPEN  DEL DELETE  ESC CLOSE  V VIEW";
        _font.DrawString(batch, keys, area.X + 6, area.Bottom - 11, Dim);
    }

    private Color RowColor(BrowserRow row, bool highlighted) => highlighted ? Accent : row.Kind switch
    {
        RowKind.NewLevel or RowKind.NewCampaign => new Color(120, 230, 120),
        RowKind.Pyramid => new Color(230, 190, 120),
        RowKind.Campaign => new Color(120, 200, 255),
        _ => Color.White
    };

    /// <summary>Rows with a one-third schematic of each level, and the game-accurate picture of the highlighted one.</summary>
    private void DrawBrowserList(SpriteBatch batch, Rectangle area)
    {
        int x = area.X + 6, y = area.Y + 18;
        for (int index = _browserScroll; index < Math.Min(_rows.Count, _browserScroll + BrowserRows); index++)
        {
            var row = _rows[index];
            int r = index;
            var hit = new Rectangle(x - 2, y - 1, 182, 10);
            if (r == _browserCursor) batch.Draw(_font.Pixel, hit, new Color(60, 60, 120));
            _font.DrawString(batch, Fit(row.Label, 30), x, y, RowColor(row, r == _browserCursor));
            _panelHits.Add((hit, () => { if (_browserCursor == r) ActivateHighlighted(); else _browserCursor = r; }));
            y += 11;
        }
        if (Highlighted is { } highlighted) DrawBrowserDetails(batch, highlighted, area.Right - 258, area.Y + 18);
    }

    /// <summary>Larger cards: the full one-pixel-per-cell schematic, the name and a short summary.</summary>
    private void DrawBrowserCards(SpriteBatch batch, Rectangle area)
    {
        int first = _browserScroll * CardColumns;
        for (int index = first; index < Math.Min(_rows.Count, first + CardColumns * CardRows); index++)
        {
            int r = index, slot = index - first;
            var row = _rows[index];
            var entry = Entry(row);
            var card = new Rectangle(area.X + 6 + slot % CardColumns * (CardWidth + 4), area.Y + 18 + slot / CardColumns * (CardHeight + 4), CardWidth, CardHeight);
            bool highlighted = r == _browserCursor;
            batch.Draw(_font.Pixel, card, highlighted ? new Color(40, 40, 90) : PanelFill);
            Outline(batch, card, highlighted ? Accent : PanelBorder);
            var picture = new Rectangle(card.X + 4, card.Y + 4, ThumbWidth, ThumbHeight);
            batch.Draw(_font.Pixel, picture, Color.Black);
            if (entry.Thumbnail is { } thumbnail)
                batch.Draw(thumbnail, new Vector2(picture.X + (picture.Width - thumbnail.Width) / 2, picture.Y + (picture.Height - thumbnail.Height) / 2), Color.White);
            else if (row.Kind == RowKind.NewCampaign)
                foreach (var (line, i) in new[] { "A CAMPAIGN IS A SEQUENCE OF", "YOUR SAVED LEVELS, PLAYED ONE", "AFTER THE OTHER AS ONE GAME" }.Select((l, i) => (l, i)))
                    _font.DrawCentered(batch, line, picture.Center.X, picture.Y + 26 + i * 11, Dim);
            else _font.DrawCentered(batch, "CANNOT READ", picture.Center.X, picture.Center.Y - 3, Dim);
            _font.DrawString(batch, Fit(row.Label, 34), card.X + 4, card.Y + 93, RowColor(row, highlighted));
            string summary = entry.Level is { } level
                ? $"{level.Rooms} ROOM(S)  {level.Objects.Count(o => o.Kind == ObjectKinds.Gem)} GEMS  {level.Objects.Count(o => o.Kind == ObjectKinds.Mummy)} MUMMIES"
                : entry.Campaign is { } campaign ? $"CAMPAIGN: {campaign.Levels.Length} LEVELS IN A ROW" : "";
            _font.DrawString(batch, Fit(summary, 34), card.X + 4, card.Y + 102, Dim);
            _panelHits.Add((card, () => { if (_browserCursor == r) ActivateHighlighted(); else _browserCursor = r; }));
        }
    }

    private void DrawBrowserDetails(SpriteBatch batch, BrowserRow row, int x, int y)
    {
        Outline(batch, new Rectangle(x - 1, y - 1, 258, 194), PanelBorder);
        var entry = Entry(row);
        if (DetailPicture(row, entry) is { } picture) batch.Draw(picture, new Rectangle(x, y, 256, 192), Color.White);
        else if (row.Kind != RowKind.NewCampaign)
            _font.DrawCentered(batch, entry.Level == null ? "CANNOT READ" : "OTHER CARTRIDGE", x + 128, y + 92, ErrorColor);
        y += 197;
        if (entry.Campaign is { } campaign)
        {
            _font.DrawString(batch, Fit(campaign.Name, 42), x, y, Color.White); y += 10;
        }
        else if (entry.Level is { } level)
        {
            _font.DrawString(batch, Fit(level.Name, 42), x, y, Color.White); y += 10;
            _font.DrawString(batch, $"{level.Rooms} ROOM(S)  PYR {level.TemplatePyramid + 1:00}  {level.Objects.Count(o => o.Kind == ObjectKinds.Gem)} GEMS  {level.Objects.Count(o => o.Kind == ObjectKinds.Mummy)} MUMMIES", x, y, Dim); y += 10;
        }
        var detail = Wrap(entry.Detail, 42, 2);
        for (int i = 0; i < detail.Count; i++) _font.DrawString(batch, detail[i], x, y + i * 10, Dim);
    }
}
