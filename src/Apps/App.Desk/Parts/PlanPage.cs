namespace App.Desk.Parts;

/// <summary>The drawing in which the rows of one group stand.</summary>
/// <param name="Name">The name of the group.</param>
/// <param name="Width">Its width, in units of its own. A window draws it as large as it can.</param>
/// <param name="Height">Its height.</param>
/// <param name="Shapes">What is drawn below the rows, one on top of the other.</param>
public sealed record PlanPage(string Name, double Width, double Height, IReadOnlyList<PlanShape> Shapes)
{
    /// <summary>What somebody should know about it while another one is open.</summary>
    public string? Sign { get; init; }

    /// <summary>The colour of that.</summary>
    public RowTone Tone { get; init; }
}
