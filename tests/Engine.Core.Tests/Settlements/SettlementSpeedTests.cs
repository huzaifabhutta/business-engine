using Engine.Core.Amounts;
using Engine.Core.Settlements;

namespace Engine.Core.Tests.Settlements;

[Collection(SpeedTests.Name)]
public sealed class SettlementSpeedTests
{
    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Speed", "Measured")]
    public void A_quarter_of_a_year_of_a_busy_business_is_matched_within_a_second()
    {
        var random = new Random(17);
        var (payments, received) = (new List<ExpectedPayment>(), new List<ReceivedMoney>());
        for (var i = 0; i < 30_000; i++)
        {
            var (amount, date) = (new Money(random.Next(20, 1_000) * 10), new DateOnly(2026, 7, 1).AddDays(random.Next(90)));
            var reference = random.Next(2) == 0 ? null : $"{random.Next(100_000, 9_999_999)}";
            payments.Add(new ExpectedPayment(new PaymentKey(Guid.NewGuid(), 1), amount, date, reference));
            if (random.Next(50) != 0) received.Add(new ReceivedMoney(Guid.NewGuid(), amount, date.AddDays(random.Next(3)), reference is null ? null : $"TRX{reference}"));
        }

        // The processor's time, because other programs would count in the time on the clock.
        var fastest = TimeSpan.MaxValue;
        for (var run = 0; run < 5 && fastest > TimeSpan.FromSeconds(1); run++)
        {
            var start = Environment.CpuUsage.TotalTime;
            var result = SettlementMatcher.Match(payments, received, [], [], new DateOnly(2026, 10, 1));
            fastest = TimeSpan.FromTicks(Math.Min(fastest.Ticks, (Environment.CpuUsage.TotalTime - start).Ticks));
            Assert.True(result.Payments.Count(p => p.Status == SettlementStatus.Matched) > 14_000);
        }

        TestContext.Current.SendDiagnosticMessage($"30,000 payments took {fastest.TotalMilliseconds:0} ms.");
        Assert.True(fastest < TimeSpan.FromSeconds(1), $"Took {fastest.TotalMilliseconds} ms.");
    }
}
