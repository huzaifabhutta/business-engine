using Engine.Contracts.Approvals;

namespace Engine.Runtime.Online;

/// <summary>A question with the site that it comes from.</summary>
/// <param name="SiteId">The site. The answer has to go there.</param>
/// <param name="SiteName">Its name.</param>
/// <param name="Question">What the staff ask.</param>
public sealed record SiteQuestion(Guid SiteId, string SiteName, OwnerQuestion Question);
