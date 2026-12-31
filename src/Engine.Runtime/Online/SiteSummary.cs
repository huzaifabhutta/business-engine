namespace Engine.Runtime.Online;

/// <summary>A site in a list.</summary>
/// <param name="SiteId">Its ID.</param>
/// <param name="Name">Its name.</param>
/// <param name="Code">The short code in its invoice numbers.</param>
/// <param name="LastHeardAt">When it last reached the cloud, so how old everything about it can be. Null if it never did.</param>
public sealed record SiteSummary(Guid SiteId, string Name, string Code, DateTimeOffset? LastHeardAt);
