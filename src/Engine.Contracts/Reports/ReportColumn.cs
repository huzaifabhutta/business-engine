namespace Engine.Contracts.Reports;

/// <summary>One column of a report.</summary>
/// <param name="Name">An engine name. The app looks up its label.</param>
/// <param name="Kind">What it holds.</param>
public sealed record ReportColumn(string Name, ColumnKind Kind);
