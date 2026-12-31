using App.Cloud.Guests;
using App.Cloud.Tests.Requests;
using Engine.Contracts.Calls;
using Engine.Contracts.Commands;
using Engine.Contracts.Orders;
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
        for (var i = 0; i < GuestLimits.PerPhone(GuestAction.Order); i++) Assert.NotEqual("request.too-many", GuestPhone.Refusal(await greedy.OrderAsync(Naan())));
        Assert.Equal("request.too-many", GuestPhone.Refusal(await greedy.OrderAsync(Naan())));

        // It can still follow what it ordered, and everybody else can order. All of them have the same internet address.
        Assert.Equal("done", GuestPhone.Refusal(await greedy.StateAsync()));
        Assert.Equal("done", GuestPhone.Refusal(await neighbour.OrderAsync(Naan())));
        Assert.Equal("done", GuestPhone.Refusal(await elsewhere.OrderAsync(Naan())));

        object Naan() => GuestPhone.Choice(place.Diner.Naan, place.Diner.Plain, 40);
    }

    [Fact]
    public async Task One_order_of_a_phone_waits_and_the_next_one_can_come_after_the_answer()
    {
        await using var place = await GuestPlace.OpenAsync(server);
        using var phone = place.Phone(place.One);
        var attempt = Guid.NewGuid();
        Assert.Equal("done", GuestPhone.Refusal(await phone.OrderAsync(attempt, Naan(place))));
        Assert.Equal("selfordering.order-waiting", GuestPhone.Refusal(await phone.OrderAsync(Naan(place))));

        // The same order again is no second one. Its first answer got lost.
        Assert.Equal("done", GuestPhone.Refusal(await phone.OrderAsync(attempt, Naan(place))));
        await AnswerAsync(place, isAccepted: true);
        await HandoverSite.UntilAsync(async () => (await place.Site.AskAsync(new ListOpenOrders())).Count == 1, 10, "The order never arrived.");
        Assert.Equal("done", GuestPhone.Refusal(await phone.OrderAsync(Naan(place))));
        await HandoverSite.UntilAsync(
            async () => (await place.Site.AskAsync(new ListOpenOrders())).Sum(o => o.Content.Lines.Count) == 2, 10, "The second order never went through.");
    }

    [Fact]
    public async Task After_three_waiting_orders_a_table_is_paused_until_the_staff_allow_it_and_others_notice_nothing()
    {
        await using var place = await GuestPlace.OpenAsync(server);
        var phones = Enumerable.Range(0, 5).Select(_ => place.Phone(place.One)).ToArray();
        for (var i = 0; i < 3; i++)
        {
            Assert.False((await phones[i].StateAsync()).GetProperty("isPaused").GetBoolean());
            Assert.Equal("done", GuestPhone.Refusal(await phones[i].OrderAsync(Naan(place))));
        }

        var state = await phones[3].StateAsync();
        Assert.Equal((true, 0), (state.GetProperty("isPaused").GetBoolean(), state.GetProperty("calls").GetArrayLength()));
        Assert.Equal("selfordering.paused", GuestPhone.Refusal(await phones[3].OrderAsync(Naan(place))));
        using var elsewhere = place.Phone(place.Two);
        Assert.Equal("done", GuestPhone.Refusal(await elsewhere.OrderAsync(Naan(place))));

        await HandoverSite.UntilAsync(async () => (await place.Site.AskAsync(new ListCalls())).Count == 1, 10, "The staff never heard of it.");
        var pause = Assert.Single(await place.Site.AskAsync(new ListCalls()));
        Assert.Equal(("paused", "Table 1"), (pause.Topic, pause.Place));
        await place.Site.SendAsync(new EndCall(pause.CallId));
        await HandoverSite.UntilAsync(async () => !(await phones[3].StateAsync()).GetProperty("isPaused").GetBoolean(), 10, "The table stayed paused.");
        Assert.Equal("done", GuestPhone.Refusal(await phones[3].OrderAsync(Naan(place))));
        foreach (var phone in phones) phone.Dispose();
    }

    [Fact]
    public async Task Whoever_accepts_an_order_of_a_paused_table_allows_it_again()
    {
        await using var place = await GuestPlace.OpenAsync(server);
        var phones = Enumerable.Range(0, 4).Select(_ => place.Phone(place.One)).ToArray();
        foreach (var phone in phones[..3]) Assert.Equal("done", GuestPhone.Refusal(await phone.OrderAsync(Naan(place))));
        Assert.Equal("selfordering.paused", GuestPhone.Refusal(await phones[3].OrderAsync(Naan(place))));

        // Refusing one does not show that somebody sits there.
        await AnswerAsync(place, isAccepted: false);
        await HandoverSite.UntilAsync(async () => (await place.Site.AskAsync(new ListRequests())).Count == 2, 10, "The answer never counted.");
        Assert.True((await phones[3].StateAsync()).GetProperty("isPaused").GetBoolean());
        await AnswerAsync(place, isAccepted: true);
        await HandoverSite.UntilAsync(async () => !(await phones[3].StateAsync()).GetProperty("isPaused").GetBoolean(), 10, "The table stayed paused.");
        await HandoverSite.UntilAsync(async () => (await place.Site.AskAsync(new ListCalls())).Count == 0, 10, "The staff still see it.");
        foreach (var phone in phones) phone.Dispose();
    }

    private static object Naan(GuestPlace place) => GuestPhone.Choice(place.Diner.Naan, place.Diner.Plain, 40);

    private static async Task AnswerAsync(GuestPlace place, bool isAccepted)
    {
        await HandoverSite.UntilAsync(async () => (await place.Site.AskAsync(new ListRequests())).Any(r => r.IsAccepted is null), 10, "The site never heard of it.");
        var first = (await place.Site.AskAsync(new ListRequests())).First(r => r.IsAccepted is null);
        await place.Site.SendAsync(new AnswerRequest(first.Content.OrderId, isAccepted, isAccepted ? null : "Closed"));
    }

    [Theory]
    [InlineData("Look")]
    [InlineData("Follow")]
    [InlineData("Price")]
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
