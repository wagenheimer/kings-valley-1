using KingsValley1.Editor;

namespace KingsValley1.Desktop;

/// <summary>Reachability hints (H): gems the game's own physics may not reach.</summary>
internal sealed partial class LevelEditorScreen
{
    private CustomLevel? _hintedLevel;
    private IReadOnlyList<LevelIssue> _hints = [];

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
