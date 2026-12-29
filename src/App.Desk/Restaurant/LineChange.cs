namespace App.Desk.Restaurant;

/// <summary>What someone changed about a line that is already saved.</summary>
/// <param name="Quantity">The new quantity, or null if it stays.</param>
/// <param name="Note">The new wish, empty for none, or null if it stays.</param>
/// <param name="IsRemoved">Whether the line is taken off.</param>
internal sealed record LineChange(decimal? Quantity, string? Note, bool IsRemoved = false);
