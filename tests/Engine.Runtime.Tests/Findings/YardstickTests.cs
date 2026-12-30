using Engine.Contracts.Findings;

namespace Engine.Runtime.Tests.Findings;

public sealed class YardstickTests
{
    [Theory]
    [InlineData(100, 140, false)] // Chance alone does this too often.
    [InlineData(100, 150, true)]
    [InlineData(150, 100, true)]
    [InlineData(1_000, 1_150, false)] // Sure, but too small to act on.
    [InlineData(1_000, 1_200, true)]
    [InlineData(0, 8, false)]
    [InlineData(0, 9, true)]
    [InlineData(0, 0, false)]
    [InlineData(100, 100, false)]
    [InlineData(2_000_000_000, 1_000_000_000, true)]
    public void A_difference_is_clear_when_it_is_large_and_not_chance(int before, int now, bool isClear) =>
        Assert.Equal(isClear, Yardstick.IsClearlyDifferent(before, now));

    [Theory]
    [InlineData(100_000, 1_000, 109_000, 1_000, false)] // Less than a tenth.
    [InlineData(100_000, 1_000, 125_000, 1_000, true)]
    [InlineData(100_000, 1_000, 75_000, 1_000, true)]
    [InlineData(10_000, 100, 12_500, 100, false)] // As much, but with too few bills to be sure.
    [InlineData(0, 0, 10_000, 100, false)]
    [InlineData(10_000, 100, -50, 100, false)]
    public void A_total_needs_more_bills_than_a_count(int before, int billsBefore, int now, int billsNow, bool isClear) =>
        Assert.Equal(isClear, Yardstick.IsTotalClearlyDifferent(before, billsBefore, now, billsNow));

    [Theory]
    [InlineData(30, 200, 20, 400, 10.0)] // Three times as many as the others.
    [InlineData(29, 200, 20, 400, null)]
    [InlineData(4, 200, 0, 400, null)] // Too few to say anything.
    [InlineData(9, 200, 0, 400, 0.0)]
    [InlineData(40, 49, 1, 400, null)] // Too little work of the person.
    [InlineData(40, 400, 1, 49, null)] // Too little work of the others.
    public void A_person_stands_out_only_with_three_times_as_many_for_as_much_work(int times, int bills, int timesOfOthers, int billsOfOthers, double? expected) =>
        Assert.Equal((decimal?)expected, Yardstick.FindExpected(times, bills, timesOfOthers, billsOfOthers));
}
