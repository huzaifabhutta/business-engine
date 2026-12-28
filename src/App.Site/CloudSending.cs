using System.Security.Cryptography;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Runtime.Settings;
using Engine.Storage;
using Engine.Storage.Sync;
using Engine.Sync;
using Microsoft.Extensions.Logging;

namespace App.Site;

/// <summary>Sends to the cloud in the background, from the moment the site is set up until the program stops.</summary>
internal sealed partial class CloudSending : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _work;

    /// <summary>Starts at once.</summary>
    public CloudSending(SqliteDatabase database, IEngine engine, Uri cloud, Guid nodeId, SecretText key, TimeProvider time, ILogger<CloudSending> log) =>
        _work = Task.Run(() => RunAsync(database, engine, cloud, nodeId, key, time, log));

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        _stop.Dispose();
    }

    private async Task RunAsync(SqliteDatabase database, IEngine engine, Uri cloud, Guid nodeId, SecretText key, TimeProvider time, ILogger log)
    {
        try
        {
            (Guid BusinessId, Guid SiteId)? site;
            while ((site = await database.FindSiteAsync(_stop.Token).ConfigureAwait(false)) is null)
                await Task.Delay(SyncSender.Pause, time, _stop.Token).ConfigureAwait(false);

            var (businessId, siteId) = site.Value;
            using var connection = new CloudConnection(cloud, new SyncIdentity(businessId, siteId, nodeId, key));
            await new SyncSender(
                new SiteOutbox(database, businessId, siteId, time), connection, ReceiveAsync, (duration, cancel) => Task.Delay(duration, time, cancel),
                () => RandomNumberGenerator.GetInt32(50, 101), (code, problem) => LogProblem(log, code, problem.Message)).RunAsync(_stop.Token).ConfigureAwait(false);

            // Nobody at the site sends this, so the audit entry has no person.
            async Task ReceiveAsync(SettingsDownload download, CancellationToken cancel)
            {
                var context = new CommandContext(Guid.NewGuid(), businessId, siteId, nodeId, Guid.Empty, time.GetUtcNow());
                if (await engine.ExecuteAsync(new ReceiveSettings(download), context, cancel).ConfigureAwait(false)) LogSettings(log, download.Version);
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            // The program stops before the site was set up.
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "The settings of the cloud are used now, version {Version}")]
    private static partial void LogSettings(ILogger log, long version);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sending to the cloud does not work: {Code}. {Reason}")]
    private static partial void LogProblem(ILogger log, string code, string reason);
}
