using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Licences;
using Engine.Runtime.Modules;
using Engine.Runtime.Recovery;
using Engine.Storage;
using Engine.Storage.Sync;
using Engine.Sync;

namespace App.Site.Recovery;

/// <summary>Brings all records of a site from the cloud into a new database.</summary>
/// <param name="options">Which site node, and where the cloud is.</param>
/// <param name="computerKey">The key that the licence of this computer names, or null for a program without licences.</param>
internal sealed class RecordsDownload(SiteNodeOptions options, string? computerKey)
{
    /// <summary>After so many failures in a row, a person should look at the internet.</summary>
    private const int MostFailures = 8;

    /// <summary>Carries the messages, or null for the internet.</summary>
    public HttpMessageHandler? Handler { get; init; }

    /// <summary>Waits between two tries.</summary>
    public Func<TimeSpan, CancellationToken, Task> Wait { get; init; } = Task.Delay;

    /// <summary>Tells the person how far it is.</summary>
    public Action<string> Say { get; init; } = _ => { };

    /// <summary>Gets the number of records that just arrived.</summary>
    public Action<int> Counted { get; init; } = _ => { };

    /// <summary>Gets everything. If it is interrupted, doing the same again with the same file goes on where it was.</summary>
    /// <param name="candidate">Where the records go. Afterwards the file is complete, and nobody has it open.</param>
    /// <param name="code">Which site, and what proves that this computer may have it.</param>
    /// <param name="nodeId">The ID that this computer has in it.</param>
    /// <param name="renewAccess">Lets the owner in, because PINs and the keys of browsers never leave a computer.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The last moment that the cloud knew about.</returns>
    /// <exception cref="IOException">It did not work, and the message says why.</exception>
    public async Task<DateTimeOffset> RunAsync(
        CandidateFile candidate, ReplacementCode code, Guid nodeId, Func<CommandEngine, CommandContext, Task> renewAccess, CancellationToken cancel)
    {
        var modules = new ModuleHost(options.Modules);
        var database = Open();
        await database.PrepareAsync(modules.Structures, cancel).ConfigureAwait(false);
        if (await database.IsSendingToCloudAsync(cancel).ConfigureAwait(false))
        {
            // It was complete and stopped just before it was used. Nobody knows how far that went, so it begins again.
            candidate.Remove();
            database = Open();
            await database.PrepareAsync(modules.Structures, cancel).ConfigureAwait(false);
        }

        using var cloud = new CloudConnection(options.Cloud!, new SyncIdentity(code.BusinessId, code.SiteId, nodeId, code.Key), Handler);
        await FillAsync(database, cloud, code, cancel).ConfigureAwait(false);
        await CompareAsync(database, cloud, candidate, code, cancel).ConfigureAwait(false);

        var until = await database.FindLastEntryTimeAsync(cancel).ConfigureAwait(false);
        var engine = SiteEngine.Create(database, options, modules, new Logs.LoggedNotices(null), licences: computerKey is null ? null : new LicenceGuard(options.LicenceKeys, computerKey));
        var context = new CommandContext(Guid.NewGuid(), code.BusinessId, code.SiteId, nodeId, Guid.Empty, options.Time.GetUtcNow());
        await engine.ExecuteAsync(new ContinueSite(ContinueReason.Replaced, until), context, cancel).ConfigureAwait(false);
        await renewAccess(engine, context with { CommandId = Guid.NewGuid() }).ConfigureAwait(false);
        if (computerKey is not null) await RenewLicenceAsync(cloud, engine, computerKey, context with { CommandId = Guid.NewGuid() }, cancel).ConfigureAwait(false);
        await database.FinishFileAsync(cancel).ConfigureAwait(false);
        return until;

        SqliteDatabase Open() => new(candidate.Source, nodeId, options.Time, new SystemIdSource(options.Time));
    }

    /// <summary>The new computer should sell at once. If there is no licence for it, the records still arrive, and the program says later what is missing.</summary>
    private async Task RenewLicenceAsync(CloudConnection cloud, CommandEngine engine, string computerKey, CommandContext context, CancellationToken cancel)
    {
        try
        {
            var licence = await TryAsync(() => cloud.RenewLicenceAsync(computerKey, cancel), cancel).ConfigureAwait(false);
            await engine.ExecuteAsync(new ReceiveLicence(licence), context, cancel).ConfigureAwait(false);
        }
        catch (Exception problem) when (problem is CloudRefusedException or CommandRefusedException)
        {
            Say($"There is no licence for this computer: {problem.Message}");
        }
    }

    private async Task FillAsync(SqliteDatabase database, CloudConnection cloud, ReplacementCode code, CancellationToken cancel)
    {
        var filler = new SiteFiller(database, code.BusinessId, code.SiteId);
        var settingsVersion = 0L;
        foreach (var table in filler.Tables)
        {
            var count = 0;
            for (var isLast = false; !isLast;)
            {
                var last = await filler.FindLastAsync(table, cancel).ConfigureAwait(false);
                var rows = await TryAsync(() => cloud.ReadRowsAsync(table, last, cancel), cancel).ConfigureAwait(false);
                await filler.AddAsync(table, rows.Rows, cancel).ConfigureAwait(false);
                (count, isLast, settingsVersion) = (count + rows.Rows.Count, rows.IsLast, rows.SettingsVersion);
                Counted(rows.Rows.Count);
            }

            if (count > 0) Say($"{table}: {count}");
        }

        await filler.FinishAsync(settingsVersion, cancel).ConfigureAwait(false);
    }

    /// <summary>Nothing is used before both sides have counted the same.</summary>
    private async Task CompareAsync(SqliteDatabase database, CloudConnection cloud, CandidateFile candidate, ReplacementCode code, CancellationToken cancel)
    {
        var figures = await new SiteOutbox(database, code.BusinessId, code.SiteId, options.Time).ReadFiguresAsync(cancel).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Something already changed.");
        var differences = await TryAsync(() => cloud.CompareAsync(figures, cancel), cancel).ConfigureAwait(false);
        if (differences.Length == 0) return;
        candidate.Remove();
        throw new IOException(
            $"The records did not arrive as they are in the cloud: {differences[0].Table} has {differences[0].AtSite} here and {differences[0].InCloud} there. "
            + "They were removed. Repeat this step. If this message appears again, contact support.");
    }

    private async Task<T> TryAsync<T>(Func<Task<T>> ask, CancellationToken cancel)
    {
        for (var failures = 1; ; failures++)
        {
            try
            {
                return await ask().ConfigureAwait(false);
            }
            catch (Exception problem) when (IsBreak(problem) && !cancel.IsCancellationRequested)
            {
                if (failures == MostFailures)
                    throw new IOException("The internet connection breaks again and again. Do the same again later. It goes on where it was.", problem);
                await Wait(SyncSender.WaitAfter(failures, RandomNumberGenerator.GetInt32(50, 101)), cancel).ConfigureAwait(false);
            }
        }
    }

    // A message that was cut cannot be understood.
    private static bool IsBreak(Exception problem) => problem is HttpRequestException or SocketException or IOException or JsonException or OperationCanceledException or RefusedException { Code: "request.invalid" };
}
