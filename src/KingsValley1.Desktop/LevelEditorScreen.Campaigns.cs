using KingsValley1.Editor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace KingsValley1.Desktop;

/// <summary>The campaign panel (CTRL+K) and reachability hints (H).</summary>
internal sealed partial class LevelEditorScreen
{
    private CustomCampaign? _campaign;
    private string? _campaignPath;
    private IReadOnlyList<CustomLevel?> _campaignLevels = [];
    private IReadOnlyList<CampaignIssue> _campaignIssues = [];
    private int _campaignCursor;
    private CustomLevel? _hintedLevel;
    private IReadOnlyList<LevelIssue> _hints = [];

    private CustomCampaign NewCampaign() =>
        new($"Campaign {_store.ListCampaigns().Count + 1}", Edition, _session.SourceSha1, []);

    /// <summary>Opens the last campaign, the first saved one, or a new one.</summary>
    private void OpenCampaignPanel()
    {
        if (_campaign != null) { OpenCampaign(_campaign, _campaignPath); return; }
        var stored = _store.ListCampaigns().FirstOrDefault(c => c.Campaign.SourceSha1 == _session.SourceSha1);
        if (stored != null) OpenCampaign(stored.Campaign, stored.Path);
        else OpenCampaign(NewCampaign(), null);
    }

    private void OpenCampaign(CustomCampaign campaign, string? path)
    {
        _campaign = campaign;
        _campaignPath = path;
        _campaignCursor = Math.Clamp(_campaignCursor, 0, Math.Max(0, campaign.Levels.Length - 1));
        RefreshCampaign();
        _modal = Modal.Campaign;
        Say($"{campaign.Name}: A adds this level, F5 plays the campaign.");
    }

    private void RefreshCampaign()
    {
        _campaignLevels = _store.LoadCampaignLevels(_campaign!);
        _campaignIssues = CampaignValidator.Validate(_campaign!, _campaignLevels, _context);
    }

    private void ChangeCampaign(IEnumerable<string> levels, string message)
    {
        _campaign = _campaign!.WithLevels(levels);
        try
        {
            _campaignPath = _store.SaveCampaign(_campaign, _campaignPath);
            Say(message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Say("Campaign save failed: " + ex.Message);
        }
        RefreshCampaign();
    }

    private void HandleCampaignKeys(KeyboardState keys)
    {
        var levels = _campaign!.Levels;
        bool shift = keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift);
        if (Pressed(keys, Keys.Up)) MoveCampaignCursor(-1, shift);
        if (Pressed(keys, Keys.Down)) MoveCampaignCursor(1, shift);
        if (Pressed(keys, Keys.A)) AddCurrentLevelToCampaign();
        if ((Pressed(keys, Keys.Delete) || Pressed(keys, Keys.Back)) && levels.Length > 0)
        {
            int removed = _campaignCursor;
            ChangeCampaign(levels.RemoveAt(removed), $"Removed level {removed + 1} from the campaign.");
            _campaignCursor = Math.Clamp(_campaignCursor, 0, Math.Max(0, _campaign.Levels.Length - 1));
        }
        if (Pressed(keys, Keys.Enter) && _campaignCursor < _campaignLevels.Count && _campaignLevels[_campaignCursor] is { } level)
        {
            string path = System.IO.Path.Combine(_store.Directory, levels[_campaignCursor]);
            _modal = Modal.None;
            Guard("open another level", () => { Replace(level, path); Say($"Opened {level.Name}. CTRL+K returns to the campaign."); });
        }
        if (Pressed(keys, Keys.F5)) PlayCampaign(_campaign);
        if (Pressed(keys, Keys.Escape)) { _modal = Modal.None; Say("Campaign saved. CTRL+K opens it again."); }
    }

    private void MoveCampaignCursor(int delta, bool moveEntry)
    {
        var levels = _campaign!.Levels;
        if (levels.Length == 0) return;
        int target = Math.Clamp(_campaignCursor + delta, 0, levels.Length - 1);
        if (moveEntry && target != _campaignCursor)
        {
            var list = levels.ToList();
            (list[_campaignCursor], list[target]) = (list[target], list[_campaignCursor]);
            ChangeCampaign(list, $"Moved to position {target + 1}. Door destinations are campaign positions.");
        }
        _campaignCursor = target;
    }

    private void AddCurrentLevelToCampaign()
    {
        if (_path == null || _editor.IsDirty) Save(); // the campaign refers to the saved file
        if (_path == null || _editor.IsDirty) return;
        if (_campaign!.Levels.Length >= _session.PyramidCount) { Say($"This edition plays at most {_session.PyramidCount} levels."); return; }
        string file = System.IO.Path.GetFileName(_path);
        int at = Math.Min(_campaignCursor + 1, _campaign.Levels.Length);
        ChangeCampaign(_campaign.Levels.Insert(at, file), $"Added {_editor.Level.Name} as level {at + 1}.");
        _campaignCursor = at;
    }

    private void PlayCampaign(CustomCampaign campaign)
    {
        var levels = _store.LoadCampaignLevels(campaign);
        var issues = CampaignValidator.Validate(campaign, levels, _context);
        if (issues.FirstOrDefault(i => i.Severity == IssueSeverity.Error) is { } error) { Say("Cannot play: " + error.Message); return; }
        PlayRequested?.Invoke([.. levels.Select(l => l!)], campaign.Name);
    }

    private void DrawCampaign(SpriteBatch batch)
    {
        var area = new Rectangle(12, 18, LogicalWidth - 24, 236);
        batch.Draw(_font.Pixel, area, new Color(0, 0, 0, 235));
        Outline(batch, area, Accent);
        _font.DrawString(batch, Fit("CAMPAIGN " + _campaign!.Name, 50), area.X + 6, area.Y + 5, Accent);
        _font.DrawString(batch, "YOUR SAVED LEVELS PLAYED ONE AFTER THE OTHER AS ONE GAME", area.X + 6, area.Y + 16, Dim);
        const int rows = 17;
        int x = area.X + 6, y = area.Y + 30;
        var levels = _campaign.Levels;
        int first = Math.Max(0, Math.Min(_campaignCursor - 8, levels.Length - rows));
        for (int i = first; i < Math.Min(levels.Length, first + rows); i++)
        {
            int index = i;
            var level = i < _campaignLevels.Count ? _campaignLevels[i] : null;
            var hit = new Rectangle(x - 2, y - 1, 190, 10);
            if (i == _campaignCursor) batch.Draw(_font.Pixel, hit, new Color(60, 60, 120));
            string label = $"{i + 1:00} {(level?.Name ?? levels[i])}";
            var color = level == null ? ErrorColor : i == _campaignCursor ? Accent : i == levels.Length - 1 ? new Color(120, 230, 120) : Color.White;
            _font.DrawString(batch, Fit(label, 31), x, y, color);
            _panelHits.Add((hit, () => _campaignCursor = index));
            y += 11;
        }
        if (levels.Length == 0)
            foreach (string line in Wrap("Empty. A adds the level you are editing.", 31)) { _font.DrawString(batch, line, x, y, Dim); y += 10; }
        int infoX = area.X + 206, infoY = area.Y + 30;
        _font.DrawString(batch, $"{levels.Length} LEVEL(S)", infoX, infoY, Color.White); infoY += 12;
        _font.DrawString(batch, "LAST LEVEL DOORS", infoX, infoY, new Color(120, 230, 120)); infoY += 10;
        _font.DrawString(batch, "END THE CAMPAIGN", infoX, infoY, new Color(120, 230, 120)); infoY += 14;
        foreach (var issue in _campaignIssues.Take(5))
        {
            string text = issue.Message;
            var color = issue.Severity == IssueSeverity.Error ? ErrorColor : WarningColor;
            var lines = Wrap(text, 19, 3);
            if (infoY + lines.Count * 9 > area.Bottom - 24) break;
            for (int line = 0; line < lines.Count; line++) _font.DrawString(batch, lines[line], infoX, infoY + line * 9, color);
            infoY += lines.Count * 9 + 2;
        }
        if (_campaignIssues.Count == 0) _font.DrawString(batch, "READY TO PLAY: F5", infoX, infoY, new Color(120, 230, 120));
        _font.DrawString(batch, "A ADD THIS LEVEL  DEL REMOVE  SHIFT+UP/DOWN MOVE", area.X + 6, area.Bottom - 21, Dim);
        _font.DrawString(batch, "ENTER EDIT LEVEL  F5 PLAY  ESC CLOSE", area.X + 6, area.Bottom - 11, Dim);
    }

    // ---- Reachability hints ----

    /// <summary>Runs the walking/jumping/stairs simulation and lists gems it could not reach as warnings.</summary>
    private void RunReachabilityHints()
    {
        if (LevelValidator.HasErrors(_issues)) { Say("Fix the errors first. N jumps to the next one."); return; }
        var report = ReachabilityAnalyzer.Analyze(_editor.Level, _session.Motion, _session.Pickup);
        _hintedLevel = _editor.Level;
        _hints = [.. report.UnreachableGems.Select(g => new LevelIssue(IssueSeverity.Warning,
            "This gem may be out of reach (walking, jumps and stairs only).", g.Room, g.CellX, g.CellY))];
        _validated = null; // merge the hints into the issue list
        Say(report.UnreachableGems.Count == 0
            ? $"Every gem looks reachable ({report.StandingPlaces} standing places tried)."
            : $"{report.UnreachableGems.Count} gem(s) may be out of reach. The pickaxe is not considered. N shows them.");
    }

    /// <summary>Hints stay attached to the level they were computed for and vanish after the next edit.</summary>
    private IReadOnlyList<LevelIssue> WithHints(IReadOnlyList<LevelIssue> issues) =>
        ReferenceEquals(_hintedLevel, _editor.Level) && _hints.Count > 0 ? [.. issues, .. _hints] : issues;
}
