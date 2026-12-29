namespace TVTestStyleEditor.Models;

public sealed record StyleKeyChange(
    string Section,
    string Key,
    bool OldEnabled,
    string OldValue,
    bool NewEnabled,
    string NewValue,
    string? CommentAbove = null,
    bool OldPresent = true);

public sealed record UndoAction(string Description, IReadOnlyList<StyleKeyChange> Changes);

public sealed class UndoManager
{
    private readonly Stack<UndoAction> _undoStack = new();
    private readonly Stack<UndoAction> _redoStack = new();

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;
    public string? NextUndoDescription => _undoStack.Count > 0 ? _undoStack.Peek().Description : null;
    public string? NextRedoDescription => _redoStack.Count > 0 ? _redoStack.Peek().Description : null;

    public void Record(string description, IReadOnlyList<StyleKeyChange> changes)
    {
        var effective = changes
            .Where(c => c.OldEnabled != c.NewEnabled || !string.Equals(c.OldValue, c.NewValue, StringComparison.Ordinal))
            .ToList();
        if (effective.Count == 0)
            return;

        _undoStack.Push(new UndoAction(description, effective));
        _redoStack.Clear();
    }

    public UndoAction? Undo(StyleIniDocument doc)
    {
        if (_undoStack.Count == 0)
            return null;

        var action = _undoStack.Pop();
        for (int i = action.Changes.Count - 1; i >= 0; i--)
        {
            var c = action.Changes[i];
            if (!c.OldPresent)
                doc.RemoveEntry(c.Section, c.Key, c.CommentAbove);
            else
                doc.SetEntry(c.Section, c.Key, c.OldEnabled, c.OldValue, c.CommentAbove);
        }
        _redoStack.Push(action);
        return action;
    }

    public UndoAction? Redo(StyleIniDocument doc)
    {
        if (_redoStack.Count == 0)
            return null;

        var action = _redoStack.Pop();
        foreach (var c in action.Changes)
            doc.SetEntry(c.Section, c.Key, c.NewEnabled, c.NewValue, c.CommentAbove);
        _undoStack.Push(action);
        return action;
    }

    public void Clear()
    {
        _undoStack.Clear();
        _redoStack.Clear();
    }
}
