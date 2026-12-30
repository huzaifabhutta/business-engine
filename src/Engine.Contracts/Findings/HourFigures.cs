namespace Engine.Contracts.Findings;

/// <summary>What was sold in one hour of a weekday.</summary>
/// <param name="Weekday">The weekday of the business day, so the night belongs to the evening before.</param>
/// <param name="Hour">The hour on the clock of the site, from 0 to 23.</param>
/// <param name="Bills">How many sales there were.</param>
/// <param name="Total">With tax and without what was given back.</param>
public sealed record HourFigures(DayOfWeek Weekday, int Hour, int Bills, decimal Total);
