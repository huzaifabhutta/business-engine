using System.Text.Json;
using App.Site.Registration;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Security;
using Engine.Storage;
using Engine.Storage.Backups;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace App.Site.Recovery;

/// <summary>
/// Shows the recovery key and restores backups while the program runs, for somebody who sits at this computer and knows the PIN of an owner. It also
/// works before a site was set up here, and while the records are damaged. The backup takes its place at the next start, so a power cut leaves
/// either the old records or the new ones.
/// </summary>
/// <param name="database">The database of this computer, or null if it is damaged.</param>
/// <param name="folder">Where it is.</param>
/// <param name="backups">The backups of each night.</param>
/// <param name="options">How the program was started.</param>
/// <param name="log">For support.</param>
internal sealed partial class RecoveryDoor(SqliteDatabase? database, DataFolder folder, BackupFolder backups, SiteNodeOptions options, ILogger log) : IAsyncDisposable
{
    /// <summary>Where the app asks which backups there are.</summary>
    public const string Address = "/screens/backups";

    /// <summary>Where it asks what is in one.</summary>
    public const string LookAddress = "/screens/backups/look";

    /// <summary>Where it asks to restore one.</summary>
    public const string RestoreAddress = "/screens/backups/restore";

    /// <summary>Where it asks for the recovery key.</summary>
    public const string KeyAddress = "/screens/recovery-key";

    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _one = new(1);
    private readonly OwnerCheck _owners = new(options.Time);
    private readonly Guid _start = new SystemIdSource(options.Time).Create();

    /// <summary>Ends when the program has to start again with the records of a backup.</summary>
    public Task Ready => _ready.Task;

    /// <summary>Adds the addresses.</summary>
    /// <param name="web">The pages of this computer.</param>
    public void Map(WebApplication web)
    {
        LocalDoor.Add(web, HttpMethods.Get, Address, async (_, cancel) => await ListAsync(cancel).ConfigureAwait(false));
        LocalDoor.Add(web, HttpMethods.Post, LookAddress, async (http, cancel) =>
        {
            var asked = await LocalDoor.ReadAsync<AskedBackup>(http, cancel).ConfigureAwait(false);
            return await AloneAsync(stop => LookAsync(asked, stop), cancel).ConfigureAwait(false);
        });
        LocalDoor.Add(web, HttpMethods.Post, RestoreAddress, async (http, cancel) =>
        {
            var asked = await LocalDoor.ReadAsync<AskedBackup>(http, cancel).ConfigureAwait(false);
            return await AloneAsync(stop => RestoreAsync(asked, stop), cancel).ConfigureAwait(false);
        });
        LocalDoor.Add(web, HttpMethods.Post, KeyAddress, async (http, cancel) =>
        {
            var asked = await LocalDoor.ReadAsync<AskedKey>(http, cancel).ConfigureAwait(false);
            await _owners.RequireAsync(database ?? throw Damaged(), new SecretText(asked.Pin ?? string.Empty), cancel).ConfigureAwait(false);
            LogShown(log);
            return new { key = folder.ReadRecoveryKey(new SystemSecretSource()).Text.Reveal() };
        });
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);

        // Whoever is in between ends first. Otherwise a half-made file would stay open.
        await _one.WaitAsync().ConfigureAwait(false);
        _one.Dispose();
        _stop.Dispose();
    }

    private static RefusedException Damaged() => new("site.damaged", "The records on this computer are damaged.");

    private async Task<RestoreChoices> ListAsync(CancellationToken cancel)
    {
        var sends = options.Cloud is not null && (database is null || await database.IsSendingToCloudAsync(cancel).ConfigureAwait(false));
        return new RestoreChoices(_start, sends, [.. backups.List().Select(b => new BackupChoice(b.File, b.MadeAt))]);
    }

    /// <summary>Only one at a time, because all use the same place for the opened backup.</summary>
    private async Task<object?> AloneAsync(Func<CancellationToken, Task<object?>> work, CancellationToken cancel)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel, _stop.Token);
        await _one.WaitAsync(stop.Token).ConfigureAwait(false);
        try
        {
            return await work(stop.Token).ConfigureAwait(false);
        }
        catch (Exception problem) when (problem is IOException and not BackupException or UnauthorizedAccessException)
        {
            LogProblem(log, problem);
            throw new BackupException("backup.not-readable", $"The backup could not be read. {problem.Message}");
        }
        finally
        {
            _one.Release();
        }
    }

    private async Task<object?> LookAsync(AskedBackup asked, CancellationToken cancel)
    {
        using var candidate = folder.CreateCandidate();
        var backup = await OpenAsync(asked, candidate, cancel).ConfigureAwait(false);
        int? lost = database is null || await database.FindSiteAsync(cancel).ConfigureAwait(false) is null ? null
            : Math.Max(0, await database.CountDocumentsAsync(cancel).ConfigureAwait(false) - await backup.Database.CountDocumentsAsync(cancel).ConfigureAwait(false));
        var sends = options.Cloud is not null && await backup.Database.IsSendingToCloudAsync(cancel).ConfigureAwait(false);
        return new BackupContent(backup.BusinessId, backup.SiteId, await ReadNameAsync(backup, cancel).ConfigureAwait(false), backup.RecordsUntil, lost, sends);
    }

    private async Task<object?> RestoreAsync(AskedBackup asked, CancellationToken cancel)
    {
        if (_ready.Task.IsCompleted) return new { started = true };
        if (asked.DeviceKey is not { Length: >= LongSecret.MinimumLength } deviceKey) throw new RefusedException("device.key-weak", "The key of the device is too short.");
        var pin = new SecretText(asked.Pin ?? string.Empty);

        // Whoever owns this place now decides, and not somebody who owned it when the backup was made.
        var isInUse = database is not null && await database.FindSiteAsync(cancel).ConfigureAwait(false) is not null;
        if (isInUse) await _owners.RequireAsync(database!, pin, cancel).ConfigureAwait(false);
        using var candidate = folder.CreateCandidate();
        var backup = await OpenAsync(asked, candidate, cancel).ConfigureAwait(false);
        if (!isInUse) await _owners.RequireAsync(backup.Database, pin, cancel).ConfigureAwait(false);

        var restored = await SiteRestore.FinishAsync(options, backup, new SecretText(deviceKey), cancel).ConfigureAwait(false);
        candidate.Close();
        SiteRestore.KeepKey(folder, backup);
        folder.BeginRestored(candidate, backup.NodeId, options.Time.GetUtcNow());
        LogRestored(log, restored.RecordsUntil, restored.DoubtfulInvoices);
        _ready.TrySetResult();
        return new { started = true };
    }

    /// <summary>Opens it, and refuses the records of another branch while this one works.</summary>
    private async Task<OpenedBackup> OpenAsync(AskedBackup asked, CandidateFile candidate, CancellationToken cancel)
    {
        if (asked.File is not { Length: > 0 } file) throw new JsonException("The question names no file.");
        var backup = await SiteRestore.OpenAsync(options, folder, candidate, file, () => asked.Key, cancel).ConfigureAwait(false);
        if (database is not null && await database.FindSiteAsync(cancel).ConfigureAwait(false) is { } here && here.SiteId != backup.SiteId)
            throw new BackupException("backup.other-branch", "This backup is from another branch. It cannot replace the records of this one.");
        return backup;
    }

    private static async Task<string> ReadNameAsync(OpenedBackup backup, CancellationToken cancel)
    {
        var transaction = await backup.Database.BeginReadAsync(backup.BusinessId, backup.SiteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false)) return (await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false))!.SiteName;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "An owner looked at the recovery key.")]
    private static partial void LogShown(ILogger log);

    [LoggerMessage(Level = LogLevel.Warning, Message = "An owner restored a backup with the records until {Until}. {Doubtful} invoices have to be looked up at the tax authority.")]
    private static partial void LogRestored(ILogger log, DateTimeOffset until, int doubtful);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A backup could not be read.")]
    private static partial void LogProblem(ILogger log, Exception problem);

    private sealed record AskedBackup(string? File = null, string? Key = null, string? Pin = null, string? DeviceKey = null);

    private sealed record AskedKey(string? Pin = null);
}
