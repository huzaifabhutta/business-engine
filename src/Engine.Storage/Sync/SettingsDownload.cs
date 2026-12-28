namespace Engine.Storage.Sync;

/// <summary>Settings on their way to a site.</summary>
/// <param name="Version">The version that the site has after it applied them.</param>
/// <param name="IsComplete">Whether these are all settings. What is not among them does not exist any more.</param>
/// <param name="Rows">The rows as they are now.</param>
public sealed record SettingsDownload(long Version, bool IsComplete, IReadOnlyList<SyncEntry> Rows);
