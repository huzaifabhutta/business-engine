namespace App.Desk.Parts;

/// <summary>Where a row stands in the drawing of its group, and what can be read there.</summary>
/// <param name="X">The left edge, in the units of the drawing.</param>
/// <param name="Y">The upper edge.</param>
/// <param name="Width">Its width.</param>
/// <param name="Height">Its height.</param>
public sealed record RowSpot(double X, double Y, double Width, double Height)
{
    /// <summary>Whether it is round.</summary>
    public bool IsRound { get; init; }

    /// <summary>In the upper corner on the left, if there is room for it.</summary>
    public string? Corner { get; init; }

    /// <summary>In the upper corner on the right.</summary>
    public string? OtherCorner { get; init; }

    /// <summary>Below the title, in one or two lines.</summary>
    public string? Below { get; init; }
}
