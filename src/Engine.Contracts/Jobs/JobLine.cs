namespace Engine.Contracts.Jobs;

/// <summary>One thing to do.</summary>
/// <param name="Quantity">How many, if that applies.</param>
/// <param name="Text">What to do.</param>
/// <param name="Note">A remark for this line.</param>
public sealed record JobLine(decimal? Quantity, string Text, string? Note);
