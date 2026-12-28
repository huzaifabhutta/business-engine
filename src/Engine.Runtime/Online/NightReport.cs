namespace Engine.Runtime.Online;

/// <summary>One business day at all sites.</summary>
/// <param name="Date">The day.</param>
/// <param name="Sites">Each site, by name.</param>
public sealed record NightReport(DateOnly Date, IReadOnlyList<SiteNight> Sites);
