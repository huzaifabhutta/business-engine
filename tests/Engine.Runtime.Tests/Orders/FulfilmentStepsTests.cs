using Engine.Contracts.Orders;
using Engine.Core.Refusals;
using Engine.Runtime.Orders;
using static Engine.Contracts.Orders.FulfilmentStatus;

namespace Engine.Runtime.Tests.Orders;

public sealed class FulfilmentStepsTests
{
    private static readonly HashSet<(FulfilmentStatus From, FulfilmentStatus To)> Possible =
    [
        (Requested, Accepted), (Requested, FulfilmentStatus.Refused), (Requested, Cancelled), (Accepted, Ready), (Accepted, Cancelled), (Ready, HandedOver),
        (Ready, Cancelled), (HandedOver, Completed), (HandedOver, Failed), (Failed, Ready), (Failed, Cancelled),
    ];

    [Fact]
    public void Only_the_steps_of_the_specification_are_possible()
    {
        foreach (var from in Enum.GetValues<FulfilmentStatus>())
        {
            foreach (var to in Enum.GetValues<FulfilmentStatus>())
            {
                if (Possible.Contains((from, to))) FulfilmentSteps.Check(from, to, "A reason");
                else Assert.Equal("order.step-impossible", Assert.Throws<RefusedException>(() => FulfilmentSteps.Check(from, to, "A reason")).Code);
            }
        }
    }

    [Theory]
    [InlineData(Requested, FulfilmentStatus.Refused)]
    [InlineData(Accepted, Cancelled)]
    [InlineData(HandedOver, Failed)]
    public void An_order_that_goes_wrong_needs_a_reason(FulfilmentStatus from, FulfilmentStatus to) =>
        Assert.Equal("order.reason-missing", Assert.Throws<RefusedException>(() => FulfilmentSteps.Check(from, to, " ")).Code);
}
