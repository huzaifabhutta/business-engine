using Engine.Core.Amounts;
using Engine.Core.Settlements;

namespace Engine.Core.Tests.Settlements;

public sealed class SettlementTermsTests
{
    [Theory]
    [InlineData(-0.1, 0, 3, "settlement.fee-invalid")]
    [InlineData(50.1, 0, 3, "settlement.fee-invalid")]
    [InlineData(1.00001, 0, 3, "settlement.fee-invalid")]
    [InlineData(1, -1, 3, "settlement.fee-invalid")]
    [InlineData(1, 0, -1, "settlement.days-invalid")]
    [InlineData(1, 0, 31, "settlement.days-invalid")]
    public void Terms_that_cannot_be_right_are_refused(decimal percent, decimal fixedFee, int days, string code) =>
        Refused.With(code, () => _ = new SettlementTerms(DateOnly.MinValue, percent, new Money(fixedFee), days));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(50, 30)]
    [InlineData(1.7399, 1)]
    public void Terms_at_the_limit_are_accepted(decimal percent, int days) =>
        Assert.Equal((percent, days), (new SettlementTerms(DateOnly.MinValue, percent, Money.Zero, days).FeePercent, days));
}
