using Engine.Core.Licences;

namespace Engine.Core.Tests.Licences;

public sealed class LicenceTermsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(null, 35.0)]
    [InlineData("2027-12-31", 35.0)]
    [InlineData("2027-01-25", 35.0)]
    [InlineData("2027-01-20", 30.58)]
    [InlineData("2026-12-28", 7.58)]
    [InlineData("2026-12-22", 1.58)]
    [InlineData("2026-12-21", 0.58)]
    [InlineData("2026-12-20", -0.42)]
    public void A_licence_lasts_35_days_and_never_longer_than_7_days_after_the_last_paid_day(string? paid, double days) =>
        Assert.Equal(days, (new LicenceTerms(paid is null ? null : DateOnly.Parse(paid, null), false).FindEnd(Now) - Now).TotalDays, 2);
}
