using Engine.Contracts.Catalog;

namespace Engine.Runtime.Catalog;

/// <summary>An item as customers see it.</summary>
/// <param name="ItemId">Its ID.</param>
/// <param name="Name">Its name.</param>
/// <param name="GroupId">The group it is shown in, or null.</param>
/// <param name="Variants">The customer chooses one of them.</param>
/// <param name="Options">The customer can add any of them.</param>
public sealed record CatalogEntry(Guid ItemId, string Name, Guid? GroupId, IReadOnlyList<CatalogVariant> Variants, IReadOnlyList<CatalogOption> Options)
{
    /// <summary>Its name in the second language of the business, or null.</summary>
    public string? SecondName { get; init; }

    /// <summary>A few words about it, or null.</summary>
    public string? Description { get; init; }

    /// <summary>Its picture is found with this key, or null if there is none.</summary>
    public string? PictureKey { get; init; }
}
