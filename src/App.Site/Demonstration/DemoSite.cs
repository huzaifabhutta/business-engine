namespace App.Site.Demonstration;

/// <summary>The IDs of an invented restaurant. They are kept in its folder, to find it again after a restart.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="CounterId">The first device, which sold everything until now.</param>
/// <param name="OwnerId">The owner.</param>
/// <param name="Today">The business day that was open when it was made.</param>
internal sealed record DemoSite(Guid BusinessId, Guid SiteId, Guid CounterId, Guid OwnerId, DateOnly Today);
