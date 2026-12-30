using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Carries out <see cref="GoLive"/>.</summary>
/// <param name="connectors">The tax authorities that the program can send to.</param>
public sealed class GoLiveHandler(IReadOnlyList<ITaxConnector> connectors) : CommandHandler<GoLive, int>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(GoLive command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (moment.Settings.Mode == OperatingMode.Live) throw new RefusedException("tax.live-already", "This site already makes real invoices.");
        var known = await TaxConnectionReader.ReadAsync(connectors, moment, transaction, cancel).ConfigureAwait(false);
        if (moment.Settings.Submission is not { } submission || known.Stations.Count == 0 || known.Categories.Any(c => c.Classification is null)
            || known.Stations.Any(s => string.IsNullOrWhiteSpace(command.Registrations.GetValueOrDefault(s.Code))))
        {
            throw new RefusedException("tax.connection-incomplete", "Every station needs its number for real sales, and every kind of tax needs its code.");
        }

        if (!known.AreRatesConfirmed) throw new RefusedException("tax.rate-unconfirmed", "Real sales need tax rates that somebody has confirmed.");
        await CheckNothingIsOpenAsync(moment, transaction, cancel).ConfigureAwait(false);
        return await TaxConnectionChange.ApplyAsync(
            new TaxSubmission(OperatingMode.Live, command.Registrations, submission.Classifications), "tax.went-live", connectors, moment, transaction, cancel)
            .ConfigureAwait(false);
    }

    /// <summary>What began as a test must not end as a real invoice, and no closing may add the two together.</summary>
    private static async Task CheckNothingIsOpenAsync(SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if ((await transaction.Orders.ReadOpenAsync(cancel).ConfigureAwait(false)).Count > 0
            || (await transaction.Invoices.ReadDueAsync(cancel).ConfigureAwait(false)).Count > 0)
        {
            throw new RefusedException("tax.live-open-orders", "Finish or cancel all open orders and unpaid invoices first.");
        }

        if ((await transaction.Documents.ListAsync(moment.BusinessDate, cancel).ConfigureAwait(false)).Count > 0)
            throw new RefusedException("tax.live-day-open", "Close the day first, so that its test sales stay apart from the real ones.");
    }
}
