using System.Text.Json;
using Engine.Contracts.Calls;
using Engine.Contracts.Security;
using Engine.Runtime.Calls;
using Engine.Runtime.Json;
using Engine.Runtime.Requests;
using Engine.Storage.Tests.Requests;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Calls;

public sealed class CallTests(PostgresServer server)
{
    private static readonly Dictionary<string, string> Place = new() { ["room"] = "کمرہ 5" };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_place_that_calls_again_for_the_same_thing_stays_one_call()
    {
        await using var cloud = await RequestCloud.OpenAsync(server);
        var reader = new RequestReader(cloud.Pair.CloudDatabase, cloud.Till.Site.Time);
        var first = await cloud.SendAsync(new CallStaff(Guid.NewGuid(), "help", "Room 5", Place));
        cloud.Till.Site.Time.Now += TimeSpan.FromSeconds(1);
        Assert.Equal(first.CallId, (await cloud.SendAsync(new CallStaff(Guid.NewGuid(), "help", "Room 5", Place))).CallId);
        var bill = await cloud.SendAsync(new CallStaff(Guid.NewGuid(), "bill", "Room 5", Place));
        var other = await cloud.SendAsync(new CallStaff(Guid.NewGuid(), "help", "Room 6", null));

        var calls = await ReadAsync();
        Assert.Equal([first.CallId], calls.Take(1).Select(c => c.CallId));
        Assert.Equal(new[] { first.CallId, bill.CallId, other.CallId }.Order(), calls.Select(c => c.CallId).Order());
        Assert.Equal(Text(first), Text(calls[0]));

        // Once somebody came, the same place can call again.
        Assert.Equal(1, await cloud.SendAsync(new EndCalls([first.CallId, Guid.NewGuid()])));
        Assert.Equal(0, await cloud.SendAsync(new EndCalls([first.CallId])));
        Assert.NotEqual(first.CallId, (await cloud.SendAsync(new CallStaff(Guid.NewGuid(), "help", "Room 5", Place))).CallId);
        Assert.Equal(3, (await ReadAsync()).Count);

        // Nobody came. The customer may call again then, too.
        await cloud.NoteContactAsync();
        cloud.Till.Site.Time.Now += CallStaffHandler.Longest;
        Assert.Empty(await ReadAsync());
        await cloud.NoteContactAsync();
        Assert.NotEqual(bill.CallId, (await cloud.SendAsync(new CallStaff(Guid.NewGuid(), "bill", "Room 5", Place))).CallId);
        Assert.Single(await ReadAsync());

        Task<IReadOnlyList<CustomerCall>> ReadAsync() => reader.ReadCallsAsync(cloud.Till.Site.Business, cloud.Till.Site.Site, Cancel);
    }

    [Fact]
    public async Task Nobody_can_call_a_site_that_would_not_hear_it()
    {
        await using var cloud = await RequestCloud.OpenAsync(server, hasContact: false);
        Assert.Equal("call.site-closed", await cloud.RefusalAsync(new CallStaff(Guid.NewGuid(), "help", "Room 5", null)));
        await cloud.NoteContactAsync();
        await cloud.SendAsync(new CallStaff(Guid.NewGuid(), "help", "Room 5", null));
    }

    [Fact]
    public async Task A_call_stays_on_the_screens_until_one_of_the_staff_takes_care_of_it()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var waiting = new WaitingRequests(till.Site.Database, till.Site.Business, till.Site.Site);

        // The clock of the site is an hour ahead, so its own calculation would hide both.
        var called = till.Site.Time.Now - TimeSpan.FromHours(1);
        var (first, second) = (Create("Room 5", called), Create("Room 6", called.AddSeconds(1)));
        Assert.True(await IsNewsAsync(second, first));
        for (var i = 0; i < 2; i++) await ReceiveAsync(second, first);
        Assert.False(await IsNewsAsync(second, first));
        till.Site.Role = StaffRole.Operator;
        Assert.Equal([Text(first), Text(second)], (await till.Site.AskAsync(new ListCalls())).Select(Text));

        await till.SendAsync(new EndCall(first.CallId));
        Assert.Equal("call.ended", await till.RefusalAsync(new EndCall(first.CallId)));
        Assert.Equal("call.ended", await till.RefusalAsync(new EndCall(Guid.NewGuid())));
        Assert.Equal(second.CallId, Assert.Single(await till.Site.AskAsync(new ListCalls())).CallId);
        Assert.Equal([first.CallId], await waiting.ReadEndedCallsAsync(Cancel));

        // The cloud has not heard of it yet, which must not bring the call back.
        await ReceiveAsync(second, first);
        Assert.Equal(second.CallId, Assert.Single(await till.Site.AskAsync(new ListCalls())).CallId);
        await ReceiveAsync(second);
        Assert.Empty(await waiting.ReadEndedCallsAsync(Cancel));
        await ReceiveAsync();
        Assert.Empty(await till.Site.AskAsync(new ListCalls()));
        Assert.Equal(
            ["call.received", "call.received", "call.ended", "call.ended"],
            (await till.Site.EventsAsync()).Select(e => e.Type).Where(t => t.StartsWith("call.", StringComparison.Ordinal)));

        Task ReceiveAsync(params CustomerCall[] calls) => till.SendAsync(new ReceiveRequests([]) { Calls = calls });
        Task<bool> IsNewsAsync(params CustomerCall[] calls) => waiting.IsNewsAsync(RequestList.Create([], calls, []), Cancel);
    }

    private static CustomerCall Create(string place, DateTimeOffset called) => new(Guid.NewGuid(), "help", place, Place, called, called + CallStaffHandler.Longest);

    private static string Text(CustomerCall call) => JsonSerializer.Serialize(call, EngineJson.Options);
}
