using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Carries out <see cref="SendInvoiceAgain"/>. It keeps its place, so it goes out before later ones.</summary>
public sealed class SendInvoiceAgainHandler : CommandHandler<SendInvoiceAgain, bool>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageTax;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(SendInvoiceAgain command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var decision = await TaxDecision.FindAsync(command.DocumentId, transaction, cancel).ConfigureAwait(false);
        await decision.SaveAsync("tax.sent-again", new TaxResult(TaxStatus.Pending, null, null, null), moment, transaction, cancel).ConfigureAwait(false);
        return true;
    }
}
