using Engine.Contracts.Reports;

namespace Engine.Contracts.Findings;

/// <summary>One thing that is worth telling an owner. The app turns it into a sentence in the language of the person.</summary>
/// <param name="Name">What was found. The app looks up its sentence.</param>
/// <param name="Tone">Good, bad, or only worth knowing.</param>
/// <param name="Subject">Whom or what it is about, or null if it is about everything.</param>
/// <param name="Kind">What the two figures are.</param>
/// <param name="Value">The figure. The report shows the same.</param>
/// <param name="Compared">What it is compared with: the same time before, or the others.</param>
/// <param name="Report">The report that shows more, for the same days.</param>
public sealed record Finding(string Name, FindingTone Tone, string? Subject, ColumnKind Kind, decimal Value, decimal? Compared, string Report);
