namespace Engine.Contracts.Reports;

/// <summary>A report that can be run.</summary>
/// <param name="Name">Its name. Labels turn it into words.</param>
public sealed record ReportInfo(string Name);
