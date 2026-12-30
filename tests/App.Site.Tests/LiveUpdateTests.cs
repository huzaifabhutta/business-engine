using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Engine.Contracts.Devices;
using Engine.Contracts.Events;
using Engine.Contracts.Jobs;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Modules.Restaurant;
using Modules.Restaurant.Tables;

namespace App.Site.Tests;

public sealed class LiveUpdateTests
{
    private static readonly QueueJob Example = new("back", "Order 1", [new JobLine(1, "Tea", null)]);

    [Fact]
    public async Task Two_screens_see_each_others_changes_within_a_second()
    {
        await using var node = await TestNode.OpenAsync();
        var tablet = await node.AddTabletAsync();
        await using var atCounter = await ListenAsync(node.Counter);
        await using var atTablet = await ListenAsync(tablet);
        var slowest = TimeSpan.Zero;

        for (var i = 0; i < 20; i++)
        {
            var sender = i % 2 == 0 ? tablet : node.Counter;
            var started = Stopwatch.GetTimestamp();
            if (i % 4 < 2) await sender.SendAsync(new PlaceOrder(ApiAnswerTests.Order(node)));
            else await sender.SendAsync(Example);
            var seen = await Task.WhenAll(atCounter.NextChangeAsync(), atTablet.NextChangeAsync());
            slowest = TimeSpan.FromTicks(Math.Max(slowest.Ticks, Stopwatch.GetElapsedTime(started).Ticks));

            Assert.Equal(seen[0], seen[1]);
            Assert.Equal(i % 4 < 2 ? "order.placed" : "job.queued", seen[0].Type);
        }

        Assert.True(slowest < TimeSpan.FromSeconds(1), $"The slowest change took {slowest}.");
        Assert.Equal((10, 10), ((await tablet.AskAsync(new ListOpenOrders())).Count, (await tablet.AskAsync(new ListWaitingJobs("back"))).Count));
    }

    [Fact]
    public async Task A_room_that_was_arranged_is_on_every_other_screen_within_a_second()
    {
        await using var node = await TestNode.OpenAsync(new RestaurantModule());
        var tablet = await node.AddTabletAsync();
        var hall = new Area(Guid.NewGuid(), "Hall", 1, true);
        await node.Counter.SendAsync(new SaveArea(hall));
        await using var atTablet = await ListenAsync(tablet);

        var table = new Table(Guid.NewGuid(), hall.AreaId, "1", 4, true);
        for (var step = 0; step < 10; step++)
        {
            table = table with { Place = new TablePlace(60 + (step * 12), 60, TableShape.Straight, step % 2 == 1) };
            var started = Stopwatch.GetTimestamp();
            await node.Counter.SendAsync(new ArrangeArea(hall.AreaId, [table], [], []));
            Assert.Equal("restaurant.arrange-area", (await atTablet.NextChangeAsync()).Type);
            Assert.Equal(table, Assert.Single((await tablet.AskAsync(new ListTables())).Tables));
            Assert.InRange(Stopwatch.GetElapsedTime(started), TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }
    }

    [Fact]
    public async Task A_screen_that_connects_after_the_closing_was_announced_hears_of_it_at_once()
    {
        await using var node = await TestNode.OpenAsync();
        node.Node.SayClosing();
        await using var late = await ListenAsync(node.Counter);
        var started = Stopwatch.GetTimestamp();
        Assert.Equal("closing", (await late.NextAsync())!.Value.Kind);
        Assert.InRange(Stopwatch.GetElapsedTime(started), TimeSpan.Zero, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task A_screen_that_lost_its_connection_gets_every_change_it_missed_once_and_in_order()
    {
        await using var node = await TestNode.OpenAsync();
        var tablet = await node.AddTabletAsync();
        long known;
        await using (var before = await ListenAsync(tablet))
        {
            await node.Counter.SendAsync(Example);
            known = (await before.NextChangeAsync()).Sequence;
        }

        // More than fit in one answer.
        for (var i = 0; i < 450; i++) await node.SendInsideAsync(Example);

        await using var after = await tablet.ListenAsync(known);
        Assert.Equal("start", (await after.NextAsync())!.Value.Kind);
        for (var i = 1; i <= 450; i++) Assert.Equal((known + i, "job.queued"), await after.NextChangeAsync());
        await node.Counter.SendAsync(Example);
        Assert.Equal(known + 451, (await after.NextChangeAsync()).Sequence);
    }

    [Fact]
    public async Task A_change_during_the_connection_is_never_missed()
    {
        await using var node = await TestNode.OpenAsync();
        var start = (await node.Counter.AskAsync(new ListChanges(null))).Latest;
        var changing = Task.Run(async () =>
        {
            for (var i = 0; i < 300; i++) await node.SendInsideAsync(Example);
        }, TestContext.Current.CancellationToken);
        var listening = Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var listener = await node.Counter.ListenAsync(start);
            await listener.NextAsync();
            for (var i = 1; i <= 300; i++) Assert.Equal(start + i, (await listener.NextChangeAsync()).Sequence);
        });
        await Task.WhenAll([changing, .. listening]);
    }

    [Fact]
    public async Task A_screen_without_a_stream_can_ask_every_few_seconds_instead()
    {
        await using var node = await TestNode.OpenAsync();
        var start = await AskAsync(string.Empty);
        Assert.Equal(0, start.GetProperty("changes").GetArrayLength());
        await node.Counter.SendAsync(Example);

        var next = await AskAsync($"?after={start.GetProperty("latest")}");
        Assert.Equal("job.queued", Assert.Single(next.GetProperty("changes").EnumerateArray()).GetProperty("type").GetString());
        Assert.Equal(start.GetProperty("nodeId").GetGuid(), next.GetProperty("nodeId").GetGuid());

        async Task<JsonElement> AskAsync(string query)
        {
            using var response = await node.Counter.SendAsync(HttpMethod.Get, $"/v1/changes{query}");
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("result");
        }
    }

    [Theory]
    [InlineData(true, "device.blocked")]
    [InlineData(false, "staff.signed-out")]
    public async Task Updates_stop_when_the_device_is_blocked_or_the_person_signs_out(bool isBlocked, string expected)
    {
        await using var node = await TestNode.OpenAsync();
        var tablet = await node.AddTabletAsync();
        await using var listener = await ListenAsync(tablet);
        if (isBlocked) await node.Counter.SendAsync(new BlockDevice(tablet.Device, "Lost"));
        else await tablet.SendAsync(new SignOut());

        var (kind, data) = (await listener.NextAsync())!.Value;
        Assert.Equal(("refused", expected), (kind, data.GetProperty("code").GetString()));
        Assert.Null(await listener.NextAsync());
    }

    [Fact]
    public async Task A_number_from_another_computer_starts_again_from_the_present()
    {
        await using var node = await TestNode.OpenAsync();
        await using var listener = await node.Counter.ListenAsync(999_999);
        var latest = (await listener.NextAsync())!.Value.Data.GetProperty("latest").GetInt64();
        await node.Counter.SendAsync(Example);
        Assert.Equal(latest + 1, (await listener.NextChangeAsync()).Sequence);
    }

    private static async Task<ChangeListener> ListenAsync(Screen screen)
    {
        var listener = await screen.ListenAsync();
        Assert.Equal("start", (await listener.NextAsync())!.Value.Kind);
        return listener;
    }
}
