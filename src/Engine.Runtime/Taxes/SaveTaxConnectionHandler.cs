using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Core.Taxes;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Carries out <see cref="SaveTaxConnection"/>.</summary>
/// <param name="connectors">The tax authorities that the program can send to.</param>
public sealed class SaveTaxConnectionHandler(IReadOnlyList<ITaxConnector> connectors) : CommandHandler<SaveTaxConnection, int>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ConnectTax;

    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(SaveTaxConnection command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        // A wrong number would send real invoices in the name of another station.
        if (moment.Settings.Mode == OperatingMode.Live) moment.Require(EnginePermissions.ChangeSettings);
        var submission = new TaxSubmission(moment.Settings.Mode, command.Registrations, command.Classifications)
        {
            // A site that sells without an authority goes on like that until nothing is missing. Otherwise its invoices would wait at once.
            IsWithoutAuthority = moment.Settings is { Mode: OperatingMode.Live, Submission: null } && !await IsCompleteAsync(command, moment, transaction, cancel).ConfigureAwait(false),
        };
        return await TaxConnectionChange.ApplyAsync(submission, "tax.connection-saved", connectors, moment, transaction, cancel).ConfigureAwait(false);
    }

    private async Task<bool> IsCompleteAsync(SaveTaxConnection command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var known = await TaxConnectionReader.ReadAsync(connectors, moment, transaction, cancel).ConfigureAwait(false);
        return known.Stations.Count > 0 && known.Stations.All(s => !string.IsNullOrWhiteSpace(command.Registrations.GetValueOrDefault(s.Code)))
            && known.Categories.All(c => !string.IsNullOrWhiteSpace(command.Classifications.GetValueOrDefault(c.Category)));
    }
}
