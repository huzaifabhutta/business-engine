using Engine.Contracts.Queries;

namespace Engine.Contracts.Reports;

/// <summary>The reports of the engine and of the active modules, but only those that the person may run.</summary>
public sealed record ListReports : IQuery<IReadOnlyList<ReportInfo>>;
