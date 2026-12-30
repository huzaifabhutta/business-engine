using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace App.Site.Logs;

/// <summary>
/// Reads faults from the logs for support. Only names from the program itself come through: anything that does not look like one is left out.
/// </summary>
internal static partial class FaultReader
{
    /// <summary>What is enough to see what happens again and again.</summary>
    private const int Most = 60;

    /// <summary>More would take too long to read, and the newest files say the most.</summary>
    private const long MostToRead = 60_000_000;

    /// <summary>Reads the faults since a moment.</summary>
    /// <param name="folder">Where the logs are.</param>
    /// <param name="since">The moment.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The same faults together, the newest first.</returns>
    public static IReadOnlyList<ReportedFault> Read(string folder, DateTimeOffset since, CancellationToken cancel)
    {
        var found = new Dictionary<(string, string, string, string?), ReportedFault>();
        var read = 0L;
        foreach (var file in FindFiles(folder, since))
        {
            if (read > 0 && read + file.Length > MostToRead) break;
            read += file.Length;
            foreach (var line in ReadLines(file.FullName))
            {
                cancel.ThrowIfCancellationRequested();
                if (Understand(line) is not { } fault || fault.LastAt < since) continue;
                var key = (fault.Level, fault.Source, fault.Code, fault.Place);
                found[key] = found.TryGetValue(key, out var same)
                    ? same with { Count = same.Count + 1, LastAt = fault.LastAt > same.LastAt ? fault.LastAt : same.LastAt } : fault;
            }
        }

        return [.. found.Values.OrderByDescending(f => f.LastAt).Take(Most)];
    }

    private static IEnumerable<FileInfo> FindFiles(string folder, DateTimeOffset since)
    {
        var logs = new DirectoryInfo(folder);
        if (!logs.Exists) return [];
        var first = since.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return logs.GetFiles("*.log").Where(f => string.CompareOrdinal(f.Name, first) >= 0).OrderByDescending(f => f.Name, StringComparer.Ordinal);
    }

    /// <summary>The program may write to the newest file at the same time.</summary>
    private static IEnumerable<string> ReadLines(string file)
    {
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line) yield return line;
    }

    private static ReportedFault? Understand(string line)
    {
        // Almost every line is about ordinary work.
        if (!line.Contains("\"level\":\"Warning\"", StringComparison.Ordinal) && !line.Contains("\"level\":\"Error\"", StringComparison.Ordinal)
            && !line.Contains("\"level\":\"Critical\"", StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            using var entry = JsonDocument.Parse(line);
            string? Text(string name) => entry.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
            if (Text("level") is not ("Warning" or "Error" or "Critical") || !DateTimeOffset.TryParse(Text("time"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)) return null;
            var problem = Text("problem") ?? string.Empty;
            var code = Text("code") is { } said && Code().IsMatch(said) ? said : string.Empty;
            var kind = Kind().Match(problem).Groups["kind"].Value;
            return new ReportedFault(
                at, 1, Text("level")!, Text("source") is { } source && Source().IsMatch(source) ? source : "unknown",
                string.Join(' ', new[] { code, kind }.Where(t => t.Length > 0)), Place().Match(problem) is { Success: true } place ? place.Groups["place"].Value : null);
        }
        catch (JsonException)
        {
            // The last line can be half written.
            return null;
        }
    }

    /// <summary>For example "backup.disk-full".</summary>
    [GeneratedRegex(@"^[a-z]+(-[a-z]+)*\.[a-z]+(-[a-z]+)*$")]
    private static partial Regex Code();

    /// <summary>For example "App.Site.Backups.NightlyBackup".</summary>
    [GeneratedRegex(@"^(App|Engine|Modules|Connectors|Screens|Microsoft|System)(\.[A-Za-z]+)*$|^Desk$")]
    private static partial Regex Source();

    /// <summary>For example "System.IO.IOException" at the beginning of a problem.</summary>
    [GeneratedRegex(@"^(?<kind>(System|Microsoft|Engine|App|Modules|Connectors|Npgsql)(\.[A-Za-z]+)+(Exception|Error))\b")]
    private static partial Regex Kind();

    /// <summary>The first line of the program itself.</summary>
    [GeneratedRegex(@"^ {3}at (?<place>(App|Engine|Modules|Connectors|Screens)(\.[A-Za-z<>_0-9`+|]+)+)\(", RegexOptions.Multiline)]
    private static partial Regex Place();
}
