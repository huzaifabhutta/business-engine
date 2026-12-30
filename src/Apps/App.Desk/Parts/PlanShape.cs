namespace App.Desk.Parts;

/// <summary>Something in a drawing that nobody can press.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Path">Its outline, written as in an SVG picture. WPF reads the same.</param>
public sealed record PlanShape(PlanShapeKind Kind, string Path)
{
    /// <summary>The state of the row that it belongs to.</summary>
    public RowTone Tone { get; init; }

    /// <summary>What is written on it.</summary>
    public PlanLabel? Label { get; init; }
}
