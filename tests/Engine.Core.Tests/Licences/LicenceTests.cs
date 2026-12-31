using Engine.Core.Licences;

namespace Engine.Core.Tests.Licences;

public sealed class LicenceTests
{
    private static readonly DateTimeOffset End = new(2027, 2, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Licence Example = new(Guid.NewGuid(), Guid.NewGuid(), "key", 1, End.AddDays(-35), End);

    [Theory]
    [InlineData(-35 * 86_400, LicenceState.Valid)]
    [InlineData((-7 * 86_400) - 1, LicenceState.Valid)]
    [InlineData(-7 * 86_400, LicenceState.Ending)]
    [InlineData(-1, LicenceState.Ending)]
    [InlineData(0, LicenceState.Ended)]
    [InlineData(86_400, LicenceState.Ended)]
    public void A_licence_warns_for_its_last_7_days_and_ends_at_its_end(int seconds, LicenceState expected) =>
        Assert.Equal(expected, Example.StateAt(End.AddSeconds(seconds)));
}
