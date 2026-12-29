namespace Engine.Runtime.Settlements;

/// <summary>The money that a site is still waiting for, longer than normal.</summary>
/// <param name="SiteId">The site.</param>
/// <param name="Payments">How many card, Raast and wallet payments.</param>
/// <param name="Amount">How much together.</param>
public sealed record MissingAtSite(Guid SiteId, int Payments, decimal Amount);
