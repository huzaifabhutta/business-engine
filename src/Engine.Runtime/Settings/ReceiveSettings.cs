using Engine.Contracts.Commands;

namespace Engine.Runtime.Settings;

/// <summary>
/// Replaces the settings of a site with those of the cloud. Only the program itself sends it, never a screen,
/// because nobody at the site may change what the cloud manages.
/// </summary>
/// <param name="Download">What the cloud sent.</param>
public sealed record ReceiveSettings(SettingsDownload Download) : ICommand<bool>;
