using Engine.Contracts.Reports;

namespace Engine.Runtime.Online;

/// <summary>One site in a comparison.</summary>
/// <param name="SiteId">The site.</param>
/// <param name="Name">Its name.</param>
/// <param name="State">Whether the figures are final, and if not, why.</param>
/// <param name="LastHeardAt">When the site last reached the cloud. Its figures are as old as this. Null if it never did.</param>
/// <param name="Day">The figures, compared until the time that they reach.</param>
public sealed record SiteDay(Guid SiteId, string Name, NightState State, DateTimeOffset? LastHeardAt, Dashboard Day);
