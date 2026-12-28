namespace Engine.Runtime.Settings;

/// <summary>The latest settings of one site of a business.</summary>
/// <param name="SiteId">The site.</param>
/// <param name="Settings">Its settings.</param>
public sealed record SettingsOfSite(Guid SiteId, SiteSettings Settings);
