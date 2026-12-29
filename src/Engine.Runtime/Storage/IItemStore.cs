using Engine.Runtime.Items;
using Engine.Runtime.Items.Presentation;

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

    /// <summary>Marks something as sold out, instead of what was noted about it before.</summary>
    /// <param name="soldOut">What, and until when.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SaveSoldOutAsync(SoldOut soldOut, CancellationToken cancel);

    /// <summary>Brings something back.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="variantId">Only this variant of it, or null for the mark on all of them.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when the mark is gone.</returns>
    Task RemoveSoldOutAsync(Guid itemId, Guid? variantId, CancellationToken cancel);

    /// <summary>Reads what the site cannot sell at a moment.</summary>
    /// <param name="now">The moment.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>What is sold out, first what was marked first.</returns>
    Task<IReadOnlyList<SoldOut>> ReadSoldOutAsync(DateTimeOffset now, CancellationToken cancel);

    /// <summary>Saves what is said about an item, and leaves its picture as it is.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="text">A few words, or null.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task DescribeAsync(Guid itemId, string? text, CancellationToken cancel);

    /// <summary>Saves or removes the picture of an item, and leaves the words as they are.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="key">Its key, or null.</param>
    /// <param name="picture">The picture as Base64, or null.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SavePictureAsync(Guid itemId, string? key, string? picture, CancellationToken cancel);

    /// <summary>Reads what is said about one item or all of them, without the pictures themselves.</summary>
    /// <param name="itemId">The item, or null for all.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Those that have a description or a picture.</returns>
    Task<IReadOnlyList<ItemDescription>> ReadDescriptionsAsync(Guid? itemId, CancellationToken cancel);

    /// <summary>Finds a picture.</summary>
    /// <param name="key">Its key.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The picture as Base64, or null if the item has another one now.</returns>
    Task<string?> FindPictureAsync(PictureKey key, CancellationToken cancel);

    /// <summary>Counts the pictures of the business.</summary>
    /// <param name="cancel">Stops counting.</param>
    /// <returns>How many items have one.</returns>
    Task<long> CountPicturesAsync(CancellationToken cancel);

    /// <summary>Finds items that are still sold, by parts of their code or name.</summary>
    /// <param name="text">One or more words. Every word must be found.</param>
    /// <param name="limit">The most to return.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The items, or none for an empty text.</returns>
    Task<IReadOnlyList<Item>> SearchAsync(string text, int limit, CancellationToken cancel);
}
