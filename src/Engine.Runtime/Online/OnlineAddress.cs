namespace Engine.Runtime.Online;

/// <summary>Where an account belongs.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site whose audit log records the signing in.</param>
/// <param name="UserId">The person.</param>
public sealed record OnlineAddress(Guid BusinessId, Guid SiteId, Guid UserId);
