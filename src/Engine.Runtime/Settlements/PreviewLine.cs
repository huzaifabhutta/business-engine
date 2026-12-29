namespace Engine.Runtime.Settlements;

/// <summary>A line of a statement as it was understood.</summary>
/// <param name="Date">The day the money arrived.</param>
/// <param name="Amount">What arrived.</param>
/// <param name="Reference">The number of the payment, if any.</param>
public sealed record PreviewLine(DateOnly Date, decimal Amount, string? Reference);
