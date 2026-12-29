namespace App.Site.Printing;

/// <summary>The site whose jobs and receipts are printed.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="NodeId">The computer that prints.</param>
internal sealed record PrintSite(Guid BusinessId, Guid SiteId, Guid NodeId);
