namespace KingsValley1.Editor;

/// <summary>
/// Undo/redo over immutable level snapshots. Levels share unchanged terrain and object arrays,
/// so a snapshot costs one reference; only edited terrain grids are copied.
/// </summary>
public sealed class EditHistory(int limit = 256)
{
    private readonly LinkedList<(CustomLevel Level, string Label)> _undo = new();
    private readonly Stack<(CustomLevel Level, string Label)> _redo = new();

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public int UndoCount => _undo.Count;
    public string? NextUndoLabel => _undo.Last?.Value.Label;
    public string? NextRedoLabel => _redo.Count > 0 ? _redo.Peek().Label : null;

    /// <summary>Records the state before an edit. A new edit clears the redo branch.</summary>
    public void Record(CustomLevel before, string label)
    {
        _undo.AddLast((before, label));
        if (_undo.Count > limit) _undo.RemoveFirst();
        _redo.Clear();
    }

    public CustomLevel? Undo(CustomLevel current)
    {
        if (_undo.Last is not { } node) return null;
        _undo.RemoveLast();
        _redo.Push((current, node.Value.Label));
        return node.Value.Level;
    }

    public CustomLevel? Redo(CustomLevel current)
    {
        if (_redo.Count == 0) return null;
        var (level, label) = _redo.Pop();
        _undo.AddLast((current, label));
        return level;
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
    }
}
