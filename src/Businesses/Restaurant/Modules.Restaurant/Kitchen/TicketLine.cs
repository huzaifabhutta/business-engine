namespace Modules.Restaurant.Kitchen;

/// <summary>One dish on a ticket.</summary>
/// <param name="Quantity">How many.</param>
/// <param name="Name">The dish with its size and extras.</param>
/// <param name="Note">What the guest wishes.</param>
public sealed record TicketLine(decimal Quantity, string Name, string? Note);
