namespace Engine.Contracts.Catalog;

/// <summary>How an item is offered to customers.</summary>
/// <param name="ItemId">The item. The engine knows its name.</param>
/// <param name="GroupId">The group it is shown in, or null.</param>
/// <param name="Variants">At least one.</param>
/// <param name="Options">What can be added to it.</param>
public sealed record CatalogOffer(Guid ItemId, Guid? GroupId, IReadOnlyList<CatalogVariant> Variants, IReadOnlyList<CatalogOption> Options);
