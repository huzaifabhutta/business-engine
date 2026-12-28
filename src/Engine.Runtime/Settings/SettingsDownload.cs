namespace Engine.Runtime.Settings;

/// <summary>Settings on their way from the cloud to a site.</summary>
/// <param name="Version">The version that the site has after it applied them.</param>
/// <param name="IsComplete">Whether these are all settings. What is not among them does not exist any more.</param>
/// <param name="Rows">The rows as they are now.</param>
public sealed record SettingsDownload(long Version, bool IsComplete, IReadOnlyList<SettingsRow> Rows);
