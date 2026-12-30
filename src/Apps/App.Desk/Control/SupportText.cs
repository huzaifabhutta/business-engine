using System.Globalization;
using System.Runtime.InteropServices;
using App.Site;
using App.Site.Health;
using App.Site.Logs;

namespace App.Desk.Control;

/// <summary>
/// Writes the report for support, line by line. It is in English for support, and people read it on the screen before they send it.
/// </summary>
internal static class SupportText
{
    /// <summary>Writes it.</summary>
    /// <param name="now">When it is written.</param>
    /// <param name="parts">The state of the six parts.</param>
    /// <param name="site">What the server says, or null if it does not run or nobody may ask it.</param>
    /// <param name="serverFaults">The faults of the server.</param>
    /// <param name="ownFaults">The faults of this app.</param>
    /// <returns>A name and a text for each line.</returns>
    public static IReadOnlyList<(string Name, string Text)> Write(
        DateTimeOffset now, IReadOnlyList<PartState> parts, SupportReport? site, IReadOnlyList<ReportedFault> serverFaults, IReadOnlyList<ReportedFault> ownFaults) =>
    [
        ("Report", At(now)),
        ("Branch", site is null ? "unknown" : $"{site.SiteId}"),
        ("Version", site?.Version ?? ProgramVersion.Current),
        ("System", site?.System ?? RuntimeInformation.OSDescription),
        .. site is null ? Array.Empty<(string, string)>() :
        [
            ("Started", At(site.StartedAt)), ("Free storage", site.FreeBytes is { } free ? Size(free) : "unknown"), ("Records", Size(site.DatabaseBytes)),
        ],

        // The name of a part can be the one that somebody gave to a printer, so it stays out.
        .. parts.Select(p => (Spaced($"{p.Part}"), string.Join(", ", new[] { $"{p.Level}", p.Code, p.Count is { } count ? $"{count}" : null, p.At is { } at ? At(at) : null }.OfType<string>()))),
        .. serverFaults.Select(f => ("Server fault", Describe(f))),
        .. ownFaults.Select(f => ("App fault", Describe(f))),
    ];

    /// <summary>The same as one file.</summary>
    /// <param name="lines">The lines.</param>
    /// <returns>Text with the names below each other.</returns>
    public static string ToFile(IReadOnlyList<(string Name, string Text)> lines)
    {
        var width = lines.Max(l => l.Name.Length) + 2;
        return string.Concat(lines.Select(l => $"{l.Name.PadRight(width)}{l.Text}{Environment.NewLine}"));
    }

    private static string Describe(ReportedFault fault) =>
        string.Join(", ", new[] { At(fault.LastAt), fault.Level, fault.Source, fault.Code, fault.Place, fault.Count > 1 ? $"{fault.Count} times" : null }.Where(t => !string.IsNullOrEmpty(t)));

    private static string At(DateTimeOffset time) => time.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);

    private static string Size(long bytes) => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1_000_000.0:0.0} MB");

    private static string Spaced(string name) => string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? $" {char.ToLowerInvariant(c)}" : $"{c}"));
}
