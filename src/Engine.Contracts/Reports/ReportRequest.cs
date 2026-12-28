namespace Engine.Contracts.Reports;

/// <summary>What a report covers.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteIds">The sites to include.</param>
/// <param name="From">The first business date.</param>
/// <param name="To">The last business date, included.</param>
public sealed record ReportRequest(Guid BusinessId, IReadOnlyList<Guid> SiteIds, DateOnly From, DateOnly To);
