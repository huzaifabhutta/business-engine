using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Json;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Jobs;

/// <summary>Carries out <see cref="RecordJobState"/>.</summary>
/// <param name="time">The clock.</param>
public sealed class RecordJobStateHandler(TimeProvider time) : OpenCommandHandler<RecordJobState, bool>
{
    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(
        RecordJobState command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
            ?? throw new RefusedException("settings.missing", "This site is not set up yet.");
        var job = await transaction.Jobs.FindAsync(command.JobId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("job.unknown", "This job does not exist.");
        var isSaved = command.State > job.State;
        await transaction.Audit.AddAsync(context, "job.marked", job.JobId, new { command.State, isSaved }, cancel).ConfigureAwait(false);
        if (!isSaved) return false;

        await transaction.Jobs.SaveAsync(job with { State = command.State }, cancel).ConfigureAwait(false);
        var date = await SiteMoment.FindDateAsync(settings, time.GetUtcNow(), transaction, cancel).ConfigureAwait(false);
        var content = JsonSerializer.Serialize(new { job.JobId, command.State }, EngineJson.Options);
        await transaction.Events.AddAsync(new NewEvent("job.marked", 1, date, content), cancel).ConfigureAwait(false);
        return true;
    }
}
