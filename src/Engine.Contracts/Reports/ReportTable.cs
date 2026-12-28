namespace Engine.Contracts.Reports;

/// <summary>A report's figures. The app turns them into a table, chart or file.</summary>
/// <param name="Columns">The columns, in order.</param>
/// <param name="Rows">Each row has one value for each column.</param>
public sealed record ReportTable(IReadOnlyList<ReportColumn> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows);
