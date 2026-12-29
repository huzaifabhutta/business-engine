using App.Cloud.Guests;
using Engine.Contracts.Commands;
using Engine.Storage.Tests;

namespace App.Cloud.Tests.Guests;

public sealed class GuestLimitTests(PostgresServer server)
{
    [Fact]
    public async Task A_phone_that_asks_too_often_has_to_wait_and_nobody_else_notices()
    {
        await using var place = await GuestPlace.OpenAsync(server);
        using var greedy = place.Phone(place.One);
        using var neighbour = place.Phone(place.One);
        using var elsewhere = place.Phone(place.Two);
        for (var i = 0; i < GuestLimits.PerPhone(GuestAction.Order); i++) Assert.Equal("done", GuestPhone.Refusal(await greedy.OrderAsync(Naan())));
        Assert.Equal("request.too-many", GuestPhone.Refusal(await greedy.OrderAsync(Naan())));

        // It can still follow what it ordered, and everybody else can order. All of them have the same internet address.
        Assert.Equal("done", GuestPhone.Refusal(await greedy.StateAsync()));
        Assert.Equal("done", GuestPhone.Refusal(await neighbour.OrderAsync(Naan())));
        Assert.Equal("done", GuestPhone.Refusal(await elsewhere.OrderAsync(Naan())));

        object Naan() => GuestPhone.Choice(place.Diner.Naan, place.Diner.Plain, 40);
    }

    [Theory]
    [InlineData("Look")]
    [InlineData("Follow")]
    [InlineData("Order")]
    [InlineData("Call")]
    public void A_phone_that_pretends_to_be_many_only_blocks_its_own_table(string name)
    {
        var action = Enum.Parse<GuestAction>(name);
        using var limits = new GuestLimits();
        var (here, there) = (Guid.NewGuid(), Guid.NewGuid());
        for (var i = 0; i < GuestLimits.PerPhone(action) * 3; i++) Try("greedy", here);

        // What it was refused does not count for the table.
        for (var i = 0; i < GuestLimits.PerSpot(action) - GuestLimits.PerPhone(action); i++) Assert.True(Try($"phone {i}", here));
        Assert.False(Try("one more", here));
        Assert.True(Try("one more", there));

        bool Try(string phone, Guid spot)
        {
            try
            {
                limits.Require(action, phone, spot);
                return true;
            }
            catch (CommandRefusedException refusal)
            {
                Assert.Equal("request.too-many", refusal.Code);
                return false;
            }
        }
    }
}
