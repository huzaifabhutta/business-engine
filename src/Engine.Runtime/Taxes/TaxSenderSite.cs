namespace Engine.Runtime.Taxes;

/// <summary>Who sends.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="NodeId">The computer.</param>
/// <param name="Ids">Gives new IDs.</param>
public sealed record TaxSenderSite(Guid BusinessId, Guid SiteId, Guid NodeId, IIdSource Ids);
