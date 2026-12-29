namespace App.Screens;

/// <summary>The site that a computer runs. Knowing these IDs allows nothing: a device must still be approved.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="NetworkAddress">What other devices open to connect. Null means that only this computer can.</param>
/// <param name="OnlineAddress">Where the online copy is, which guests reach with their phones. Null means that the site has none.</param>
public sealed record StartInfo(Guid BusinessId, Guid SiteId, string? NetworkAddress, string? OnlineAddress);
