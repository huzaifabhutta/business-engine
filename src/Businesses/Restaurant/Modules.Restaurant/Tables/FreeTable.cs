using Engine.Contracts.Commands;

namespace Modules.Restaurant.Tables;

/// <summary>Says that guests who had paid left their table, and the others that they used with it. Returns how many paid orders that ends.</summary>
/// <param name="TableId">One of their tables.</param>
public sealed record FreeTable(Guid TableId) : ICommand<int>;
