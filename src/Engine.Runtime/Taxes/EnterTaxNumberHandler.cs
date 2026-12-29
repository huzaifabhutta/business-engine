using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Carries out <see cref="EnterTaxNumber"/>.</summary>
/// <param name="connectors">They know what a number of each authority looks like.</param>
public sealed class EnterTaxNumberHandler(IReadOnlyList<ITaxConnector> connectors) : CommandHandler<EnterTaxNumber, TaxResult>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageTax;

    /// <inheritdoc/>
    protected override async Task<TaxResult> HandleAsync(EnterTaxNumber command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var decision = await TaxDecision.FindAsync(command.DocumentId, transaction, cancel).ConfigureAwait(false);
        var connector = connectors.FirstOrDefault(c => c.Authority == moment.Settings.Authority.Code);
        var result = connector?.Recognise(command.TaxNumber.Trim())
            ?? throw new RefusedException("tax.number-invalid", "This is not a number of the tax authority.");

        // The same number for two sales would hide that one of them was never reported.
        if (await transaction.Tax.FindInvoiceWithAsync(result.TaxNumber!, cancel).ConfigureAwait(false) is { } other)
            throw new RefusedException("tax.number-used", $"This number already belongs to {other}.");
        await decision.SaveAsync("tax.number-entered", result, moment, transaction, cancel).ConfigureAwait(false);
        return result;
    }
}
