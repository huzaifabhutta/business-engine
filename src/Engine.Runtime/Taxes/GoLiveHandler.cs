using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Commands;
using Engine.Runtime.Licences;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Carries out <see cref="GoLive"/>.</summary>
/// <param name="connectors">The tax authorities that the program can send to.</param>
/// <param name="start">Begins the real records, or null where no site can go live, such as in the cloud.</param>
/// <param name="licences">Checks whether something new may begin, or null if this program asks for no licence.</param>
public sealed class GoLiveHandler(IReadOnlyList<ITaxConnector> connectors, ILiveStart? start, LicenceGuard? licences) : CommandHandler<GoLive, bool>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool HasEvent => false;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(GoLive command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (start is null) throw new RefusedException("tax.live-elsewhere", "A site goes live at its own computer.");
        if (moment.Settings.Mode == OperatingMode.Live) throw new RefusedException("tax.live-already", "This site already makes real invoices.");
        var known = await TaxConnectionReader.ReadAsync(connectors, moment, transaction, cancel).ConfigureAwait(false);
        if (command.IsConnected && (moment.Settings.Submission is null || known.Stations.Count == 0 || known.Categories.Any(c => c.Classification is null)
            || known.Stations.Any(s => string.IsNullOrWhiteSpace(command.Registrations.GetValueOrDefault(s.Code)))))
        {
            throw new RefusedException("tax.connection-incomplete", "Every station needs its number for real sales, and every kind of tax needs its code.");
        }

        if (!known.AreRatesConfirmed) throw new RefusedException("tax.rate-unconfirmed", "Real sales need tax rates that somebody has confirmed.");
        if (licences is not null) await licences.RequireForRealAsync(moment, transaction, cancel).ConfigureAwait(false);
        await CheckNothingIsOpenAsync(moment, transaction, cancel).ConfigureAwait(false);
        var tested = await transaction.Tax.ReadTestedAsync(cancel).ConfigureAwait(false);
        var codes = moment.Settings.Submission?.Classifications ?? new Dictionary<string, string>();
        var real = command.IsConnected
            ? await TaxConnectionChange.CheckAsync(
                new TaxSubmission(OperatingMode.Live, command.Registrations, codes) { Tested = tested }, connectors, moment, transaction, cancel).ConfigureAwait(false)
            : new TaxSubmission(OperatingMode.Live, new Dictionary<string, string>(), codes) { Tested = tested, IsWithoutAuthority = true };
        await transaction.Audit.AddAsync(moment.Context, "tax.went-live", null, new { command.IsConnected, real.Registrations, real.Classifications }, cancel).ConfigureAwait(false);
        await start.PrepareAsync(real, moment, cancel).ConfigureAwait(false);
        return true;
    }

    /// <summary>What began as a test must be ended there, because the real database knows nothing about it.</summary>
    private static async Task CheckNothingIsOpenAsync(SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if ((await transaction.Orders.ReadOpenAsync(cancel).ConfigureAwait(false)).Count > 0
            || (await transaction.Invoices.ReadDueAsync(cancel).ConfigureAwait(false)).Count > 0)
        {
            throw new RefusedException("tax.live-open-orders", "Finish or cancel all open orders and unpaid invoices first.");
        }

        if ((await transaction.Documents.ListAsync(moment.BusinessDate, cancel).ConfigureAwait(false)).Count > 0)
            throw new RefusedException("tax.live-day-open", "Close the day first, so that nothing is left to do in the test database.");
    }
}
