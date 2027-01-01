using System.Net.Sockets;
using Engine.Contracts.Security;
using Engine.Storage;
using Engine.Storage.Backups;
using Engine.Storage.Sync;
using Engine.Sync;
using Microsoft.Extensions.Logging;

namespace App.Site.Backups;

/// <summary>
/// Gives the recovery key of this computer to the online service, at the start and then every day. If the computer burns, somebody of our team can
/// still open a backup that is on another disk.
/// </summary>
internal sealed partial class RecoveryKeySending : IAsyncDisposable
{
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    private readonly CancellationTokenSource _stop = new();
    private readonly SqliteDatabase _database;
    private readonly (Uri Address, Guid NodeId, Func<SecretText?> FindKey) _cloud;
    private readonly Func<RecoveryKey> _read;
    private readonly TimeProvider _time;
    private readonly ILogger _log;
    private readonly Task _work;

    /// <summary>Starts to send.</summary>
    /// <param name="database">The database of the site.</param>
    /// <param name="cloud">The address of the online service, this computer, and the key of the site for the service.</param>
    /// <param name="read">Reads the recovery key.</param>
    /// <param name="time">The clock.</param>
    /// <param name="pause">How long to wait after a failure.</param>
    /// <param name="log">Where problems go.</param>
    public RecoveryKeySending(
        SqliteDatabase database, (Uri Address, Guid NodeId, Func<SecretText?> FindKey) cloud, Func<RecoveryKey> read, TimeProvider time, TimeSpan pause, ILogger<RecoveryKeySending> log)
    {
        (_database, _cloud, _read, _time, _log) = (database, cloud, read, time, log);
        _work = Task.Run(() => RunAsync(pause));
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        _stop.Dispose();
    }

    private async Task RunAsync(TimeSpan pause)
    {
        try
        {
            while (true) await Task.Delay(await SendAsync(_stop.Token).ConfigureAwait(false) ? Day : pause, _time, _stop.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            // The program stops.
        }
    }

    /// <summary>Whether the service has the key now.</summary>
    private async Task<bool> SendAsync(CancellationToken cancel)
    {
        try
        {
            if (await _database.FindSiteAsync(cancel).ConfigureAwait(false) is not { } site || _cloud.FindKey() is not { } key) return false;
            using var connection = new CloudConnection(_cloud.Address, new SyncIdentity(site.BusinessId, site.SiteId, _cloud.NodeId, key));
            await connection.KeepRecoveryKeyAsync(_read().Text, cancel).ConfigureAwait(false);
            return true;
        }
        catch (Exception problem) when (problem is HttpRequestException or SocketException or IOException or CloudRefusedException || (problem is OperationCanceledException && !cancel.IsCancellationRequested))
        {
            // Without internet this happens all the time, and the next try comes by itself. The message never has the key in it.
            LogProblem(_log, problem.Message);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "The recovery key was not sent yet: {Reason}")]
    private static partial void LogProblem(ILogger log, string reason);
}
