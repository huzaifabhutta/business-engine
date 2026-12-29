using Engine.Contracts.Sales;

namespace Engine.Runtime.Settlements;

/// <summary>The money that a site is still waiting for, longer than normal.</summary>
/// <param name="SiteId">The site.</param>
/// <param name="Method">Card, Raast or wallet.</param>
/// <param name="From">The first day that counts.</param>
/// <param name="Payments">How many payments.</param>
/// <param name="Amount">How much together.</param>
public sealed record MissingAtSite(Guid SiteId, PaymentMethod Method, DateOnly From, int Payments, decimal Amount);
