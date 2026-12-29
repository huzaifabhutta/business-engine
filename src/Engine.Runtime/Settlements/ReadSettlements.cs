using Engine.Contracts.Queries;
using Engine.Contracts.Sales;

namespace Engine.Runtime.Settlements;

/// <summary>Compares the payments of one method with the money received, for all sites of the business.</summary>
/// <param name="Method">Card, Raast or wallet.</param>
/// <param name="From">The first day of the sales, and of the money received.</param>
/// <param name="To">The last day.</param>
/// <param name="WithMatched">Whether to list what is matched as well. There can be thousands.</param>
public sealed record ReadSettlements(PaymentMethod Method, DateOnly From, DateOnly To, bool WithMatched) : IQuery<SettlementInfo>;
