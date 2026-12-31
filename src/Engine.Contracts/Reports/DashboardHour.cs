namespace Engine.Contracts.Reports;

/// <summary>One hour of a business day.</summary>
/// <param name="Hour">The hour of the clock, from 0 to 23. An hour after midnight stands behind those of the evening.</param>
/// <param name="Net">What was sold in it before tax.</param>
/// <param name="Before">The same a week before.</param>
public sealed record DashboardHour(int Hour, decimal Net, decimal Before);
