namespace Engine.Contracts.Catalog;

/// <summary>A version of an item, of which a customer chooses one.</summary>
/// <param name="VariantId">Its ID, or null if the item has no versions.</param>
/// <param name="Name">Its name, or null if there is nothing to choose.</param>
/// <param name="Price">The price in rupees, without options.</param>
public sealed record CatalogVariant(Guid? VariantId, string? Name, decimal Price)
{
    /// <summary>Whether nobody can order it at the moment. The engine fills this in.</summary>
    public bool IsSoldOut { get; init; }
}
