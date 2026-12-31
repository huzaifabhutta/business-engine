using Engine.Contracts.Items;
using Engine.Contracts.Jobs;
using Engine.Contracts.Modules;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Requests;
using Engine.Runtime.Settings;
using Engine.Storage.Tests.Modules.Restaurant;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;
using Modules.SelfOrdering;
using Modules.SelfOrdering.Acceptance;
using Modules.SelfOrdering.Spots;

namespace Engine.Storage.Tests.Modules.SelfOrdering;

public sealed class StraightThroughTests(PostgresServer server) : IAsyncLifetime
{
    private const string Ali = "phone-1";
    private const string Zara = "phone-2";

    private readonly List<ListedRequest> _cloud = [];
    private Diner _diner = null!;

    public async ValueTask InitializeAsync()
    {
        _diner = await Diner.OpenAsync(DatabaseKind.Sqlite, server, new SelfOrderingModule());
        _diner.Site.Role = StaffRole.Owner;
        await _diner.OpenKitchensAsync();
        foreach (var table in new[] { _diner.One, _diner.Two })
            await _diner.Till.SendAsync(new SaveSpot(new Spot(table.TableId, table.Name, Channels.DineIn, Place(table), true)));
        await _diner.Till.SendAsync(new SaveSpot(new Spot(Guid.NewGuid(), "Counter", Channels.Takeaway, new Dictionary<string, string>(), true)));
    }

    public ValueTask DisposeAsync() => _diner.DisposeAsync();

    [Fact]
    public async Task The_first_order_of_a_phone_waits_and_later_ones_go_to_the_kitchen_at_once_and_on_the_same_bill()
    {
        var first = await AskAsync(Ali, _diner.One, Naan(2));
        Assert.Null(await AnswerOfAsync(first));
        Assert.Empty(await PrintedAsync());
        var waiter = await AcceptAsync(first, StaffRole.Operator);
        Assert.Equal(["Tandoor: Table 1: 2 Naan"], await PrintedAsync());

        var second = await AskAsync(Ali, _diner.One, Naan(3));
        Assert.True(await AnswerOfAsync(second));

        // Nobody cooks before the cloud has said that the answer counts.
        Assert.Empty(await PrintedAsync());
        await ConfirmAsync();
        Assert.Equal(["Tandoor: Table 1: 3 Naan"], await PrintedAsync());

        var bill = Assert.Single(await OpenAsync());
        Assert.Equal((first, "2+3"), (bill.Content.OrderId, Quantities(bill)));
        Assert.Equal(2, await _diner.Site.Raw.ReadAsync<int>($"SELECT COUNT(*) FROM audit_entries WHERE action = 'order.placed' AND user_id = '{waiter.ToString().ToUpperInvariant()}'"));
    }

    [Fact]
    public async Task A_second_phone_waits_once_and_then_adds_to_the_same_bill_too()
    {
        var first = await AskAsync(Ali, _diner.One, Naan(1));
        await AcceptAsync(first);
        var other = await AskAsync(Zara, _diner.One, Naan(2));
        Assert.Null(await AnswerOfAsync(other));
        await AcceptAsync(other);
        foreach (var (phone, count) in new[] { (Zara, 3), (Ali, 4), (Zara, 5) })
        {
            Assert.True(await AnswerOfAsync(await AskAsync(phone, _diner.One, Naan(count))));
            await ConfirmAsync();
        }

        var bill = Assert.Single(await OpenAsync());
        Assert.Equal((first, "1+2+3+4+5"), (bill.Content.OrderId, Quantities(bill)));
    }

    [Fact]
    public async Task What_a_guest_orders_joins_the_bill_that_a_waiter_began()
    {
        var order = _diner.Order(_diner.One, Naan(1));
        await _diner.Till.SendAsync(new PlaceOrder(order));
        var asked = await AskAsync(Ali, _diner.One, Naan(2));
        Assert.Null(await AnswerOfAsync(asked));
        await AcceptAsync(asked);
        var bill = Assert.Single(await OpenAsync());
        Assert.Equal((order.OrderId, "1+2", $"{_diner.Site.User}"), (bill.Content.OrderId, Quantities(bill), bill.Content.Attributes![OrderAttributes.Waiter]));
        Assert.True(await AnswerOfAsync(await AskAsync(Ali, _diner.One, Naan(3))));
    }

    [Fact]
    public async Task The_codes_of_all_tables_that_stand_together_lead_to_the_same_bill()
    {
        var order = _diner.Order(_diner.One, Naan(1));
        order = order with { Attributes = new Dictionary<string, string>(order.Attributes!) { [OrderAttributes.Table] = OrderTables.Write([_diner.One.TableId, _diner.Two.TableId]) } };
        await _diner.Till.SendAsync(new PlaceOrder(order));
        await AcceptAsync(await AskAsync(Ali, _diner.Two, Naan(2)));
        await AcceptAsync(await AskAsync(Zara, _diner.One, Naan(3)));
        Assert.True(await AnswerOfAsync(await AskAsync(Ali, _diner.Two, Naan(4))));
        await ConfirmAsync();
        var bill = Assert.Single(await OpenAsync());
        Assert.Equal((order.OrderId, "1+2+3+4"), (bill.Content.OrderId, Quantities(bill)));
    }

    [Fact]
    public async Task After_the_bill_is_paid_the_same_phone_waits_again()
    {
        await AcceptAsync(await AskAsync(Ali, _diner.One, Naan(1)));
        await PayAsync();
        await PrintedAsync();
        var next = await AskAsync(Ali, _diner.One, Naan(2));
        Assert.Null(await AnswerOfAsync(next));
        await ConfirmAsync();
        Assert.Empty(await PrintedAsync());

        // Other guests sit there now. That their bill is open does not help the old phone.
        await AcceptAsync(await AskAsync(Zara, _diner.One, Naan(3)));
        Assert.Null(await AnswerOfAsync(await AskAsync(Ali, _diner.One, Naan(4))));
    }

    [Fact]
    public async Task An_order_that_was_accepted_just_before_the_bill_was_paid_gets_a_bill_of_its_own()
    {
        await AcceptAsync(await AskAsync(Ali, _diner.One, Naan(1)));
        var late = await AskAsync(Ali, _diner.One, Naan(2));
        Assert.True(await AnswerOfAsync(late));
        await PayAsync();
        await ConfirmAsync();
        var bill = Assert.Single(await OpenAsync());
        Assert.Equal((late, "2"), (bill.Content.OrderId, Quantities(bill)));
    }

    [Fact]
    public async Task A_business_can_let_the_staff_see_each_order_which_still_joins_the_bill()
    {
        Assert.Equal(new Acceptance(false, null, null), await _diner.Site.AskAsync(new ReadAcceptance()));
        await AcceptAsync(await AskAsync(Ali, _diner.One, Naan(1)));
        await _diner.Till.SendAsync(new ChooseAcceptance(true));
        Assert.True((await _diner.Site.AskAsync(new ReadAcceptance())).StaffSeeEachOrder);
        var second = await AskAsync(Ali, _diner.One, Naan(2));
        Assert.Null(await AnswerOfAsync(second));
        await AcceptAsync(second);
        Assert.Equal("1+2", Quantities(Assert.Single(await OpenAsync())));

        await _diner.Till.SendAsync(new ChooseAcceptance(false));
        Assert.True(await AnswerOfAsync(await AskAsync(Ali, _diner.One, Naan(3))));
    }

    [Fact]
    public async Task A_large_order_waits_for_the_staff_also_from_a_phone_that_was_accepted_before()
    {
        await AcceptAsync(await AskAsync(Ali, _diner.One, Naan(1)));

        // One naan costs 40 rupees. What is exactly at a limit still goes through.
        await _diner.Till.SendAsync(new ChooseAcceptance(false) { MostAmount = 200 });
        Assert.True(await AnswerOfAsync(await AskAsync(Ali, _diner.One, Naan(5))));
        Assert.Null(await AnswerOfAsync(await AskAsync(Ali, _diner.One, Naan(3), Naan(3))));
        await _diner.Till.SendAsync(new ChooseAcceptance(false) { MostQuantity = 4 });
        Assert.True(await AnswerOfAsync(await AskAsync(Ali, _diner.One, Naan(4))));
        var large = await AskAsync(Ali, _diner.One, Naan(2), Naan(3));
        Assert.Null(await AnswerOfAsync(large));

        // Once the staff have seen it, it is on the same bill.
        await AcceptAsync(large);
        Assert.Single(await OpenAsync());
        await _diner.Till.SendAsync(new ChooseAcceptance(false));
        Assert.True(await AnswerOfAsync(await AskAsync(Ali, _diner.One, Naan(90))));
        Assert.Equal("selfordering.limit-invalid", await _diner.Till.RefusalAsync(new ChooseAcceptance(false) { MostAmount = 0 }));
        Assert.Equal("selfordering.limit-invalid", await _diner.Till.RefusalAsync(new ChooseAcceptance(false) { MostQuantity = -1 }));
    }

    [Fact]
    public async Task A_phone_that_was_accepted_at_one_table_waits_at_another_one()
    {
        var first = await AskAsync(Ali, _diner.One, Naan(1));
        await AcceptAsync(first);
        var elsewhere = await AskAsync(Ali, _diner.Two, Naan(2));
        Assert.Null(await AnswerOfAsync(elsewhere));
        await AcceptAsync(elsewhere);
        Assert.Equal([(first, "1"), (elsewhere, "2")], (await OpenAsync()).Select(o => (o.Content.OrderId, Quantities(o))));
    }

    [Fact]
    public async Task Strangers_at_the_counter_never_share_a_bill_but_everyone_adds_to_their_own()
    {
        var (first, other) = (await AskAsync(Ali, null, Naan(1)), await AskAsync(Zara, null, Naan(2)));
        await AcceptAsync(first);
        await AcceptAsync(other);
        Assert.True(await AnswerOfAsync(await AskAsync(Zara, null, Naan(3))));
        await ConfirmAsync();
        Assert.Equal(["1", "2+3"], (await OpenAsync()).Select(Quantities).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task With_two_bills_at_one_table_a_new_guest_gets_a_third_one_and_known_guests_keep_theirs()
    {
        await AcceptAsync(await AskAsync(Ali, _diner.One, Naan(1)));
        await _diner.Till.SendAsync(new PlaceOrder(_diner.Order(_diner.One, Naan(2))));
        await AcceptAsync(await AskAsync(Zara, _diner.One, Naan(3)));
        await AskAsync(Ali, _diner.One, Naan(4));
        await ConfirmAsync();
        Assert.Equal(["1+4", "2", "3"], (await OpenAsync()).Select(Quantities).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task What_the_kitchen_cannot_make_waits_for_the_staff_instead_of_going_through()
    {
        await AcceptAsync(await AskAsync(Ali, _diner.One, Naan(1)));
        await _diner.Till.SendAsync(new ChangeAvailability(_diner.Naan.ItemId, null, Availability.SoldOutToday));
        Assert.Null(await AnswerOfAsync(await AskAsync(Ali, _diner.One, Naan(2))));
        Assert.True(await AnswerOfAsync(await AskAsync(Ali, _diner.One, Diner.Line(_diner.Karahi, _diner.Full))));
    }

    [Fact]
    public async Task Nothing_goes_through_for_somebody_who_does_not_work_here_any_more()
    {
        await AcceptAsync(await AskAsync(Ali, _diner.One, Naan(1)), StaffRole.Operator);
        var settings = await _diner.Till.ReadAsync(t => t.Settings.FindLatestAsync(TestContext.Current.CancellationToken));
        await _diner.Till.SendAsync(new ApplySettings(settings! with { Staff = [.. settings.Staff.Where(s => s.UserId != _diner.Site.Staff[StaffRole.Operator])] }));
        var next = await AskAsync(Ali, _diner.One, Naan(2));
        Assert.Null(await AnswerOfAsync(next));
        await AcceptAsync(next);
        Assert.Equal("1+2", Quantities(Assert.Single(await OpenAsync())));
    }

    [Fact]
    public async Task Orders_that_name_no_sender_or_did_not_come_from_a_code_are_left_to_the_staff()
    {
        await AcceptAsync(await AskAsync(null, _diner.One, Naan(1)));
        Assert.Null(await AnswerOfAsync(await AskAsync(null, _diner.One, Naan(2))));

        // The same address twice, but from a page of the business and not from a table.
        var delivery = new OrderDraft(Guid.NewGuid(), Channels.Takeaway, [Naan(3)], Immediate, [], new Dictionary<string, string> { ["address"] = "12" });
        await SendAsync(new ListedRequest(delivery, Now, Now + OrderRequest.AnswerWithin, false) { Sender = Ali });
        await AcceptAsync(delivery.OrderId);
        var again = delivery with { OrderId = Guid.NewGuid(), Lines = [Naan(4)] };
        await SendAsync(new ListedRequest(again, Now, Now + OrderRequest.AnswerWithin, false) { Sender = Ali });
        Assert.Null(await AnswerOfAsync(again.OrderId));
    }

    [Fact]
    public async Task A_module_can_neither_let_an_unknown_guest_through_nor_stop_an_accepted_order_by_failing()
    {
        var rule = new CarelessModule();
        await using var till = await Till.OpenAsync(await TestSite.CreateAsync(DatabaseKind.Sqlite, server, [rule]), "careless");
        var known = new OrderDraft(Guid.NewGuid(), "web", [Till.Line(till.Small, 1)], Immediate, []);

        // Zara was accepted for this order, and Ali was not.
        var hers = new ListedRequest(known, till.Site.Time.Now, till.Site.Time.Now + OrderRequest.AnswerWithin, false) { Sender = Zara };
        await till.SendAsync(new ReceiveRequests([hers]));
        await till.SendAsync(new AnswerRequest(known.OrderId, true, null));
        await till.SendAsync(new ReceiveRequests([hers with { IsAccepted = true }]));
        rule.Decide = open => new RequestDecision(open[0].Content.OrderId, GoesAhead: true);
        var asked = new ListedRequest(known with { OrderId = Guid.NewGuid(), Lines = [Till.Line(till.Small, 2)] }, till.Site.Time.Now, till.Site.Time.Now + OrderRequest.AnswerWithin, false) { Sender = Ali };
        await till.SendAsync(new ReceiveRequests([asked]));
        Assert.Null(Assert.Single(await till.Site.AskAsync(new ListRequests())).IsAccepted);

        rule.Decide = _ => throw new InvalidOperationException("Broken");
        var other = asked with { Content = asked.Content with { OrderId = Guid.NewGuid(), Lines = [Till.Line(till.Small, 3)] } };
        await till.SendAsync(new ReceiveRequests([asked, other]));
        Assert.All(await till.Site.AskAsync(new ListRequests()), r => Assert.Null(r.IsAccepted));
        await till.SendAsync(new AnswerRequest(asked.Content.OrderId, true, null));
        await till.SendAsync(new ReceiveRequests([asked with { IsAccepted = true }]));
        Assert.Equal(["1", "2"], (await till.Site.AskAsync(new ListOpenOrders())).Select(Quantities).Order(StringComparer.Ordinal));
    }

    private static Fulfilment Immediate => new(FulfilmentMethod.Immediate, null, null, null);

    private DateTimeOffset Now => _diner.Site.Time.Now;

    private static Dictionary<string, string> Place(Table table) => new() { [OrderAttributes.Table] = $"{table.TableId}" };

    private SaleLine Naan(int quantity) => Diner.Line(_diner.Naan, _diner.Plain, quantity);

    private static string Quantities(OrderInfo order) => string.Join('+', order.Content.Lines.Select(l => $"{l.Quantity:0}"));

    private Task<IReadOnlyList<OrderInfo>> OpenAsync() => _diner.Site.AskAsync(new ListOpenOrders());

    /// <summary>A guest sends an order, and the site hears of it.</summary>
    private async Task<Guid> AskAsync(string? phone, Table? table, params SaleLine[] lines)
    {
        _diner.Site.Time.Now += TimeSpan.FromSeconds(10);
        var order = table is null
            ? new OrderDraft(Guid.NewGuid(), Channels.Takeaway, lines, Immediate, [])
            : new OrderDraft(Guid.NewGuid(), Channels.DineIn, lines, Immediate, [], Place(table));
        await SendAsync(new ListedRequest(order, Now, Now + OrderRequest.AnswerWithin, IsAccepted: false) { Sender = phone });
        return order.OrderId;
    }

    private async Task SendAsync(ListedRequest request)
    {
        _cloud.Add(request);
        await _diner.Till.SendAsync(new ReceiveRequests([.. _cloud]));
    }

    private async Task<bool?> AnswerOfAsync(Guid order) => (await _diner.Site.AskAsync(new ListRequests())).Single(r => r.Content.OrderId == order).IsAccepted;

    private async Task<Guid> AcceptAsync(Guid order, StaffRole role = StaffRole.Owner)
    {
        _diner.Site.Role = role;
        var user = _diner.Site.User;
        await _diner.Till.SendAsync(new AnswerRequest(order, true, null));
        _diner.Site.Role = StaffRole.Owner;
        await ConfirmAsync();
        return user;
    }

    /// <summary>The cloud gets the answers, and says that they counted.</summary>
    private async Task ConfirmAsync()
    {
        var waiting = new WaitingRequests(_diner.Site.Database, _diner.Site.Business, _diner.Site.Site);
        foreach (var answer in await waiting.ReadAnswersAsync(TestContext.Current.CancellationToken))
        {
            var index = _cloud.FindIndex(r => r.Content.OrderId == answer.OrderId);
            _cloud[index] = _cloud[index] with { IsAccepted = true };
        }

        await _diner.Till.SendAsync(new ReceiveRequests([.. _cloud]));
        _cloud.RemoveAll(r => r.IsAccepted);
    }

    private async Task PayAsync()
    {
        var bill = Assert.Single(await OpenAsync());
        await _diner.Till.SendAsync(new CompleteSale(OrderTests.Sale(bill.Content, Till.Pay(PaymentMethod.Cash, 46.40m))));
    }

    private async Task<IReadOnlyList<string>> PrintedAsync()
    {
        var jobs = await _diner.Site.AskAsync(new ListWaitingJobs(null));
        foreach (var job in jobs) await _diner.Till.SendAsync(new MarkJob(job.JobId, JobState.Printed));
        return [.. jobs.Select(j => $"{j.Content.Destination}: {j.Content.Title}: {string.Join(" + ", j.Content.Lines.Select(l => $"{l.Quantity:0} {l.Text}"))}")];
    }

    private sealed class CarelessModule : IModule, IRequestRule
    {
        public Func<IReadOnlyList<OpenOrder>, RequestDecision?> Decide { get; set; } = _ => null;

        public string Name => "careless";

        public int Version => 1;

        public EngineVersionRange Engine { get; } = new(1, 1);

        public void Register(IModuleRegistry registry) => registry.AddRequestRule(this);

        public ValueTask<RequestDecision?> DecideAsync(OrderDraft request, IReadOnlyList<OpenOrder> open, ModuleContext context, CancellationToken cancel) =>
            ValueTask.FromResult(Decide(open));
    }
}
