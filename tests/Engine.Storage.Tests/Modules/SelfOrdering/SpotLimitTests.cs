using Engine.Contracts.Calls;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Runtime.Calls;
using Engine.Runtime.Requests;
using Engine.Storage.Tests.Requests;
using Modules.SelfOrdering;
using Modules.SelfOrdering.Spots;

namespace Engine.Storage.Tests.Modules.SelfOrdering;

/// <summary>How many orders of guests can wait at one place, as the cloud decides it.</summary>
public sealed class SpotLimitTests(PostgresServer server)
{
    private static readonly Spot Seat = new(Guid.NewGuid(), "Seat 1", "web", new Dictionary<string, string> { ["seat"] = "1" }, true);
    private static readonly Spot Desk = new(Guid.NewGuid(), "Desk", "web", new Dictionary<string, string>(), true);

    [Fact]
    public async Task A_paused_place_stays_paused_after_its_orders_ran_out_until_the_staff_end_it()
    {
        await using var cloud = await OpenAsync();
        for (var i = 1; i <= 3; i++) await RequestAsync(cloud, Seat, $"phone-{i}");
        Assert.Equal("selfordering.paused", await RefusalAsync(cloud, Seat, "phone-4"));

        // Nobody answered for two days, and the site was there all the time.
        cloud.Till.Site.Time.Now += TimeSpan.FromDays(2);
        await cloud.NoteContactAsync();
        Assert.Empty(await cloud.ReadForSiteAsync());
        Assert.Equal("selfordering.paused", await RefusalAsync(cloud, Seat, "phone-4"));

        var pause = Assert.Single(await PausesAsync(cloud));
        Assert.Equal(("Seat 1", "1"), (pause.Place, pause.Attributes!["seat"]));
        await cloud.SendAsync(new EndCalls([pause.CallId]));
        await RequestAsync(cloud, Seat, "phone-4");
        Assert.Empty(await PausesAsync(cloud));
    }

    [Fact]
    public async Task Orders_that_were_taken_back_or_refused_do_not_count()
    {
        await using var cloud = await OpenAsync();
        for (var i = 1; i <= 5; i++)
        {
            var order = await RequestAsync(cloud, Seat, "phone-1");
            if (i % 2 == 0) await cloud.AnswerAsync(order, isAccepted: false, "Closed");
            else await cloud.SendAsync(new WithdrawRequest(order) { Sender = "phone-1" });
        }

        Assert.Empty(await PausesAsync(cloud));
    }

    [Fact]
    public async Task More_strangers_can_wait_at_a_counter_but_each_with_one_order()
    {
        await using var cloud = await OpenAsync();
        for (var i = 1; i <= 11; i++) await RequestAsync(cloud, Desk, $"phone-{i}");
        Assert.Equal("selfordering.order-waiting", await RefusalAsync(cloud, Desk, "phone-1"));
        Assert.Empty(await PausesAsync(cloud));
        await RequestAsync(cloud, Desk, "phone-12");
        Assert.Equal("selfordering.paused", await RefusalAsync(cloud, Desk, "phone-13"));
        await RequestAsync(cloud, Seat, "phone-13");
    }

    [Fact]
    public async Task Orders_that_did_not_come_from_a_code_have_no_such_limit()
    {
        await using var cloud = await OpenAsync();
        for (var i = 0; i < 5; i++) await cloud.SendAsync(new RequestOrder(Draft(cloud, Seat) with { Attributes = new Dictionary<string, string> { ["seat"] = "9" } }) { Sender = "phone-1" });
        Assert.Empty(await PausesAsync(cloud));
    }

    private static OrderDraft Draft(RequestCloud cloud, Spot spot) => cloud.Example() with { Channel = spot.Channel, Attributes = spot.Attributes };

    private static async Task<Guid> RequestAsync(RequestCloud cloud, Spot spot, string phone)
    {
        var order = Draft(cloud, spot);
        await cloud.SendAsync(new RequestOrder(order) { Sender = phone });
        return order.OrderId;
    }

    private static Task<string> RefusalAsync(RequestCloud cloud, Spot spot, string phone) => cloud.RefusalAsync(new RequestOrder(Draft(cloud, spot)) { Sender = phone });

    private static async Task<IReadOnlyList<CustomerCall>> PausesAsync(RequestCloud cloud) =>
        [.. (await cloud.UseAsync(t => t.Calls.ReadAsync(cloud.Till.Site.Time.Now, TestContext.Current.CancellationToken))).Where(c => !c.IsEnded).Select(c => c.Call)];

    private Task<RequestCloud> OpenAsync() => RequestCloud.OpenAsync(
        server, prepare: async till =>
        {
            till.Site.Role = StaffRole.Owner;
            foreach (var spot in new[] { Seat, Desk }) await till.SendAsync(new SaveSpot(spot));
        },
        modules: new SelfOrderingModule());
}
