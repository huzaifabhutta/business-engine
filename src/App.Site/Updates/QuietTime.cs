namespace App.Site.Updates;

/// <summary>Decides when an update may interrupt the system for some minutes.</summary>
internal static class QuietTime
{
    /// <summary>So long nobody did anything. Whoever serves a table does something more often.</summary>
    private static readonly TimeSpan Silence = TimeSpan.FromMinutes(30);

    /// <summary>A computer that is switched off at night is updated when it is switched on, before the first customer.</summary>
    private static readonly TimeSpan Beginning = TimeSpan.FromMinutes(5);

    /// <summary>Whether nobody would notice an interruption.</summary>
    /// <param name="now">The time.</param>
    /// <param name="zone">The time zone of the site.</param>
    /// <param name="startedAt">When the program was started.</param>
    /// <param name="lastEntry">When somebody last changed anything.</param>
    /// <param name="openOrders">How many orders are not paid yet.</param>
    /// <returns>True from 3 to 7 in the morning, or just after the start, if nobody works.</returns>
    public static bool IsNow(DateTimeOffset now, TimeZoneInfo zone, DateTimeOffset startedAt, DateTimeOffset lastEntry, int openOrders)
    {
        if (openOrders > 0 || now - lastEntry < Silence) return false;
        return TimeZoneInfo.ConvertTime(now, zone).Hour is >= 3 and < 7 || now - startedAt < Beginning;
    }
}
