using Engine.Runtime.Settings;

namespace Engine.Runtime.Online;

/// <summary>What the computer of a branch gets for its code.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="OwnerId">The owner who chooses a PIN there.</param>
/// <param name="Settings">What was registered.</param>
public sealed record ConnectedSite(Guid BusinessId, Guid SiteId, Guid OwnerId, SiteSettings Settings);
