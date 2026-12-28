namespace Engine.Core.Closing;

/// <summary>When a site's business day starts. A sale after midnight can still belong to the evening before.</summary>
/// <param name="TimeZone">The site's time zone.</param>
/// <param name="StartsAt">Usually 5:00 am.</param>
public sealed record BusinessDay(TimeZoneInfo TimeZone, TimeOnly StartsAt)
{
    /// <summary>Finds the business date of a moment.</summary>
    /// <param name="moment">Any time, in any time zone.</param>
    /// <returns>The business date it counts towards.</returns>
    public DateOnly DateOf(DateTimeOffset moment)
    {
        var local = TimeZoneInfo.ConvertTime(moment, TimeZone).DateTime;
        var date = DateOnly.FromDateTime(local);
        return TimeOnly.FromDateTime(local) < StartsAt ? date.AddDays(-1) : date;
    }

    /// <summary>When a business day is over, which is after midnight for most.</summary>
    /// <param name="date">The day.</param>
    /// <returns>The first moment of the next day.</returns>
    public DateTimeOffset EndOf(DateOnly date)
    {
        var next = date.AddDays(1).ToDateTime(StartsAt);
        return new DateTimeOffset(next, TimeZone.GetUtcOffset(next));
    }
}
