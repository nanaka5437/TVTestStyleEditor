namespace TVTestStyleEditor.Models;

/// <summary>
/// Represents an interactive visual UI element on the preview canvas.
/// </summary>
public sealed class DesignElement
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Category { get; init; }
    public required int Depth { get; init; }

    /// <summary>Outer box including margin (if any).</summary>
    public Rectangle MarginRect { get; init; }

    /// <summary>Element border/padding box.</summary>
    public Rectangle Bounds { get; init; }

    /// <summary>Inner content box inside padding.</summary>
    public Rectangle ContentRect { get; init; }

    /// <summary>Style keys associated with this element.</summary>
    public required IReadOnlyList<string> RelatedKeys { get; init; }

    public bool MatchesKey(string key) =>
        RelatedKeys.Any(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
}
