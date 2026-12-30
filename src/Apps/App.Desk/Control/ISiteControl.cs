using App.Site.Logs;

namespace App.Desk.Control;

/// <summary>Starts and stops the system of this computer.</summary>
public interface ISiteControl
{
    /// <summary>Looks what it does now.</summary>
    /// <param name="cancel">Stops looking.</param>
    /// <returns>The state.</returns>
    Task<SiteState> ReadAsync(CancellationToken cancel);

    /// <summary>Starts it, unless it runs already.</summary>
    /// <param name="cancel">Stops the start.</param>
    /// <returns>A task that ends when it answers, or when Windows was told to start it.</returns>
    /// <exception cref="IOException">It cannot start here. The message says why.</exception>
    Task StartAsync(CancellationToken cancel);

    /// <summary>Stops it for everyone.</summary>
    /// <returns>A task that ends when everything is saved and closed.</returns>
    /// <exception cref="IOException">It cannot be stopped from here. The message says why.</exception>
    Task StopAsync();

    /// <summary>Reads what went wrong from the logs, for the time when the system itself does not answer.</summary>
    /// <param name="since">The oldest moment.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The faults, or none if this person may not read the logs.</returns>
    IReadOnlyList<ReportedFault> ReadFaults(DateTimeOffset since, CancellationToken cancel);
}
