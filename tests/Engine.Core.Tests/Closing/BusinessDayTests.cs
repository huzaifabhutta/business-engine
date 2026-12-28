using Engine.Core.Closing;

namespace Engine.Core.Tests.Closing;

public sealed class BusinessDayTests
{
    private static readonly TimeZoneInfo Pakistan = TimeZoneInfo.FindSystemTimeZoneById("Asia/Karachi");

    private static readonly BusinessDay FromFive = new(Pakistan, new TimeOnly(5, 0));

    [Theory]
    [InlineData("2026-12-28T01:00:00+05:00", "2026-12-27")]
    [InlineData("2026-12-28T04:59:59+05:00", "2026-12-27")]
    [InlineData("2026-12-28T05:00:00+05:00", "2026-12-28")]
    [InlineData("2026-12-27T20:00:00+00:00", "2026-12-27")]
    [InlineData("2026-12-28T00:00:00+00:00", "2026-12-28")]
    [InlineData("2027-01-01T02:00:00+05:00", "2026-12-31")]
    public void Night_sales_count_towards_the_evening_before(string moment, string expected) =>
        Assert.Equal(Date(expected), FromFive.DateOf(Moment(moment)));

    [Fact]
    public void A_day_can_start_at_midnight()
    {
        var fromMidnight = new BusinessDay(Pakistan, TimeOnly.MinValue);
        Assert.Equal(Date("2026-12-28"), fromMidnight.DateOf(Moment("2026-12-28T00:00:00+05:00")));
        Assert.Equal(Date("2026-12-27"), fromMidnight.DateOf(Moment("2026-12-27T23:59:59+05:00")));
    }

    [Fact]
    public void A_day_ends_where_the_next_one_starts()
    {
        var end = FromFive.EndOf(Date("2026-12-28"));
        Assert.Equal(Moment("2026-12-29T05:00:00+05:00"), end);
        Assert.Equal(Date("2026-12-29"), FromFive.DateOf(end));
        Assert.Equal(Date("2026-12-28"), FromFive.DateOf(end.AddTicks(-1)));
    }

    private static DateTimeOffset Moment(string text) => DateTimeOffset.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    private static DateOnly Date(string text) => DateOnly.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
}
