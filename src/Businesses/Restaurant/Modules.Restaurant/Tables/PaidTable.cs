namespace Modules.Restaurant.Tables;

/// <summary>Guests who paid while the kitchen was still busy with their order. They sit there until somebody frees the table.</summary>
/// <param name="OrderId">Their order.</param>
/// <param name="TableIds">Their tables, the leading one first. Whoever takes the food away has none.</param>
/// <param name="WaiterId">Who opened the order, if known.</param>
/// <param name="PaidAt">When they paid.</param>
public sealed record PaidTable(Guid OrderId, IReadOnlyList<Guid> TableIds, Guid? WaiterId, DateTimeOffset PaidAt);
