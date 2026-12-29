using Engine.Contracts.Commands;
using Engine.Contracts.Tax;
using Engine.Runtime;
using Engine.Runtime.Taxes;
using Engine.Storage;
using Microsoft.Extensions.Logging;

namespace App.Site;

/// <summary>Sends invoices to the tax authority in the background, from the moment the site is set up until the program stops.</summary>
internal sealed partial class TaxSending : IAsyncDisposable
{
    private static readonly TimeSpan UntilSetUp = TimeSpan.FromMilliseconds(500);

    private readonly CancellationTokenSource _stop = new();
    private readonly Task _work;

    /// <summary>Starts at once.</summary>
    public TaxSending(
        SqliteDatabase database, IEngine engine, Func<Guid, Task> nextChange, IReadOnlyList<ITaxConnector> connectors, Guid nodeId, IIdSource ids, TaxSenderTimes times,
        ILogger<TaxSending> log) =>
        _work = Task.Run(() => RunAsync(database, engine, nextChange, connectors, nodeId, ids, times, log));

    public async ValueTask DisposeAsync()
    {
        // A node may be stopped twice.
        if (!_stop.IsCancellationRequested) await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        _stop.Dispose();
    }

    private async Task RunAsync(
        SqliteDatabase database, IEngine engine, Func<Guid, Task> nextChange, IReadOnlyList<ITaxConnector> connectors, Guid nodeId, IIdSource ids, TaxSenderTimes times, ILogger log)
    {
        try
        {
            (Guid BusinessId, Guid SiteId)? found;
            while ((found = await database.FindSiteAsync(_stop.Token).ConfigureAwait(false)) is null)
                await Task.Delay(UntilSetUp, _stop.Token).ConfigureAwait(false);

            // How long an answer takes is real time, also where the clock of the business is not.
            var (businessId, siteId) = found.Value;
            await new TaxSender(database, engine, connectors, new TaxSenderSite(businessId, siteId, nodeId, ids), TimeProvider.System, times, p => LogProblem(log, p))
                .RunAsync(() => nextChange(siteId), _stop.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            // The program stops before the site was set up.
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Sending an invoice to the tax authority failed")]
    private static partial void LogProblem(ILogger log, Exception problem);
}
