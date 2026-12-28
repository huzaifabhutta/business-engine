namespace Engine.Contracts.Queries;

/// <summary>Who asks, and from where.</summary>
/// <param name="BusinessId">The business the question is about.</param>
/// <param name="SiteId">The site where it is asked.</param>
/// <param name="DeviceId">The approved device.</param>
/// <param name="UserId">The person who is signed in.</param>
public sealed record QueryContext(Guid BusinessId, Guid SiteId, Guid DeviceId, Guid UserId);
