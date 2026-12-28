using Engine.Core.Closing;
using Engine.Runtime.Online;

namespace Engine.Runtime.Tests.Online;

/// <summary>The day is 28 December. It lasts until 5:00 on the 29th.</summary>
public sealed class SiteArrivalTests
{
    private static readonly BusinessDay FromFive = new(TimeZoneInfo.FindSystemTimeZoneById("Asia/Karachi"), new TimeOnly(5, 0));

    [Theory]
    [InlineData("28 21:00", "28 20:59", NightState.DayOpen, "It is evening and the site is connected.")]
    [InlineData("28 21:00", "28 20:49", NightState.Silent, "Nothing came for more than ten minutes.")]
    [InlineData("29 09:00", "29 04:59", NightState.Silent, "It went away before the day was over.")]
    [InlineData("29 09:00", "29 05:00", NightState.NotClosed, "All sales are here, but nobody counted the cash.")]
    public void An_open_day_is_never_final(string now, string heard, NightState expected, string because) =>
        Assert.True(Judge(new SiteArrival(Guid.Empty, At(heard), true, false, Day(27), Day(28)), now) == expected, because);

    [Fact]
    public void A_closed_day_is_final_even_if_the_site_is_gone_since() =>
        Assert.Equal(NightState.Complete, Judge(new SiteArrival(Guid.Empty, At("28 23:30"), false, false, Day(28), Day(28)), "31 12:00"));

    [Fact]
    public void A_later_closing_closes_the_days_before_it() =>
        Assert.Equal(NightState.Complete, Judge(new SiteArrival(Guid.Empty, At("30 23:30"), true, false, Day(30), Day(30)), "31 12:00"));

    [Fact]
    public void A_day_without_any_record_is_final_once_the_site_was_there_after_it()
    {
        Assert.Equal(NightState.Complete, Judge(new SiteArrival(Guid.Empty, At("29 05:00"), true, false, Day(27), Day(27)), "29 09:00", hasRecords: false));
        Assert.Equal(NightState.Silent, Judge(new SiteArrival(Guid.Empty, At("28 20:00"), true, false, Day(27), Day(27)), "29 09:00", hasRecords: false));
    }

    [Fact]
    public void Differences_count_more_than_a_closing() =>
        Assert.Equal(NightState.Differences, Judge(new SiteArrival(Guid.Empty, At("29 05:00"), true, true, Day(28), Day(28)), "29 09:00"));

    [Fact]
    public void A_site_that_still_sends_or_never_sent_is_not_final()
    {
        Assert.Equal(NightState.Sending, Judge(new SiteArrival(Guid.Empty, At("29 08:59"), false, false, Day(27), Day(28)), "29 09:00"));
        Assert.Equal(NightState.NeverSent, Judge(new SiteArrival(Guid.Empty, null, true, false, null, null), "29 09:00"));
    }

    private static NightState Judge(SiteArrival arrival, string now, bool hasRecords = true) => arrival.Judge(Day(28), FromFive, hasRecords, At(now));

    private static DateOnly Day(int day) => new(2026, 12, day);

    private static DateTimeOffset At(string text) =>
        DateTimeOffset.ParseExact($"2026-12-{text} +05:00", "yyyy-MM-dd HH:mm zzz", System.Globalization.CultureInfo.InvariantCulture);
}
