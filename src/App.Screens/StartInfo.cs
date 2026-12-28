namespace App.Screens;

/// <summary>The site that a computer runs. Knowing these IDs allows nothing: a device must still be approved.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
public sealed record StartInfo(Guid BusinessId, Guid SiteId);
