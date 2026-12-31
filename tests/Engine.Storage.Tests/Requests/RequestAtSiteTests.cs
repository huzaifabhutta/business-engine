using System.Text.Json;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Runtime.Items;
using Engine.Runtime.Json;
using Engine.Runtime.Requests;
using Engine.Storage.Tests.Licences;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;

namespace Engine.Storage.Tests.Requests;

public sealed class RequestAtSiteTests(PostgresServer server)
{
    private readonly Guid _kitchen = Guid.NewGuid();
    private readonly MenuGroup _group = new(Guid.NewGuid(), "Main", 1, true);
    private readonly DishSize _size = new(Guid.NewGuid(), "Full", 1_800);

    [Fact]
    public async Task A_new_request_waits_for_the_staff_and_is_forgotten_when_the_cloud_ended_it()
    {
        await using var till = await OpenAsync();
        var (first, second) = (Listed(till), Listed(till));
        for (var i = 0; i < 2; i++) Assert.Equal(0, await till.SendAsync(new ReceiveRequests([first, second])));
        var waiting = await till.Site.AskAsync(new ListRequests());
        Assert.Equal(new[] { first, second }.Select(Text).Order(), waiting.Select(w => Text(new ListedRequest(w.Content, w.RequestedAt, w.AnswerBy, false))).Order());
        Assert.All(waiting, w => Assert.Null(w.IsAccepted));

        await till.SendAsync(new ReceiveRequests([second]));
        Assert.Equal(second.Content.OrderId, Assert.Single(await till.Site.AskAsync(new ListRequests())).Content.OrderId);
        Assert.Equal("request.ended", await till.RefusalAsync(new AnswerRequest(first.Content.OrderId, true, null)));
        await till.SendAsync(new ReceiveRequests([]));
        Assert.Empty(await till.Site.AskAsync(new ListRequests()));
        Assert.Empty(await till.Site.AskAsync(new ListOpenOrders()));
        Assert.Equal(
            ["request.received", "request.received", "request.ended", "request.ended"],
            (await till.Site.EventsAsync()).Select(e => e.Type).Where(t => t.StartsWith("request.", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task An_accepted_request_becomes_one_order_with_its_kitchen_ticket_once_the_cloud_has_confirmed_it()
    {
        await using var till = await OpenAsync();
        var request = Listed(till);
        var id = request.Content.OrderId;
        await till.SendAsync(new ReceiveRequests([request]));
        till.Site.Role = StaffRole.Operator;
        var waiter = till.Site.User;
        await till.SendAsync(new AnswerRequest(id, true, null));
        till.Site.Role = StaffRole.Owner;

        // The customer may have been faster, so nobody starts to cook before the cloud says so.
        await till.SendAsync(new ReceiveRequests([request]));
        Assert.True(Assert.Single(await till.Site.AskAsync(new ListRequests())).IsAccepted);
        Assert.Empty(await till.Site.AskAsync(new ListOpenOrders()));
        Assert.Empty(await till.Site.AskAsync(new ListKitchenTickets(_kitchen)));

        // Meanwhile the menu changes. The customer was promised this dish at this price.
        await till.SendAsync(new SaveItem(till.Large with { Price = new Money(1_900) }));
        await till.SendAsync(new SaveDish(new Dish(till.Large.ItemId, _group.GroupId, 1, true, [_size with { Price = 1_900 }])));
        await till.SendAsync(new ChangeAvailability(till.Large.ItemId, null, Availability.SoldOutToday));
        foreach (var placed in new[] { 1, 0, 0 }) Assert.Equal(placed, await till.SendAsync(new ReceiveRequests([request with { IsAccepted = true }])));

        var order = Assert.Single(await till.Site.AskAsync(new ListOpenOrders()));
        Assert.Equal((JsonSerializer.Serialize(request.Content, EngineJson.Options), FulfilmentStatus.Accepted), (JsonSerializer.Serialize(order.Content, EngineJson.Options), order.Status));
        var ticket = Assert.Single(await till.Site.AskAsync(new ListKitchenTickets(_kitchen)));
        Assert.Equal((id, "Large", 1m), (ticket.OrderId, Assert.Single(ticket.Lines).Name, ticket.Lines[0].Quantity));
        Assert.Empty(await till.Site.AskAsync(new ListRequests()));
        Assert.Equal($"{waiter}", await till.Site.Raw.ReadAsync<string>("SELECT user_id FROM audit_entries WHERE action = 'order.placed'"), ignoreCase: true);
    }

    [Fact]
    public async Task A_refused_request_never_becomes_an_order_and_the_answer_waits_for_the_cloud()
    {
        await using var till = await OpenAsync();
        var request = Listed(till);
        await till.SendAsync(new ReceiveRequests([request]));
        await till.SendAsync(new AnswerRequest(request.Content.OrderId, false, "  Too busy "));
        var waiting = new WaitingRequests(till.Site.Database, till.Site.Business, till.Site.Site);
        Assert.Equal([new RequestAnswer(request.Content.OrderId, false, "Too busy")], await waiting.ReadAnswersAsync(CancellationToken.None));
        Assert.Equal("request.answered", await till.RefusalAsync(new AnswerRequest(request.Content.OrderId, true, null)));

        await till.SendAsync(new ReceiveRequests([]));
        Assert.Empty(await waiting.ReadAnswersAsync(CancellationToken.None));
        Assert.Empty(await till.Site.AskAsync(new ListOpenOrders()));
        Assert.Empty(await till.Site.AskAsync(new ListKitchenTickets(_kitchen)));
    }

    [Fact]
    public async Task Staff_cannot_accept_what_the_site_cannot_make_and_a_refusal_needs_a_reason()
    {
        await using var till = await OpenAsync();
        var request = Listed(till);
        var id = request.Content.OrderId;
        await till.SendAsync(new ReceiveRequests([request]));
        await till.SendAsync(new ChangeAvailability(till.Large.ItemId, null, Availability.SoldOutToday));
        Assert.Equal("order.sold-out", await till.RefusalAsync(new AnswerRequest(id, true, null)));
        Assert.Equal("order.reason-missing", await till.RefusalAsync(new AnswerRequest(id, false, " ")));
        Assert.Equal("request.reason-long", await till.RefusalAsync(new AnswerRequest(id, false, new string('x', 201))));
        Assert.Equal("request.ended", await till.RefusalAsync(new AnswerRequest(Guid.NewGuid(), false, "Closed")));
        Assert.Null(Assert.Single(await till.Site.AskAsync(new ListRequests())).IsAccepted);
        await till.SendAsync(new AnswerRequest(id, false, new string('x', 200)));
    }

    [Fact]
    public async Task An_order_that_was_accepted_on_a_computer_that_broke_is_still_made_and_one_that_was_changed_stays_changed()
    {
        await using var till = await OpenAsync();
        var request = Listed(till) with { IsAccepted = true };
        Assert.Equal(1, await till.SendAsync(new ReceiveRequests([request])));
        Assert.Single(await till.Site.AskAsync(new ListKitchenTickets(_kitchen)));

        await till.SendAsync(new ChangeFulfilment(request.Content.OrderId, FulfilmentStatus.Ready, null, null));
        Assert.Equal(0, await till.SendAsync(new ReceiveRequests([request])));
        Assert.Equal(FulfilmentStatus.Ready, Assert.Single(await till.Site.AskAsync(new ListOpenOrders())).Status);
    }

    [Fact]
    public async Task Only_a_list_that_changes_something_is_worth_a_command()
    {
        await using var till = await OpenAsync();
        var waiting = new WaitingRequests(till.Site.Database, till.Site.Business, till.Site.Site);
        var request = Listed(till);
        ListedRequest[][] steps = [[request], [request with { IsAccepted = true }], []];
        Assert.False(await IsNewsAsync([]));
        foreach (var step in steps.Take(2))
        {
            Assert.True(await IsNewsAsync(step));
            await till.SendAsync(new ReceiveRequests(step));
            Assert.False(await IsNewsAsync(step));
        }

        Assert.False(await IsNewsAsync([]));

        // Accepted on a computer that broke before it had the order.
        Assert.True(await IsNewsAsync([Listed(till) with { IsAccepted = true }]));

        Task<bool> IsNewsAsync(ListedRequest[] list) => waiting.IsNewsAsync(new RequestList(list, string.Empty), CancellationToken.None);
    }

    [Fact]
    public async Task Without_a_licence_nobody_accepts_a_new_request_but_one_that_was_accepted_before_is_made()
    {
        using var licences = new TestLicences();
        await using var till = await OpenAsync();
        await till.Site.BecomeLiveAsync(null);
        till.Site.Licences = licences.Guard;
        till.Site.Use();
        await licences.RenewAsync(till.Site);
        var (accepted, late) = (Listed(till), Listed(till));
        await till.SendAsync(new ReceiveRequests([accepted]));
        await till.SendAsync(new AnswerRequest(accepted.Content.OrderId, true, null));

        till.Site.Time.Now += TimeSpan.FromDays(35);
        late = late with { RequestedAt = till.Site.Time.Now, AnswerBy = till.Site.Time.Now + OrderRequest.AnswerWithin };
        Assert.Equal(1, await till.SendAsync(new ReceiveRequests([accepted with { IsAccepted = true }, late])));
        Assert.Equal("licence.ended", await till.RefusalAsync(new AnswerRequest(late.Content.OrderId, true, null)));
        await till.SendAsync(new AnswerRequest(late.Content.OrderId, false, "Closed today"));
    }

    private ListedRequest Listed(Till till)
    {
        var now = till.Site.Time.Now;
        return new ListedRequest(RequestCloud.Draft(Till.Line(till.Large, 1) with { VariantId = _size.SizeId }), now, now + OrderRequest.AnswerWithin, IsAccepted: false);
    }

    private static string Text(ListedRequest request) => JsonSerializer.Serialize(request, EngineJson.Options);

    /// <summary>A restaurant with a kitchen that makes the larger item.</summary>
    private async Task<Till> OpenAsync()
    {
        var till = await Till.OpenAsync(await TestSite.CreateAsync(DatabaseKind.Sqlite, server, [new RestaurantModule()]), "restaurant");
        await till.SendAsync(new SaveMenuGroup(_group));
        await till.SendAsync(new SaveDish(new Dish(till.Large.ItemId, _group.GroupId, 1, true, [_size])));
        await till.SendAsync(new SavePlace(new Place(_kitchen, "Kitchen", 1, true, false, true, [_group.GroupId])));
        return till;
    }
}
