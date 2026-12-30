namespace Engine.Contracts.Catalog;

/// <summary>Everything that a module offers to customers. What is hidden or no longer sold is not in it.</summary>
/// <param name="Groups">In the order in which they are shown.</param>
/// <param name="Offers">In the order in which they are shown.</param>
public sealed record CatalogOffers(IReadOnlyList<CatalogGroup> Groups, IReadOnlyList<CatalogOffer> Offers)
{
    /// <summary>Whether every other item of the business is offered too, as it is. Otherwise only what stands here can be chosen.</summary>
    public bool WithOtherItems { get; init; }
}
