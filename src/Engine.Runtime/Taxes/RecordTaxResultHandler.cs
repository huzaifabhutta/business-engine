using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Contracts.Tax;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Json;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Carries out <see cref="RecordTaxResult"/>.</summary>
/// <param name="time">The clock.</param>
public sealed class RecordTaxResultHandler(TimeProvider time) : OpenCommandHandler<RecordTaxResult, bool>
{
    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(
        RecordTaxResult command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
            ?? throw new RefusedException("settings.missing", "This site is not set up yet.");
        var before = await transaction.Documents.FindTaxResultAsync(command.DocumentId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("tax.document-unknown", "Only a completed sale or return is sent to the tax authority.");

        // Only what was sent can be uncertain. The answer may have been saved while someone else was clearing up.
        var isSaved = before.Status == TaxStatus.Pending
            && (command.Result.Status != TaxStatus.Uncertain || await transaction.Tax.IsUnansweredAsync(command.DocumentId, cancel).ConfigureAwait(false));
        if (isSaved)
        {
            await transaction.Tax.EndExchangeAsync(command.DocumentId, command.Result.Status, command.Reply, cancel).ConfigureAwait(false);
            await transaction.Documents.SetTaxResultAsync(command.DocumentId, command.Result, cancel).ConfigureAwait(false);
        }

        var (status, number, reason) = (command.Result.Status, command.Result.TaxNumber, command.Result.Message);
        await transaction.Audit.AddAsync(context, "tax.result", command.DocumentId, new { status, number, reason, isSaved }, cancel).ConfigureAwait(false);
        if (!isSaved) return false;

        var date = await SiteMoment.FindDateAsync(settings, time.GetUtcNow(), transaction, cancel).ConfigureAwait(false);
        var content = JsonSerializer.Serialize(new { command.DocumentId, status, number }, EngineJson.Options);
        await transaction.Events.AddAsync(new NewEvent("tax.result", 1, date, content), cancel).ConfigureAwait(false);
        return true;
    }
}
