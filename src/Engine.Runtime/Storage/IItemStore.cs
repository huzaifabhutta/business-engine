using Engine.Runtime.Items;

namespace Engine.Runtime.Storage;

/// <summary>Everything the business sells.</summary>
public interface IItemStore
{
    /// <summary>Adds an item, or replaces the one with the same ID.</summary>
    /// <param name="item">The item.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SaveAsync(Item item, CancellationToken cancel);

    /// <summary>Finds an item.</summary>
    /// <param name="itemId">Its ID.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The item, or null.</returns>
    Task<Item?> FindAsync(Guid itemId, CancellationToken cancel);

    /// <summary>Finds an item by its exact code.</summary>
    /// <param name="code">The code.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The item, or null.</returns>
    Task<Item?> FindByCodeAsync(string code, CancellationToken cancel);

    /// <summary>Reads every item that is still sold.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The items by name.</returns>
    Task<IReadOnlyList<Item>> ReadActiveAsync(CancellationToken cancel);

    /// <summary>Finds items that are still sold, by parts of their code or name.</summary>
    /// <param name="text">One or more words. Every word must be found.</param>
    /// <param name="limit">The most to return.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The items, or none for an empty text.</returns>
    Task<IReadOnlyList<Item>> SearchAsync(string text, int limit, CancellationToken cancel);
}
