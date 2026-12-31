using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Runtime.Calls;
using Engine.Runtime.Json;
using Engine.Runtime.Requests;
using Engine.Storage.Sql;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Requests;

public sealed class OrderRequestTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_request_is_kept_as_the_customer_sent_it_and_waits_for_the_site()
    {
        await using var cloud = await RequestCloud.OpenAsync(server);
        var line = Till.Line(cloud.Till.Large, 2) with { Attributes = new Dictionary<string, string> { ["note"] = "کم مرچ" } };
        var order = RequestCloud.Draft(line);
        var now = cloud.Till.Site.Time.Now;
        Assert.Equal(now + OrderRequest.AnswerWithin, await cloud.SendAsync(new RequestOrder(order) { Sender = "phone-1" }));

        var waiting = Assert.Single(await cloud.ReadForSiteAsync());
        Assert.Equal(JsonSerializer.Serialize(order, EngineJson.Options), JsonSerializer.Serialize(waiting.Content, EngineJson.Options));
        Assert.Equal((RequestState.Requested, now, null, null), (waiting.State, waiting.RequestedAt, waiting.EndedAt, waiting.Reason));
        Assert.Equal("order.exists", await cloud.RefusalAsync(new RequestOrder(order)));
        Assert.Equal("request.added", await cloud.Pair.Cloud.ReadAsync<string>($"SELECT action FROM audit_entries WHERE subject_id = '{order.OrderId}'"));
    }

    [Fact]
    public async Task A_site_without_contact_for_two_minutes_gets_no_requests_until_it_asks_again()
    {
        await using var cloud = await RequestCloud.OpenAsync(server, hasContact: false);
        Assert.Equal("request.site-closed", await cloud.RefusalAsync(new RequestOrder(cloud.Example())));

        await cloud.NoteContactAsync();
        cloud.Till.Site.Time.Now += OrderRequest.LongestSilence - TimeSpan.FromSeconds(1);
        await cloud.SendAsync(new RequestOrder(cloud.Example()));
        cloud.Till.Site.Time.Now += TimeSpan.FromSeconds(1);
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => cloud.SendAsync(new RequestOrder(cloud.Example())));
        Assert.Equal(("request.site-closed", "This place takes no orders over the internet at the moment."), (refusal.Code, refusal.Message));

        await cloud.NoteContactAsync();
        await cloud.SendAsync(new RequestOrder(cloud.Example()));
    }

    [Fact]
    public async Task After_the_end_of_its_licence_a_site_gets_no_new_requests_but_guests_can_still_call()
    {
        await using var cloud = await RequestCloud.OpenAsync(server);
        var (site, reader) = (cloud.Till.Site, new RequestReader(cloud.Pair.CloudDatabase, cloud.Till.Site.Time));
        await EndAsync(site.Time.Now.AddMinutes(1));
        await cloud.SendAsync(new RequestOrder(cloud.Example()));
        await EndAsync(site.Time.Now);
        Assert.Equal("request.site-closed", await cloud.RefusalAsync(new RequestOrder(cloud.Example())));
        Assert.False(await reader.IsOpenAsync(site.Business, site.Site, Cancel));
        await cloud.SendAsync(new CallStaff(Guid.NewGuid(), "bill", "Room 5", null));

        Task EndAsync(DateTimeOffset end) => cloud.Pair.Cloud.ExecuteAsOwnerAsync(
            $"""
            DELETE FROM issued_licences;
            INSERT INTO issued_licences (business_id, site_id, is_stopped, last_number, valid_until) VALUES ('{site.Business}', '{site.Site}', 0, 1, '{SqlText.From(end)}')
            """);
    }

    [Fact]
    public async Task A_customer_reads_what_happened_and_whether_the_site_is_open()
    {
        await using var cloud = await RequestCloud.OpenAsync(server, hasContact: false);
        var (site, reader) = (cloud.Till.Site, new RequestReader(cloud.Pair.CloudDatabase, cloud.Till.Site.Time));
        Assert.False(await reader.IsOpenAsync(site.Business, site.Site, Cancel));
        await cloud.NoteContactAsync();
        Assert.True(await reader.IsOpenAsync(site.Business, site.Site, Cancel));

        var (refused, late) = (cloud.Example(), cloud.Example());
        var by = await cloud.SendAsync(new RequestOrder(refused));
        await cloud.SendAsync(new RequestOrder(late));
        Assert.Equal(new RequestStatus(RequestState.Requested, by, null, null), await FindAsync(refused.OrderId));
        await cloud.AnswerAsync(refused.OrderId, isAccepted: false, "Too busy");
        Assert.Equal(new RequestStatus(RequestState.Refused, by, "Too busy", null), await FindAsync(refused.OrderId));

        site.Time.Now = by + OrderRequest.Margin;
        Assert.Equal(new RequestStatus(RequestState.TimedOut, by, null, null), await FindAsync(late.OrderId));
        Assert.False(await reader.IsOpenAsync(site.Business, site.Site, Cancel));
        Assert.Null(await reader.FindAsync(site.Business, Guid.NewGuid(), late.OrderId, Cancel));
        Assert.Null(await reader.FindAsync(Guid.NewGuid(), site.Site, late.OrderId, Cancel));

        Task<RequestStatus?> FindAsync(Guid order) => reader.FindAsync(site.Business, site.Site, order, Cancel);
    }

    [Fact]
    public async Task What_the_site_would_refuse_is_refused_in_the_cloud_already_with_the_name_of_what_is_sold_out()
    {
        await using var cloud = await RequestCloud.OpenAsync(server);
        var till = cloud.Till;
        await till.SendAsync(new ChangeAvailability(till.Large.ItemId, null, Availability.SoldOutToday));
        await cloud.Pair.SendAllAsync();
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => cloud.SendAsync(new RequestOrder(cloud.Example())));
        Assert.Equal(("order.sold-out", "Large is sold out."), (refusal.Code, refusal.Message));

        var small = Till.Line(till.Small, 1);
        Assert.Equal("order.empty", await cloud.RefusalAsync(new RequestOrder(RequestCloud.Draft())));
        Assert.Equal("order.quantity-invalid", await cloud.RefusalAsync(new RequestOrder(RequestCloud.Draft(small with { Quantity = -1 }))));
        Assert.Equal("sale.item-unknown", await cloud.RefusalAsync(new RequestOrder(RequestCloud.Draft(small with { ItemId = Guid.NewGuid() }))));
        Assert.Equal("order.refused-by-module", await cloud.RefusalAsync(new RequestOrder(RequestCloud.Draft(small with { VariantId = Guid.NewGuid() }))));
        Assert.Equal("request.advance", await cloud.RefusalAsync(new RequestOrder(RequestCloud.Draft(small) with { Advances = [Till.Pay(PaymentMethod.Cash, 50)] })));
        Assert.Empty(await cloud.ReadForSiteAsync());
    }

    [Theory]
    [InlineData(RequestState.Accepted)]
    [InlineData(RequestState.Refused)]
    [InlineData(RequestState.Withdrawn)]
    [InlineData(RequestState.TimedOut)]
    public async Task Whatever_happens_first_to_a_request_counts_and_nothing_after_it(RequestState first)
    {
        await using var cloud = await RequestCloud.OpenAsync(server);
        var order = cloud.Example();
        await cloud.SendAsync(new RequestOrder(order));
        var id = order.OrderId;
        if (first == RequestState.TimedOut) cloud.Till.Site.Time.Now += OrderRequest.AnswerWithin + OrderRequest.Margin;
        else if (first == RequestState.Withdrawn) Assert.Equal(first, await cloud.SendAsync(new WithdrawRequest(id)));
        else Assert.Equal(1, await cloud.AnswerAsync(id, first == RequestState.Accepted, "Too busy"));
        Assert.Equal(first, await cloud.StateAsync(id));

        Assert.Equal(0, await cloud.AnswerAsync(id, isAccepted: true));
        Assert.Equal(0, await cloud.AnswerAsync(id, isAccepted: false, "Another reason"));
        Assert.Equal(first, await cloud.SendAsync(new WithdrawRequest(id)));
        cloud.Till.Site.Time.Now += TimeSpan.FromHours(1);
        Assert.Equal(first, await cloud.StateAsync(id));
        var saved = (await cloud.UseAsync(t => t.Requests.FindAsync(id, Cancel)))!;
        Assert.Equal(first is RequestState.Accepted or RequestState.Refused ? "Too busy" : null, saved.Reason);

        // Only the site that makes it still has to hear of it.
        Assert.Equal(first == RequestState.Accepted ? [id] : [], (await cloud.ReadForSiteAsync()).Select(r => r.Content.OrderId));
    }

    [Fact]
    public async Task Nobody_hears_that_time_ran_out_while_an_answer_could_still_count()
    {
        await using var cloud = await RequestCloud.OpenAsync(server);
        var (late, just) = (cloud.Example(), cloud.Example());
        foreach (var order in new[] { late, just }) await cloud.SendAsync(new RequestOrder(order));

        var time = cloud.Till.Site.Time;
        time.Now += OrderRequest.AnswerWithin - TimeSpan.FromMilliseconds(1);
        Assert.Equal(1, await cloud.AnswerAsync(just.OrderId, isAccepted: true));
        time.Now += TimeSpan.FromMilliseconds(1);
        Assert.Equal(0, await cloud.AnswerAsync(late.OrderId, isAccepted: true));
        Assert.Equal(RequestState.Requested, await cloud.StateAsync(late.OrderId));
        Assert.Equal([just.OrderId], (await cloud.ReadForSiteAsync()).Select(r => r.Content.OrderId));

        time.Now += OrderRequest.Margin;
        Assert.Equal(RequestState.TimedOut, await cloud.StateAsync(late.OrderId));

        // The clock of the cloud is corrected. What the customer read must stay true.
        time.Now -= OrderRequest.Margin + TimeSpan.FromSeconds(1);
        Assert.Equal(0, await cloud.AnswerAsync(late.OrderId, isAccepted: true));
    }

    [Fact]
    public async Task At_the_same_moment_only_one_of_accepting_refusing_and_withdrawing_counts()
    {
        await using var cloud = await RequestCloud.OpenAsync(server);
        var databases = Enumerable.Range(0, 3)
            .Select(_ => new PostgresDatabase(cloud.Pair.Cloud.AppConnection, Guid.NewGuid(), cloud.Till.Site.Time, new SystemIdSource(cloud.Till.Site.Time))).ToArray();
        var engines = databases.Select(cloud.CreateEngine).ToArray();
        var ends = new HashSet<RequestState>();
        for (var round = 0; round < 40; round++)
        {
            var id = cloud.Example().OrderId;
            await cloud.SendAsync(new RequestOrder(cloud.Example() with { OrderId = id }));
            using var start = new SemaphoreSlim(0);
            async Task<T> AtOnceAsync<T>(int program, ICommand<T> command)
            {
                await start.WaitAsync(Cancel);
                return await engines[(program + round) % 3].ExecuteAsync(command, cloud.Context(), Cancel);
            }

            var accept = AtOnceAsync(0, new AnswerRequests([new RequestAnswer(id, true, null)]));
            var refuse = AtOnceAsync(1, new AnswerRequests([new RequestAnswer(id, false, "Closed")]));
            var withdraw = AtOnceAsync(2, new WithdrawRequest(id));
            start.Release(3);
            var said = await withdraw;
            var end = await cloud.StateAsync(id);
            Assert.Equal((end == RequestState.Accepted ? 1 : 0, end == RequestState.Refused ? 1 : 0), (await accept, await refuse));
            Assert.Equal(end, said);
            ends.Add(end);
        }

        Assert.True(ends.Count > 1, "Always the same was first, so nothing happened at the same moment.");
        foreach (var database in databases) await database.DisposeAsync();
    }

    [Fact]
    public async Task An_accepted_request_stays_on_the_list_until_the_cloud_has_the_order_of_the_site()
    {
        await using var cloud = await RequestCloud.OpenAsync(server);
        var order = cloud.Example();
        await cloud.SendAsync(new RequestOrder(order));
        await cloud.AnswerAsync(order.OrderId, isAccepted: true);
        cloud.Till.Site.Time.Now += TimeSpan.FromDays(3);
        Assert.Equal(RequestState.Accepted, Assert.Single(await cloud.ReadForSiteAsync()).State);

        await cloud.Till.SendAsync(new PlaceOrder(order));
        Assert.Single(await cloud.ReadForSiteAsync());
        await cloud.Pair.SendAllAsync();
        Assert.Empty(await cloud.ReadForSiteAsync());
        Assert.Equal(RequestState.Accepted, await cloud.StateAsync(order.OrderId));
    }
}
