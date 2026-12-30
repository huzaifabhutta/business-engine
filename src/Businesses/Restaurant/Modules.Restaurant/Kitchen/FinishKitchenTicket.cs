using Engine.Contracts.Commands;

namespace Modules.Restaurant.Kitchen;

/// <summary>Takes a ticket off the screen of a place, or brings it back. Returns its number.</summary>
/// <param name="Number">The number of the ticket.</param>
/// <param name="IsDone">False brings it back.</param>
public sealed record FinishKitchenTicket(long Number, bool IsDone) : ICommand<long>;
