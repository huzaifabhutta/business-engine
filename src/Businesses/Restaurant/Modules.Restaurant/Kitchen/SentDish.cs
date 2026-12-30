namespace Modules.Restaurant.Kitchen;

/// <summary>What a place was told to make for one line of an order, all tickets together.</summary>
/// <param name="LineId">The line.</param>
/// <param name="OrderId">The order that has the line now.</param>
/// <param name="PlaceId">Where it was sent.</param>
/// <param name="ItemId">The dish.</param>
/// <param name="Quantity">How many.</param>
/// <param name="Name">The dish with its size and extras.</param>
/// <param name="Note">What the guest wishes.</param>
/// <param name="GuestsText">Who it was for when the place last heard of it.</param>
internal sealed record SentDish(
    Guid LineId, Guid OrderId, Guid PlaceId, Guid ItemId, decimal Quantity, string Name, string? Note, string GuestsText);
