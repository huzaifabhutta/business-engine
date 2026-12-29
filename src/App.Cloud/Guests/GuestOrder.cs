using Engine.Contracts.Catalog;

namespace App.Cloud.Guests;

/// <summary>What a guest wants to order.</summary>
/// <param name="Code">What was scanned.</param>
/// <param name="Phone">The secret of the phone.</param>
/// <param name="Attempt">Stays the same when the phone sends the order again because it got no answer.</param>
/// <param name="Choices">What they chose, with the prices they saw.</param>
internal sealed record GuestOrder(string Code, string Phone, Guid Attempt, IReadOnlyList<CatalogChoice?> Choices);
