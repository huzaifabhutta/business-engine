using System.Security.Cryptography;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Taxes;
using Engine.Runtime.Requests;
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
    public CloudSending(
        SqliteDatabase database, IEngine engine, Func<Guid, Task> nextChange, Uri cloud, Guid nodeId, SecretText key, TimeProvider time, ILogger<CloudSending> log) =>
        _work = Task.Run(() => RunAsync(database, engine, nextChange, cloud, nodeId, key, time, log));

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        _stop.Dispose();
    }

    private async Task RunAsync(
        SqliteDatabase database, IEngine engine, Func<Guid, Task> nextChange, Uri cloud, Guid nodeId, SecretText key, TimeProvider time, ILogger log)
    {
        try
        {
            (Guid BusinessId, Guid SiteId)? site;
            while ((site = await database.FindSiteAsync(_stop.Token).ConfigureAwait(false)) is null)
                await Task.Delay(SyncSender.Pause, time, _stop.Token).ConfigureAwait(false);

            // Nobody outside should take a test sale for a real one. When an owner goes live, the program begins again with the real database.
            if (await database.FindModeAsync(_stop.Token).ConfigureAwait(false) == OperatingMode.Test)
            {
                LogTesting(log);
                return;
            }

            var (businessId, siteId) = site.Value;
            using var connection = new CloudConnection(cloud, new SyncIdentity(businessId, siteId, nodeId, key));
            var sender = new SyncSender(
                new SiteOutbox(database, businessId, siteId, time), connection, ReceiveAsync, () => nextChange(siteId), WaitAsync, ChoosePercent,
                (code, problem) => LogProblem(log, code, problem.Message));

            // While there is no connection, the sender already says so.
            var requests = new RequestReceiver(
                new WaitingRequests(database, businessId, siteId), connection,
                (list, cancel) => engine.ExecuteAsync(new ReceiveRequests(list.Requests) { Calls = list.Calls, OwnerAnswers = list.OwnerAnswers }, CreateContext(), cancel), () => nextChange(siteId), WaitAsync, ChoosePercent,
                problem => LogRequests(log, problem));
            await Task.WhenAll(sender.RunAsync(_stop.Token), requests.RunAsync(_stop.Token)).ConfigureAwait(false);

            Task WaitAsync(TimeSpan duration, CancellationToken cancel) => Task.Delay(duration, time, cancel);
            static int ChoosePercent() => RandomNumberGenerator.GetInt32(50, 101);

            // Nobody at the site sends these commands, so the audit entries have no person.
            CommandContext CreateContext() => new(Guid.NewGuid(), businessId, siteId, nodeId, Guid.Empty, time.GetUtcNow());
            async Task ReceiveAsync(SettingsDownload download, CancellationToken cancel)
            {
                if (await engine.ExecuteAsync(new ReceiveSettings(download), CreateContext(), cancel).ConfigureAwait(false)) LogSettings(log, download.Version);
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            // The program stops before the site was set up.
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Nothing is sent to the cloud before this site goes live.")]
    private static partial void LogTesting(ILogger log);

    [LoggerMessage(Level = LogLevel.Information, Message = "The settings of the cloud are used now, version {Version}")]
    private static partial void LogSettings(ILogger log, long version);

    [LoggerMessage(Level = LogLevel.Error, Message = "Orders from the internet could not be received")]
    private static partial void LogRequests(ILogger log, Exception problem);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sending to the cloud does not work: {Code}. {Reason}")]
    private static partial void LogProblem(ILogger log, string code, string reason);
}
