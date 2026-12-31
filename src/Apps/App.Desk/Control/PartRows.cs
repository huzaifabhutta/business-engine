using App.Desk.Parts;
using App.Desk.Words;
using App.Site;
using App.Site.Health;

namespace App.Desk.Control;

/// <summary>Says in plain words how the parts of the main computer are, and what to do.</summary>
internal static class PartRows
{
    /// <summary>What is shown while the program is stopped, because then nobody can ask it.</summary>
    public static IReadOnlyList<PartState> Stopped { get; } = Only(PartLevel.Problem, "stopped");

    /// <summary>What is shown while the program should run and gives no answer.</summary>
    public static IReadOnlyList<PartState> Silent { get; } = Only(PartLevel.Warning, "silent");

    /// <summary>One line about all of them.</summary>
    public static Fact Sum(DeskWords words, IReadOnlyList<PartState> parts)
    {
        if (parts.FirstOrDefault(p => p.Part == SitePart.Server)?.Code == "stopped") return new(string.Empty, words["part.all-stopped"], FactKind.Warning);
        var (problems, warnings) = (parts.Count(p => p.Level == PartLevel.Problem), parts.Count(p => p.Level == PartLevel.Warning));
        if (problems + warnings == 0) return new(string.Empty, words["part.all-good"], FactKind.Large);
        var counts = new[] { problems > 0 ? words["part.problems", ("count", problems)] : null, warnings > 0 ? words["part.warnings", ("count", warnings)] : null };
        return new(string.Empty, string.Join(" · ", counts.OfType<string>()), problems > 0 ? FactKind.Warning : FactKind.Large);
    }

    /// <summary>One row for each part.</summary>
    public static IEnumerable<Row> Describe(DeskWords words, IReadOnlyList<PartState> parts, TimeZoneInfo zone) => parts.Select(part =>
    {
        // A printer has the same words here as on every other page.
        var isFault = part is { Part: SitePart.Printers, Level: PartLevel.Problem };
        var key = isFault ? $"printer.{part.Code}" : $"part.{part.Part}.{part.Code}";
        var values = new (string, object)[]
        {
            ("name", part.Name ?? string.Empty), ("count", part.Count ?? 0),
            ("time", part.At is { } at ? DeskWords.DayAndTime(TimeZoneInfo.ConvertTime(at, zone).DateTime) : string.Empty), ("version", ProgramVersion.Current),
        };
        return new Row(words[$"part.{part.Part}"])
        {
            Middle = isFault ? $"{part.Name}: {words[key]}" : words[key, values],
            Detail = Reason(words, part) ?? words[$"{key}.do", values],
            Tone = part.Level switch { PartLevel.Good => RowTone.Ready, PartLevel.Warning => RowTone.Due, PartLevel.Problem => RowTone.Late, _ => RowTone.None },
            IsFaint = part.Level == PartLevel.Off,
            Subject = part.Part,
        };
    });

    /// <summary>Why the licence was not renewed, in the words that a refusal has everywhere.</summary>
    private static string? Reason(DeskWords words, PartState part) => part is { Part: SitePart.Licence, Name: { } problem }
        ? words["part.Licence.not-renewed", ("reason", words.Explain(problem, problem))] : null;

    private static IReadOnlyList<PartState> Only(PartLevel level, string code) =>
        [new(SitePart.Server, level, code), .. Enum.GetValues<SitePart>().Skip(1).Select(p => new PartState(p, PartLevel.Off, "unknown"))];
}
