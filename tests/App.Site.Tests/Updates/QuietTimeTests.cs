using System.Globalization;
using App.Site.Updates;

namespace App.Site.Tests.Updates;

public sealed class QuietTimeTests
{
    private static readonly TimeZoneInfo Karachi = TimeZoneInfo.FindSystemTimeZoneById("Asia/Karachi");

    [Theory]
    [InlineData("28 03:00", "28 01:30", 0, true)]
    [InlineData("28 06:59", "28 06:29", 0, true)]
    [InlineData("28 02:59", "28 01:30", 0, false)]
    [InlineData("28 07:00", "28 01:30", 0, false)]
    [InlineData("28 04:00", "28 03:31", 0, false)]
    [InlineData("28 04:00", "28 01:30", 1, false)]
    [InlineData("28 14:00", "28 01:30", 0, false)]
    [InlineData("28 04:00", "28 05:00", 0, false)]
    public void The_night_is_quiet_when_nobody_works_and_every_order_is_paid(string now, string lastEntry, int openOrders, bool isQuiet) =>
        Assert.Equal(isQuiet, QuietTime.IsNow(At(now), Karachi, At("26 12:00"), At(lastEntry), openOrders));

    [Theory]
    [InlineData("28 11:00", "27 23:50", 0, true)]
    [InlineData("28 11:04", "27 23:50", 0, true)]
    [InlineData("28 11:05", "27 23:50", 0, false)]
    [InlineData("28 11:02", "28 11:01", 0, false)]
    [InlineData("28 11:02", "27 23:50", 2, false)]
    public void A_computer_that_was_off_at_night_is_quiet_until_somebody_begins(string now, string lastEntry, int openOrders, bool isQuiet) =>
        Assert.Equal(isQuiet, QuietTime.IsNow(At(now), Karachi, At("28 11:00"), At(lastEntry), openOrders));

    private static DateTimeOffset At(string text) => new(DateTime.ParseExact($"2026-12-{text}", "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), TimeSpan.FromHours(5));
}
