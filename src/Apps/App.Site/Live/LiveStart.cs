using Engine.Runtime.Modules;
using Engine.Runtime.Recovery;
using Engine.Runtime.Settings;
using Engine.Runtime.Taxes;
using Engine.Storage;
using Engine.Storage.Sync;

namespace App.Site.Live;

/// <summary>
/// Makes the real database of a site beside the one for testing. When it is complete, a marker in the folder says so, and the next start puts
/// it in its place. So the site is either still testing or completely live, whatever happens in between.
/// </summary>
/// <param name="tested">The database for testing, which has the settings.</param>
/// <param name="folder">Where both are.</param>
/// <param name="options">How the program was started.</param>
/// <param name="modules">The modules of the program.</param>
internal sealed class LiveStart(SqliteDatabase tested, DataFolder folder, SiteNodeOptions options, ModuleHost modules) : ILiveStart
{
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Ends when the program has to start again with the real database.</summary>
    public Task Ready => _ready.Task;

    /// <inheritdoc/>
    public async Task PrepareAsync(TaxSubmission connection, SiteMoment moment, CancellationToken cancel)
    {
        using var candidate = folder.CreateReal();
        var (ids, now) = (new SystemIdSource(options.Time), options.Time.GetUtcNow());
        var nodeId = ids.Create();
        var real = new SqliteDatabase(candidate.Source, nodeId, options.Time, ids);
        await real.PrepareAsync(modules.Structures, cancel).ConfigureAwait(false);
        await SettingsCopy.CopyAsync(tested, real, connection, moment.Operator.UserId, now, cancel).ConfigureAwait(false);

        // The first entry of the real records says who began with them.
        var context = moment.Context with { CommandId = ids.Create() };
        await SiteEngine.Create(real, options, modules, new Logs.LoggedNotices(null)).ExecuteAsync(new ContinueSite(ContinueReason.WentLive, now), context, cancel).ConfigureAwait(false);
        await real.FinishFileAsync(cancel).ConfigureAwait(false);
        if (await SqliteDatabase.FindDamageAsync(candidate.Source, cancel).ConfigureAwait(false) is { } damage)
            throw new IOException($"The real database could not be written. The site goes on testing. {damage}");

        folder.BeginLive(candidate, nodeId, now);
        _ready.TrySetResult();
    }
}
