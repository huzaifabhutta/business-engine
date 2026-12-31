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

    /// <summary>Keeps what was registered online, until the computer of the site sends its own first version.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>When it is done.</returns>
    Task AddRegisteredAsync(SiteSettings settings, CancellationToken cancel);

    /// <summary>Puts the settings of the cloud in the place of those of the site, with those of the modules.</summary>
    /// <param name="download">What the cloud sent.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The version of the cloud that the site had before, or 0 if it managed its settings itself.</returns>
    Task<long> ReplaceAsync(SettingsDownload download, CancellationToken cancel);

    /// <summary>Finds the latest version.</summary>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The settings, or null when the site has none yet.</returns>
    Task<SiteSettings?> FindLatestAsync(CancellationToken cancel);

    /// <summary>Reads the latest settings of every site of the business.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>One for each site, in no order.</returns>
    Task<IReadOnlyList<SettingsOfSite>> ReadAllSitesAsync(CancellationToken cancel);
}
