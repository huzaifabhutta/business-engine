using Engine.Contracts.Items;

namespace Engine.Contracts.Modules;

/// <summary>
/// The items of the business. A module saves many of them together with its own entries, or none of them. One item alone is saved
/// with the engine's own command.
/// </summary>
public interface IItemBook
{
    /// <summary>The categories that have a tax rate, in the order of the settings. Every item needs one.</summary>
    IReadOnlyList<string> TaxCategories { get; }

    /// <summary>Reads every item that is still sold.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The items by name.</returns>
    Task<IReadOnlyList<ItemInfo>> ReadAsync(CancellationToken cancel);

    /// <summary>
    /// Adds items, or changes those with the same IDs. Only a command that changes settings can do that, and only for a person who
    /// manages items. An item that breaks a rule of the engine refuses all of them.
    /// </summary>
    /// <param name="items">The items. All of them are sold from now on.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when they are saved.</returns>
    Task SaveAsync(IReadOnlyList<ItemInfo> items, CancellationToken cancel);
}
