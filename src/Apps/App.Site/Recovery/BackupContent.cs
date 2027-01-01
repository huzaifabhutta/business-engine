namespace App.Site.Recovery;

/// <summary>What is in a backup, so that people know what they get and what they lose.</summary>
/// <param name="BusinessId">Its business.</param>
/// <param name="SiteId">Its site.</param>
/// <param name="SiteName">What the site is called.</param>
/// <param name="RecordsUntil">The last moment that it holds.</param>
/// <param name="LostInvoices">How many invoices of this computer are not in it, or null if the present records cannot be read.</param>
/// <param name="HasOnlineCopy">Whether the site sent its records to the online service. After an older backup, support has to connect the computer again.</param>
public sealed record BackupContent(Guid BusinessId, Guid SiteId, string SiteName, DateTimeOffset RecordsUntil, int? LostInvoices, bool HasOnlineCopy);
