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

/// <summary>Makes a new computer the main computer of a site whose old one broke. All records come from the cloud.</summary>
/// <param name="options">Which site node, and where the cloud is.</param>
/// <param name="askForCode">Asks a person for the code that support made.</param>
/// <param name="say">Tells the person how far it is.</param>
internal sealed class SiteReplacement(SiteNodeOptions options, Func<string?> askForCode, Action<string> say)
{
    /// <summary>After so many failures in a row, a person should look at the internet.</summary>
    private const int MostFailures = 8;

    /// <summary>Carries the messages, or null for the internet.</summary>
    public HttpMessageHandler? Handler { get; init; }

    /// <summary>Waits between two tries.</summary>
    public Func<TimeSpan, CancellationToken, Task> Wait { get; init; } = (time, cancel) => Task.Delay(time, cancel);

    /// <summary>Gets everything. If it is interrupted, doing the same again goes on where it was.</summary>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>What to tell the person.</returns>
    /// <exception cref="IOException">It did not work, and the message says why.</exception>
    public async Task<ReplacedSite> RunAsync(CancellationToken cancel)
    {
        using var folder = DataFolder.Open(options.DataFolder, options.Protection);
        if (!folder.IsBeingReplaced && await HasSiteAsync(folder, cancel).ConfigureAwait(false))
            throw new IOException($"There are already records of a site in {options.DataFolder}. A new computer begins with an empty folder.");

        var (code, nodeId) = folder.FindReplacement() ?? Begin(folder);
        using var candidate = folder.CreateDownload();
        try
        {
            return await RunAsync(folder, candidate, code, nodeId, cancel).ConfigureAwait(false);
        }
        catch (CloudRefusedException refusal)
        {
            // This code will never work again. The next one may be for another site.
            if (refusal.Code is "sync.unknown-site" or "sync.replaced" or "sync.other-computer") folder.ForgetReplacement();
            throw new IOException($"The cloud refuses this computer: {refusal.Message} Ask support for a new code.", refusal);
        }
        catch (RefusedException refusal)
        {
            throw new IOException(refusal.Message, refusal);
        }
    }

    private (ReplacementCode Code, Guid NodeId) Begin(DataFolder folder)
    {
        var code = ReplacementCode.Read(askForCode()) ?? throw new IOException("This is not a code of our support. It has three parts with a dot between them.");
        var nodeId = new SystemIdSource(options.Time).Create();
        folder.SaveReplacement(code, nodeId);
        return (code, nodeId);
    }

    private async Task<ReplacedSite> RunAsync(DataFolder folder, CandidateFile candidate, ReplacementCode code, Guid nodeId, CancellationToken cancel)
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
        var computerKey = folder.FindComputerKey(options.LicenceKeys);
        var engine = SiteEngine.Create(database, options, modules, new Logs.LoggedNotices(null), licences: computerKey is null ? null : new LicenceGuard(options.LicenceKeys, computerKey));
        var context = new CommandContext(Guid.NewGuid(), code.BusinessId, code.SiteId, nodeId, Guid.Empty, options.Time.GetUtcNow());
        await engine.ExecuteAsync(new ContinueSite(ContinueReason.Replaced, until), context, cancel).ConfigureAwait(false);
        var access = await SiteAccess.RenewAsync(engine, context with { CommandId = Guid.NewGuid() }, null, options.Address, cancel).ConfigureAwait(false);
        if (computerKey is not null) await RenewLicenceAsync(cloud, engine, computerKey, context with { CommandId = Guid.NewGuid() }, cancel).ConfigureAwait(false);
        await database.FinishFileAsync(cancel).ConfigureAwait(false);
        folder.SaveCloudKey(code.Key);
        folder.Replace(candidate, nodeId, options.Time.GetUtcNow());
        folder.ForgetReplacement();
        return new ReplacedSite(until, access);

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
            say($"There is no licence for this computer: {problem.Message}");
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
            }

            if (count > 0) say($"{table}: {count}");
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

    private async Task<bool> HasSiteAsync(DataFolder folder, CancellationToken cancel)
    {
        if (!File.Exists(folder.Database)) return false;
        using var file = new OpenedFile(folder.Database);
        if (await SqliteDatabase.FindDamageAsync(file.Source, cancel).ConfigureAwait(false) is not null) return true;
        var database = new SqliteDatabase(file.Source, Guid.Empty, options.Time, new SystemIdSource(options.Time));
        await database.PrepareAsync(new ModuleHost(options.Modules).Structures, cancel).ConfigureAwait(false);
        return await database.FindSiteAsync(cancel).ConfigureAwait(false) is not null;
    }
}

/// <summary>What the new computer has.</summary>
/// <param name="RecordsUntil">The last moment that the cloud knew about.</param>
/// <param name="Access">How the owner gets in.</param>
internal sealed record ReplacedSite(DateTimeOffset RecordsUntil, NewAccess Access);
