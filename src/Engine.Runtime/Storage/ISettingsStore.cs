using Engine.Runtime.Settings;

namespace Engine.Runtime.Storage;

/// <summary>All versions of a site's settings.</summary>
public interface ISettingsStore
{
    /// <summary>Adds a version, which is used from now on.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>1 for the first version.</returns>
    Task<int> AddAsync(SiteSettings settings, CancellationToken cancel);

    /// <summary>Finds the latest version.</summary>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The settings, or null when the site has none yet.</returns>
    Task<SiteSettings?> FindLatestAsync(CancellationToken cancel);
}
