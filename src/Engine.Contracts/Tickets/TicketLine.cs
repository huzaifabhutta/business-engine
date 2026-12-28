namespace Engine.Contracts.Tickets;

/// <summary>One line of a work slip.</summary>
/// <param name="Quantity">How many, if that applies.</param>
/// <param name="Text">What to do.</param>
/// <param name="Note">A remark for this line.</param>
public sealed record TicketLine(decimal? Quantity, string Text, string? Note);
