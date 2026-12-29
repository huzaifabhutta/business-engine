using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Contracts.Tax;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Json;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Recovery;

/// <summary>Carries out <see cref="ContinueSite"/>. The result is how many invoices a manager has to look up at the tax authority.</summary>
/// <param name="time">The clock.</param>
public sealed class ContinueSiteHandler(TimeProvider time) : OpenCommandHandler<ContinueSite, int>
{
    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(ContinueSite command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
            ?? throw new RefusedException("settings.missing", "These records belong to no site.");

        // What waited when the backup was made was probably sent soon after. Sending it again would make a second invoice.
        var doubtful = command.Reason == ContinueReason.Restored ? await transaction.Tax.DoubtWaitingAsync(TaxReasons.Restored, cancel).ConfigureAwait(false) : 0;

        // Also takes the code for the numbers of this computer, so that the cloud and support see it from the start.
        var code = await transaction.Counters.ReadNodeCodeAsync(cancel).ConfigureAwait(false);
        var details = new { command.Reason, command.RecordsUntil, code, doubtful };
        await transaction.Audit.AddAsync(context, "site.continued", null, details, cancel).ConfigureAwait(false);
        var date = await SiteMoment.FindDateAsync(settings, time.GetUtcNow(), transaction, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync(new NewEvent("site.continued", 1, date, JsonSerializer.Serialize(details, EngineJson.Options)), cancel)
            .ConfigureAwait(false);
        return doubtful;
    }
}
