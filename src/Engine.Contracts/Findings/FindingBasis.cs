using Engine.Contracts.Reports;

namespace Engine.Contracts.Findings;

/// <summary>What every source of findings gets. The sales were counted once for all of them.</summary>
/// <param name="Period">The site and the days.</param>
/// <param name="Figures">What was sold in them.</param>
/// <param name="EarlierPeriod">The same weekdays before. Null if the two cannot be compared.</param>
/// <param name="EarlierFigures">What was sold then.</param>
/// <param name="Items">The names of everything that is for sale now.</param>
/// <param name="People">The names of the people who work at the site now.</param>
public sealed record FindingBasis(
    ReportRequest Period, PeriodFigures Figures, ReportRequest? EarlierPeriod, PeriodFigures? EarlierFigures,
    IReadOnlyDictionary<Guid, string> Items, IReadOnlyDictionary<Guid, string> People);
