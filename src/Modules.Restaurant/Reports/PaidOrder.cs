namespace Modules.Restaurant.Reports;

/// <summary>What this module remembers of an order when it is paid, as it was then.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="SaleId">The sale that it became.</param>
/// <param name="Channel">Where it came from.</param>
/// <param name="Table">The name of the table, if they sat at one.</param>
/// <param name="Customer">What to call, if they gave a name.</param>
/// <param name="WaiterId">Who opened the order, if known.</param>
internal sealed record PaidOrder(Guid OrderId, Guid SaleId, string Channel, string? Table, string? Customer, Guid? WaiterId);
