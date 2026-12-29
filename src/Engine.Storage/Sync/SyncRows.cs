namespace Engine.Storage.Sync;

/// <summary>A part of a table, for a computer that replaces another one.</summary>
/// <param name="SettingsVersion">The version of the settings in the cloud, or 0 if the business manages them at the site.</param>
/// <param name="IsLast">Whether the table ends here.</param>
/// <param name="Rows">The rows as JSON, as the site would have written them.</param>
public sealed record SyncRows(long SettingsVersion, bool IsLast, IReadOnlyList<string> Rows);
