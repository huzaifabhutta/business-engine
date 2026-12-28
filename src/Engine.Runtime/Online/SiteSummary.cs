namespace Engine.Runtime.Online;

/// <summary>A site in a list.</summary>
/// <param name="SiteId">Its ID.</param>
/// <param name="Name">Its name.</param>
/// <param name="Code">The short code in its invoice numbers.</param>
/// <param name="IsOwner">Whether the person who asks may change its settings.</param>
public sealed record SiteSummary(Guid SiteId, string Name, string Code, bool IsOwner);
