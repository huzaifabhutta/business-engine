using Engine.Contracts.Commands;

namespace Engine.Runtime.Settings;

/// <summary>Saves a new version of a site's settings and uses it from now on. Returns the version.</summary>
/// <param name="Settings">All settings, not only the changed ones.</param>
public sealed record ApplySettings(SiteSettings Settings) : ICommand<int>;
