namespace Engine.Storage.Sync;

/// <summary>What the cloud has of a site.</summary>
/// <param name="LastNumber">The last entry that it saved. The next one must follow it.</param>
/// <param name="LastFingerprint">The fingerprint of that entry, or empty if there is none.</param>
/// <param name="SettingsVersion">The newest settings of the business, or 0 if they are managed at the site.</param>
public sealed record SyncAnswer(long LastNumber, string LastFingerprint, long SettingsVersion = 0);
