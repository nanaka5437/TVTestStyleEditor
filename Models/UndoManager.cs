namespace TVTestStyleEditor.Models;

public sealed record UndoAction(string Description, string Before, string After);

public sealed class UndoManager
{
    private readonly Stack<UndoAction> _undoStack = new();
    private readonly Stack<UndoAction> _redoStack = new();

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;
    public string? NextUndoDescription => _undoStack.Count > 0 ? _undoStack.Peek().Description : null;
    public string? NextRedoDescription => _redoStack.Count > 0 ? _redoStack.Peek().Description : null;

    public void Record(string description, string before, string after)
    {
        if (string.Equals(before, after, StringComparison.Ordinal))
            return;

        _undoStack.Push(new UndoAction(description, before, after));
        _redoStack.Clear();
    }

    public UndoAction? Undo(StyleIniDocument doc)
    {
        if (_undoStack.Count == 0)
            return null;

        var action = _undoStack.Pop();
        doc.RestoreText(action.Before);
        _redoStack.Push(action);
        return action;
    }

    public UndoAction? Redo(StyleIniDocument doc)
    {
        if (_redoStack.Count == 0)
            return null;

        var action = _redoStack.Pop();
        doc.RestoreText(action.After);
        _undoStack.Push(action);
        return action;
    }

    public void Clear()
    {
        _undoStack.Clear();
        _redoStack.Clear();
    }
}
