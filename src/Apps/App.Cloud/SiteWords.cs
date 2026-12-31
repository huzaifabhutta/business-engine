using System.Globalization;
using Engine.Core.Health;
using Engine.Core.Licences;
using Engine.Storage.Sync;

namespace App.Cloud;

/// <summary>What the program says to our support about the sites.</summary>
internal static class SiteWords
{
    /// <summary>What each warning means.</summary>
    internal static IReadOnlyDictionary<string, string> Warnings { get; } = new Dictionary<string, string>
    {
        [SiteWarnings.RecordsDamaged] = "The nightly check found damage in the records. Restore a backup or replace the computer.",
        [SiteWarnings.Replaced] = "This computer was replaced.",
        [SiteWarnings.LowDiskSpace] = "The disk is nearly full.",
        [SiteWarnings.NoBackup] = "There was no backup for more than two days.",
        [SiteWarnings.NotSynced] = "Nothing arrived for more than 24 hours. Is the computer on, and does it have internet?",
        [SiteWarnings.LicenceEnding] = "The licence ends within 7 days. Was the last month paid, and does the computer have internet?",
        [SiteWarnings.LicenceEnded] = "The licence has ended. No new orders can be started there.",
        [SiteWarnings.LicenceMissing] = "The computer has no licence. No new orders can be started there.",
    };

    public static string Describe(IReadOnlyList<SiteOverview> sites, DateTimeOffset now) => sites.Count == 0
        ? "No site may send its records here yet."
        : string.Join(
            Environment.NewLine,
            [$"Sites: {sites.Count}. Somebody has to look at: {sites.Count(s => s.NeedsHelp)}.", .. sites.SelectMany(s => Describe(s, now))]);

    /// <summary>What was agreed about a licence.</summary>
    public static string Describe(LicenceTerms terms) => (terms.PaidUntil is { } paid ? $"Paid until {Write(paid)}." : "The free days begin with the first real sale.")
        + (terms.IsStopped ? " It is not renewed any more." : " The computer renews it by itself, at the latest tomorrow.");

    private static string Describe(SiteLicence licence, DateTimeOffset now) =>
        (licence.Terms.PaidUntil is { } paid ? $"paid until {Write(paid)}" : "in its free days")
        + (licence.IssuedAt is { } issued ? $", renewed {Write(issued, now)}" : ", never renewed")
        + (licence.ValidUntil is { } end ? $", valid until {Write(DateOnly.FromDateTime(end.UtcDateTime))}" : string.Empty)
        + (licence.Terms.IsStopped ? ", STOPPED by support" : string.Empty);

    private static string Write(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static IEnumerable<string> Describe(SiteOverview site, DateTimeOffset now)
    {
        yield return string.Empty;
        yield return $"{(site.NeedsHelp ? "! " : string.Empty)}{site.Name ?? "Never connected"}   {site.BusinessId} {site.SiteId}";
        yield return $"    version {site.Computer?.ProgramVersion ?? "unknown"}, last sync {Write(site.LastSyncAt, now)}, errors in 24 hours: {Write(site.Computer?.ErrorCount)}";
        yield return $"    waiting for a tax number: {site.WaitingInvoices}, to be decided by a manager: {site.UndecidedInvoices}";
        yield return $"    licence: {(site.Licence is { } licence ? Describe(licence, now) : "none yet")}";
        if (site is { Name: not null, IsComplete: false }) yield return "    The first copy of its records has not all arrived yet.";
        if (site.Differences > 0) yield return $"    - The last comparison found {site.Differences} differences between the site and the cloud.";
        foreach (var warning in site.Warnings) yield return $"    - {Warnings[warning]}";
        if (site.Computer?.BackupProblem is { } problem) yield return $"    - The last backup failed: {problem}";
    }

    private static string Write(long? count) => count?.ToString(CultureInfo.InvariantCulture) ?? "unknown";

    private static string Write(DateTimeOffset? time, DateTimeOffset now) => time is not { } at ? "never" : (now - at) switch
    {
        { TotalMinutes: < 2 } => "just now",
        { TotalHours: < 2 } ago => $"{(int)ago.TotalMinutes} minutes ago",
        { TotalDays: < 2 } ago => $"{(int)ago.TotalHours} hours ago",
        var ago => $"{(int)ago.TotalDays} days ago",
    };
}
