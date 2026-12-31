using Engine.Contracts.Catalog;

namespace App.Cloud.Guests;

/// <summary>A guest asks what their choices would cost.</summary>
/// <param name="Code">What was scanned.</param>
/// <param name="Phone">The secret of the phone.</param>
/// <param name="Choices">What they chose, with the prices they saw.</param>
internal sealed record GuestBasket(string Code, string Phone, IReadOnlyList<CatalogChoice?> Choices);
