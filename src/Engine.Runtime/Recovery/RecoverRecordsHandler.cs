using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Json;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Recovery;

/// <summary>Carries out <see cref="RecoverRecords"/>.</summary>
/// <param name="time">The clock.</param>
public sealed class RecoverRecordsHandler(TimeProvider time) : OpenCommandHandler<RecoverRecords, RecoveredRecords>
{
    /// <inheritdoc/>
    protected override async Task<RecoveredRecords> HandleAsync(
        RecoverRecords command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
            ?? throw new RefusedException("settings.missing", "This site is not set up yet.");
        var today = await SiteMoment.FindDateAsync(settings, time.GetUtcNow(), transaction, cancel).ConfigureAwait(false);
        var added = await transaction.Recovery.AddAsync(command.Records, today, cancel).ConfigureAwait(false);

        var from = command.Records.Nodes;
        await transaction.Audit.AddAsync(context, "site.records-recovered", null, new { from, added, command.Records.SettingsCount }, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync(new NewEvent("site.records-recovered", 1, today, JsonSerializer.Serialize(added, EngineJson.Options)), cancel)
            .ConfigureAwait(false);
        return added;
    }
}
