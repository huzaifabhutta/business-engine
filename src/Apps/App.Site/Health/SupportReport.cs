using App.Site.Logs;

namespace App.Site.Health;

/// <summary>The answer to <see cref="ReadSupportReport"/>. Everything in it was made by the program, and nothing was typed by a person.</summary>
/// <param name="SiteId">Says to support which site it is.</param>
/// <param name="Version">The version of the program.</param>
/// <param name="System">The operating system.</param>
/// <param name="StartedAt">Since when the program runs.</param>
/// <param name="FreeBytes">How much room there is on the disk, or null if it cannot be found out.</param>
/// <param name="DatabaseBytes">How large the records are.</param>
/// <param name="Faults">What went wrong in the last 7 days.</param>
public sealed record SupportReport(
    Guid SiteId, string Version, string System, DateTimeOffset StartedAt, long? FreeBytes, long DatabaseBytes, IReadOnlyList<ReportedFault> Faults);
