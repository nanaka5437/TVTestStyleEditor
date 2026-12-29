namespace TVTestStyleEditor.Models;

public enum PreviewScene
{
    MainWindow,
    Panel,
    Osd,
    ProgramGuide,
    HomeDisplay
}

public sealed class ElementDragBinding
{
    public string? WidthKey { get; init; }
    public string? HeightKey { get; init; }
    public string? LeftKey { get; init; }
    public string? TopKey { get; init; }
    public string? RightKey { get; init; }
    public string? BottomKey { get; init; }
    public bool InvertRight { get; init; }
    public bool InvertBottom { get; init; }
    public int MinValue { get; init; } = 0;
    public int MaxValue { get; init; } = 200;
    public int? HeightMinValue { get; init; }
    public int? HeightMaxValue { get; init; }
    public int? MarginMinValue { get; init; }
    public int? MarginMaxValue { get; init; }

    public bool HasAnyHandle =>
        WidthKey is not null || HeightKey is not null ||
        LeftKey is not null || TopKey is not null ||
        RightKey is not null || BottomKey is not null;
}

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

    /// <summary>Optional direct drag-handle bindings for resizing or adjusting margins.</summary>
    public ElementDragBinding? DragBinding { get; init; }

    public bool MatchesKey(string key) =>
        RelatedKeys.Any(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
}
