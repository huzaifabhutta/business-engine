using static Engine.Core.Tests.Billing.BillExamples;

namespace Engine.Core.Tests.Billing;

[Collection(SpeedTests.Name)]
public sealed class BillSpeedTests
{
    [Fact]
    public void A_bill_of_100_lines_takes_less_than_5_milliseconds()
    {
        var lines = Enumerable.Range(1, 100).Select(i => Line(i, i * 1.25m)).ToArray();
        for (var i = 0; i < 100; i++) Calculate(lines, 10);

        var times = Enumerable.Range(0, 200).Select(_ =>
        {
            // The processor's time, because other programs would count in the time on the clock.
            var start = Environment.CpuUsage.TotalTime;
            Calculate(lines, 10);
            return Environment.CpuUsage.TotalTime - start;
        }).Order().ToArray();

        Assert.True(times[190] < TimeSpan.FromMilliseconds(5), $"95% took up to {times[190].TotalMilliseconds} ms.");
        TestContext.Current.TestOutputHelper?.WriteLine($"95% within {times[190].TotalMicroseconds} microseconds");
    }
}
