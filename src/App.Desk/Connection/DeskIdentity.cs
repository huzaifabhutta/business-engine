namespace App.Desk.Connection;

/// <summary>Who this computer is at the site.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="DeviceId">This computer.</param>
/// <param name="Key">Proves it.</param>
internal sealed record DeskIdentity(Guid BusinessId, Guid SiteId, Guid DeviceId, string Key);
