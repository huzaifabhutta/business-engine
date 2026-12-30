namespace Engine.Contracts.Catalog;

/// <summary>Things that are shown together.</summary>
/// <param name="GroupId">Its ID.</param>
/// <param name="Name">Its name.</param>
public sealed record CatalogGroup(Guid GroupId, string Name)
{
    /// <summary>Its name in the second language of the business, or null.</summary>
    public string? SecondName { get; init; }

    /// <summary>Its colour, or null.</summary>
    public GroupColor? Color { get; init; }
}
