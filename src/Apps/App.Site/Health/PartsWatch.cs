using App.Site.Printing;
using App.Site.Sharing;
using Engine.Contracts.Security;
using Engine.Contracts.Sync;
using Engine.Contracts.Tax;
using Engine.Core.Health;
using Engine.Core.Licences;
using Engine.Core.Taxes;
using Engine.Runtime.Licences;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;
using Engine.Storage;
using Engine.Storage.Backups;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace App.Site.Health;

/// <summary>
/// Tells how the six parts of the main computer are. Only that computer itself can ask, and without a person, so that the sign beside the clock
/// is right also while nobody is signed in.
/// </summary>
/// <param name="database">The database of the site.</param>
/// <param name="printing">Knows the printers.</param>
/// <param name="sharing">Knows the network.</param>
/// <param name="backups">Where the backups are.</param>
/// <param name="readBackupProblem">Reads why the last backup failed.</param>
/// <param name="licences">Checks the licence, or null if this program asks for none, and reads why the last renewal failed.</param>
/// <param name="findKey">Finds the key for the cloud. Without one, nobody connected this computer yet.</param>
/// <param name="options">The clock, the tax connections and the address of the cloud.</param>
internal sealed class PartsWatch(
    SqliteDatabase database, SitePrinting printing, SiteSharing sharing, BackupFolder backups, Func<string?> readBackupProblem,
    (LicenceGuard? Guard, Func<string?> ReadProblem) licences, Func<SecretText?> findKey, SiteNodeOptions options)
{
    /// <summary>Where the main computer reads it.</summary>
    public const string Address = "/screens/parts.json";

    private const int Most = 200;

    /// <summary>Short breaks of the internet are normal, and nobody has to do anything about them.</summary>
    private static readonly TimeSpan LongestWithoutCopy = TimeSpan.FromHours(1);
    private static readonly TimeSpan LongestWithoutBackup = TimeSpan.FromDays(2);
    private static readonly TimeSpan LongestAnswer = TimeSpan.FromSeconds(2);
    private readonly DateTimeOffset _started = options.Time.GetUtcNow();

    /// <summary>Opens the address, for this computer only.</summary>
    /// <param name="web">The pages that only this computer reaches.</param>
    /// <param name="look">Finds out how the parts are.</param>
    public static void Map(WebApplication web, Func<CancellationToken, Task<IReadOnlyList<PartState>>> look) =>
        web.MapGet(Address, async (HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            await http.Response.WriteAsJsonAsync(await look(http.RequestAborted), http.RequestAborted);
        }).RequireHost("127.0.0.1", "localhost");

    /// <summary>What is known when the records are damaged and nothing else runs.</summary>
    /// <returns>All six parts.</returns>
    public static IReadOnlyList<PartState> Damaged() =>
        [new(SitePart.Server, PartLevel.Problem, "damaged"), .. Enum.GetValues<SitePart>().Skip(1).Select(p => new PartState(p, PartLevel.Off, "unknown"))];

    /// <summary>Looks at all parts now.</summary>
    /// <param name="cancel">Stops looking.</param>
    /// <returns>All six parts, always in the same order.</returns>
    public async Task<IReadOnlyList<PartState>> LookAsync(CancellationToken cancel)
    {
        var known = await ReadAsync(cancel).ConfigureAwait(false);
        var now = options.Time.GetUtcNow();
        return
        [
            LookAtServer(known?.Condition), LookAtSharing(), LookAtPrinters(),
            known is null ? new(SitePart.Tax, PartLevel.Off, "not-set-up") : await LookAtTaxAsync(known, cancel).ConfigureAwait(false),
            LookAtCopy(known, now), LookAtBackup(known?.Condition, now), LookAtLicence(known),
        ];
    }

    private PartState LookAtServer(SiteCondition? condition) =>
        condition?.SyncProblem == SiteCondition.ReplacedCode ? new(SitePart.Server, PartLevel.Problem, "replaced")
        : condition?.Computer?.FreeBytes < SiteCondition.LowDiskSpace ? new(SitePart.Server, PartLevel.Warning, "low-disk") { At = _started }
        : new(SitePart.Server, PartLevel.Good, "running") { At = _started };

    private PartState LookAtSharing() => sharing.Info switch
    {
        { IsOn: false } => new(SitePart.Sharing, PartLevel.Off, "off"),
        { Address: { } address } => new(SitePart.Sharing, PartLevel.Good, "on") { Name = address },
        _ => new(SitePart.Sharing, PartLevel.Problem, "no-network"),
    };

    private PartState LookAtPrinters()
    {
        var (printers, problems) = (printing.Settings.Printers, printing.Problems);
        if (printers.Count == 0) return new(SitePart.Printers, PartLevel.Off, "none");
        return printers.Where(p => problems.ContainsKey(p.Name)).ToArray() is [var first, .. var others]
            ? new(SitePart.Printers, PartLevel.Problem, $"{problems[first.Name]}") { Name = first.Name, Count = others.Length + 1 }
            : new(SitePart.Printers, PartLevel.Good, "ready") { Count = printers.Count };
    }

    private async Task<PartState> LookAtTaxAsync(Known known, CancellationToken cancel)
    {
        var settings = known.Settings;
        PartState Say(PartLevel level, string code, int? count = null) => new(SitePart.Tax, level, code) { Name = settings.Authority.Code, Count = count };

        if (settings.Submission is null) return Say(PartLevel.Off, "not-connected");
        if (options.Connectors.FirstOrDefault(c => c.Authority == settings.Authority.Code) is not { } connector) return Say(PartLevel.Problem, "no-program");
        if (known.Undecided > 0) return Say(PartLevel.Warning, "undecided", known.Undecided);
        if (!await IsReadyAsync(connector, cancel).ConfigureAwait(false))
            return known.Waiting > 0 ? Say(PartLevel.Problem, "service-off-waiting", known.Waiting) : Say(PartLevel.Warning, "service-off");
        if (known.Reason is TaxReasons.RegistrationMissing or TaxReasons.RegistrationMixed or TaxReasons.ClassificationMissing)
            return Say(PartLevel.Problem, "incomplete", known.Waiting);
        if (known.Waiting > 0) return Say(PartLevel.Good, "sending", known.Waiting);
        return Say(PartLevel.Good, settings.Mode == OperatingMode.Test ? "test" : "live");
    }

    private PartState LookAtCopy(Known? known, DateTimeOffset now)
    {
        if (options.Cloud is null || (known is not null && findKey() is null)) return new(SitePart.OnlineCopy, PartLevel.Off, "off");
        if (known is null) return new(SitePart.OnlineCopy, PartLevel.Off, "not-set-up");
        if (known.Settings.Mode == OperatingMode.Test) return new(SitePart.OnlineCopy, PartLevel.Off, "testing");
        var (last, problem) = (known.Copy.LastSuccessAt, known.Copy.Problem);
        if (problem == SiteCondition.ReplacedCode) return new(SitePart.OnlineCopy, PartLevel.Problem, "replaced");
        if (now - (last ?? known.Condition.WorkingSince) <= LongestWithoutCopy)
            return new(SitePart.OnlineCopy, PartLevel.Good, last is null ? "beginning" : "current") { At = last };
        return new(SitePart.OnlineCopy, PartLevel.Warning, last is null ? "never" : "late") { At = last };
    }

    private PartState LookAtBackup(SiteCondition? condition, DateTimeOffset now)
    {
        var last = backups.List().FirstOrDefault(b => b.MadeAt <= now)?.MadeAt;
        if (readBackupProblem() is not null) return new(SitePart.Backup, PartLevel.Problem, "failed") { At = last };
        if (condition is null) return new(SitePart.Backup, PartLevel.Off, "not-set-up");
        if (now - (last ?? condition.WorkingSince) > LongestWithoutBackup) return new(SitePart.Backup, PartLevel.Warning, last is null ? "none" : "old") { At = last };
        return new(SitePart.Backup, PartLevel.Good, last is null ? "tonight" : "made") { At = last };
    }

    /// <summary>Asks the program of the authority on this computer. Nothing is sent.</summary>
    private PartState LookAtLicence(Known? known)
    {
        if (licences.Guard is null) return new(SitePart.Licence, PartLevel.Off, "not-used");
        if (known is null) return new(SitePart.Licence, PartLevel.Off, "not-set-up");
        PartState SayLicence(PartLevel level, string code) => new(SitePart.Licence, level, code) { At = known.Licence?.ValidUntil, Name = licences.ReadProblem() };
        return known.Licence?.State switch
        {
            LicenceState.Valid => SayLicence(PartLevel.Good, "valid"),
            LicenceState.Ending => SayLicence(PartLevel.Warning, "ending"),
            LicenceState.Ended => SayLicence(PartLevel.Problem, "ended"),
            LicenceState.Missing => SayLicence(PartLevel.Problem, "missing"),
            _ => SayLicence(PartLevel.Off, "testing"),
        };
    }

    private static async Task<bool> IsReadyAsync(ITaxConnector connector, CancellationToken cancel)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(LongestAnswer);
        try
        {
            return await connector.IsReadyAsync(limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            return false;
        }
    }

    private async Task<Known?> ReadAsync(CancellationToken cancel)
    {
        if (await database.FindSiteAsync(cancel).ConfigureAwait(false) is not { } site) return null;
        IEngineTransaction transaction = await database.BeginReadAsync(site.BusinessId, site.SiteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            if (await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false) is not { } settings) return null;
            var first = await transaction.Tax.ListAsync(isWaiting: true, 1, cancel).ConfigureAwait(false);
            return new Known(
                settings, await transaction.Health.ReadAsync(cancel).ConfigureAwait(false), await transaction.SyncState.ReadAsync(cancel).ConfigureAwait(false),
                await transaction.Tax.CountWaitingAsync(cancel).ConfigureAwait(false), first is [var waiting] ? waiting.Reason : null,
                (await transaction.Tax.ListAsync(isWaiting: false, Most, cancel).ConfigureAwait(false)).Count,
                licences.Guard is { } guard ? await guard.ReadAsync(site, settings.Mode, options.Time.GetUtcNow(), transaction, cancel).ConfigureAwait(false) : null);
        }
    }

    private sealed record Known(SiteSettings Settings, SiteCondition Condition, SyncState Copy, int Waiting, string? Reason, int Undecided, LicenceCondition? Licence);
}
