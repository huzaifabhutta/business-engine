namespace App.Site.Demonstration;

/// <summary>
/// What changed in the invented restaurant four weeks ago, and what always was special there. So the page that says what works has something
/// to say, whatever day it is today.
/// </summary>
/// <param name="today">The day on which the demonstration is shown.</param>
internal sealed class DemoStory(DateOnly today)
{
    private const int DaysSinceTheChange = 28;

    /// <summary>Whether a day is after the change.</summary>
    /// <param name="date">The day.</param>
    public bool IsLate(DateOnly date) => date >= today.AddDays(-DaysSinceTheChange);

    /// <summary>How many guests come for lunch and in the evening. Mondays are quiet, and weekend evenings became much fuller.</summary>
    /// <param name="date">The day.</param>
    public (int Lunch, int Evening) CountGuests(DateOnly date) => (date.DayOfWeek, IsLate(date)) switch
    {
        (DayOfWeek.Monday, _) => (4, 11),
        (DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday, false) => (17, 33),
        (DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday, true) => (18, 58),
        (_, false) => (11, 22),
        _ => (12, 25),
    };

    /// <summary>How many lunches an office nearby orders at once. It did so every Tuesday, until the change.</summary>
    /// <param name="date">The day.</param>
    public int CountOfficeLunches(DateOnly date) => date.DayOfWeek == DayOfWeek.Tuesday && !IsLate(date) ? 12 : 0;

    /// <summary>How many minutes a kitchen needs, from the fewest to the most. The main kitchen became slower, and the bar faster.</summary>
    /// <param name="place">The name of the kitchen.</param>
    /// <param name="date">The day.</param>
    public (int Fewest, int Most) FindMinutes(string place, DateOnly date) => (place, IsLate(date)) switch
    {
        (DemoMenu.MainKitchen, false) => (11, 18),
        (DemoMenu.MainKitchen, true) => (21, 30),
        (DemoMenu.Bar, false) => (8, 12),
        (DemoMenu.Bar, true) => (4, 7),
        _ => (12, 18),
    };
}
