using Engine.Contracts.Queries;

namespace Engine.Contracts.Reports;

/// <summary>Runs one report. Managers get their own site only.</summary>
/// <param name="Name">The name of the report.</param>
/// <param name="SiteIds">The sites to include.</param>
/// <param name="From">The first business day.</param>
/// <param name="To">The last business day, which is included.</param>
public sealed record RunReport(string Name, IReadOnlyList<Guid> SiteIds, DateOnly From, DateOnly To) : IQuery<ReportTable>;
