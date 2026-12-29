using Engine.Contracts.Queries;
using Engine.Contracts.Sales;

namespace Engine.Runtime.Settlements;

/// <summary>Compares the payments of one method with the money received, for all sites of the business.</summary>
/// <param name="Method">Card, Raast or wallet.</param>
/// <param name="From">The first day. Without it, the 30 days up to the last one count.</param>
/// <param name="To">The last day. Without it, today.</param>
/// <param name="WithMatched">Whether to list what is matched as well. There can be thousands.</param>
public sealed record ReadSettlements(PaymentMethod Method, DateOnly? From, DateOnly? To, bool WithMatched) : IQuery<SettlementInfo>;
