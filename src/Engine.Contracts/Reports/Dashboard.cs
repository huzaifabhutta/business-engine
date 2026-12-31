namespace Engine.Contracts.Reports;

/// <summary>How a day goes. The figures are those of the sales reports of that day.</summary>
/// <param name="Date">The business day.</param>
/// <param name="Until">Until when it is compared, in the time of the site, or null if the day is over.</param>
/// <param name="ComparedWith">The same weekday, a week before.</param>
/// <param name="Now">The day itself.</param>
/// <param name="Before">The day it is compared with, until the same time, or null if nothing was sold on it.</param>
/// <param name="Hours">Every hour from the first sale to the last one of both days, in order.</param>
public sealed record Dashboard(
    DateOnly Date, DateTimeOffset? Until, DateOnly ComparedWith, DashboardDay Now, DashboardDay? Before, IReadOnlyList<DashboardHour> Hours);
