using Engine.Contracts.Commands;
using Engine.Contracts.Tax;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Carries out <see cref="StartTaxRequest"/>.</summary>
public sealed class StartTaxRequestHandler : OpenCommandHandler<StartTaxRequest, bool>
{
    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(
        StartTaxRequest command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var document = await transaction.Documents.FindAsync(command.DocumentId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("tax.document-unknown", "Only a completed sale or return is sent to the tax authority.");
        if (await transaction.Tax.FindUsedInOtherModeAsync([command.Registration], document.IsTestMode, cancel).ConfigureAwait(false) is not null)
            throw new RefusedException("tax.registration-mixed", "This number of the tax authority was already used in the other mode.");

        var result = await transaction.Documents.FindTaxResultAsync(command.DocumentId, cancel).ConfigureAwait(false);
        var maySend = result?.Status == TaxStatus.Pending && !await transaction.Tax.IsUnansweredAsync(command.DocumentId, cancel).ConfigureAwait(false);
        if (maySend)
            await transaction.Tax.StartExchangeAsync(command.DocumentId, command.Registration, document.IsTestMode, command.Request, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            context, "tax.request", command.DocumentId, new { document.InvoiceNumber, command.Registration, maySend }, cancel).ConfigureAwait(false);
        return maySend;
    }
}
