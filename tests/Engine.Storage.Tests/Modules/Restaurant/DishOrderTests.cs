using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Engine.Storage.Tests.Modules.Restaurant;

public sealed class DishOrderTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task Guests_order_add_move_join_and_pay(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var first = diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Half, 1, diner.Butter), Diner.Line(diner.Naan, diner.Plain, 4));
        await diner.Till.SendAsync(new PlaceOrder(first));
        var more = first with { Lines = [.. first.Lines, Diner.Line(diner.Karahi, diner.Full)] };
        Assert.Equal(2, await diner.Till.SendAsync(new ChangeOrder(more, 1)));

        var moved = more with { Attributes = new Dictionary<string, string>(more.Attributes!) { [OrderAttributes.Table] = $"{diner.Two.TableId}" } };
        Assert.Equal(3, await diner.Till.SendAsync(new ChangeOrder(moved, 2)));

        var second = diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain, 1));
        await diner.Till.SendAsync(new PlaceOrder(second));
        await diner.Till.SendAsync(new JoinOrders(first.OrderId, 3, second.OrderId, 1));

        // Half with butter 1,070, full 1,800 and 5 naan for 200: 3,070 and 16% tax.
        var open = Assert.Single(await diner.Site.AskAsync(new ListOpenOrders()));
        Assert.Equal((4, $"{diner.Two.TableId}"), (open.Content.Lines.Count, open.Content.Attributes![OrderAttributes.Table]));
        var sale = await diner.Till.SendAsync(new CompleteSale(OrderTests.Sale(open.Content, Till.Pay(PaymentMethod.Cash, 3_561.20m))));
        Assert.Equal((3_070m, 3_561.20m), (sale.Net, sale.Total));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_wrong_price_size_or_extra_is_refused_with_a_reason_that_helps(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var half = Diner.Line(diner.Karahi, diner.Half);

        Assert.Equal("The price of Chicken Karahi is now Rs 950. Please add it again.", await diner.ReasonAsync(diner.Order(diner.One, half with { UnitPrice = 949 })));
        Assert.Contains("now Rs 1070", await diner.ReasonAsync(diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Half, 1, diner.Butter) with { UnitPrice = 950 })), StringComparison.Ordinal);
        Assert.Equal("Please choose a size for Chicken Karahi.", await diner.ReasonAsync(diner.Order(diner.One, half with { VariantId = null })));
        Assert.Contains("no longer sold in this size", await diner.ReasonAsync(diner.Order(diner.One, half with { VariantId = diner.Plain.SizeId })), StringComparison.Ordinal);
        Assert.Contains("extra", await diner.ReasonAsync(diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain, 1, diner.Butter))), StringComparison.Ordinal);

        // The same extra twice is one extra, and a plain item has no size.
        await diner.Till.SendAsync(new PlaceOrder(diner.Order(
            diner.One,
            Diner.Line(diner.Karahi, diner.Half, 1, diner.Butter) with { Attributes = new Dictionary<string, string> { [LineAttributes.Extras] = $"{diner.Butter.ExtraId},{diner.Butter.ExtraId}" } },
            Till.Line(diner.Till.Small, 1))));
        Assert.Contains("not on the menu", await diner.ReasonAsync(diner.Order(diner.One, Till.Line(diner.Till.Small, 1) with { VariantId = Guid.NewGuid() })), StringComparison.Ordinal);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_new_menu_applies_to_what_is_added_and_not_to_what_guests_already_ordered(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var order = diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Half, 2, diner.Butter));
        await diner.Till.SendAsync(new PlaceOrder(order));
        diner.Site.Role = StaffRole.Owner;
        await diner.Till.SendAsync(new SaveDish(diner.KarahiDish with { Sizes = [diner.Half with { Price = 990 }] }));
        await diner.Till.SendAsync(new SaveExtra(diner.Butter with { IsActive = false }));
        diner.Site.Role = StaffRole.Operator;

        // One less, a note and another dish are fine. One more at the old price is not.
        var old = order.Lines[0] with { Quantity = 1, Attributes = new Dictionary<string, string>(order.Lines[0].Attributes!) { [LineAttributes.Note] = "کم مرچ" } };
        var changed = order with { Lines = [old, Diner.Line(diner.Naan, diner.Plain)] };
        Assert.Equal(2, await diner.Till.SendAsync(new ChangeOrder(changed, 1)));
        await diner.ReasonAsync(changed with { Lines = [old with { Quantity = 2 }] }, 2);
        await diner.ReasonAsync(changed with { Lines = [old with { UnitPrice = 1 }] }, 2);
        await diner.ReasonAsync(changed with { Lines = [old, Diner.Line(diner.Karahi, diner.Half)] }, 2);
        await diner.ReasonAsync(changed with { Lines = [old, Diner.Line(diner.Karahi, diner.Full)] }, 2);

        // 1,070 and 40 with 16% tax, at the prices the guests saw.
        Assert.Equal(1_287.60m, (await diner.Till.SendAsync(new CompleteSale(OrderTests.Sale(changed, Till.Pay(PaymentMethod.Cash, 1_287.60m))))).Total);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_hidden_dish_or_group_cannot_be_ordered(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Owner;
        await diner.Till.SendAsync(new SaveMenuGroup(diner.Bread with { IsActive = false }));
        await diner.Till.SendAsync(new SaveDish(diner.KarahiDish with { IsActive = false }));
        Assert.Contains("not on the menu at the moment", await diner.ReasonAsync(diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain))), StringComparison.Ordinal);
        Assert.Contains("not on the menu at the moment", await diner.ReasonAsync(diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Half))), StringComparison.Ordinal);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Each_kind_of_order_says_where_the_food_goes(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var order = diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain));
        var served = new Dictionary<string, string> { [OrderAttributes.Waiter] = $"{diner.Site.User}" };

        Assert.Equal("Please choose a table.", await diner.ReasonAsync(order with { Attributes = served }));
        Assert.Equal("This table does not exist any more.", await diner.ReasonAsync(diner.Order(new Table(Guid.NewGuid(), diner.Hall.AreaId, "9", 2, true), order.Lines[0])));
        var takeaway = order with { OrderId = Guid.NewGuid(), Channel = Channels.Takeaway, Attributes = served, Lines = [Diner.Line(diner.Naan, diner.Plain)] };
        await diner.Till.SendAsync(new PlaceOrder(takeaway));
        var phone = takeaway with { OrderId = Guid.NewGuid(), Channel = Channels.Phone };
        Assert.Equal("Please say who is calling.", await diner.ReasonAsync(phone));
        await diner.Till.SendAsync(new PlaceOrder(phone with { Fulfilment = new Fulfilment(FulfilmentMethod.Delivery, diner.Till.Customer, "Street 5", null) }));

        // Guests stay where they sit when their table is taken off the plan.
        await diner.Till.SendAsync(new PlaceOrder(order));
        diner.Site.Role = StaffRole.Manager;
        await diner.Till.SendAsync(new SaveTable(diner.One with { IsActive = false }));
        diner.Site.Role = StaffRole.Operator;
        Assert.Equal(2, await diner.Till.SendAsync(new ChangeOrder(order, 1)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_order_keeps_the_name_of_the_person_who_opened_it(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var order = diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain));
        var other = new Dictionary<string, string>(order.Attributes!) { [OrderAttributes.Waiter] = $"{diner.Site.Staff[StaffRole.Manager]}" };
        Assert.Contains("the person who opened it", await diner.ReasonAsync(order with { Attributes = other }), StringComparison.Ordinal);

        await diner.Till.SendAsync(new PlaceOrder(order));
        diner.Site.Role = StaffRole.Manager;
        Assert.Contains("the person who opened it", await diner.ReasonAsync(order with { Attributes = other }, 1), StringComparison.Ordinal);
        Assert.Equal(2, await diner.Till.SendAsync(new ChangeOrder(order, 1)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_sale_without_an_order_is_checked_against_the_menu_too(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var sale = new SaleDraft(Guid.NewGuid(), null, [Diner.Line(diner.Naan, diner.Plain, 5)], 0, [Till.Pay(PaymentMethod.Cash, 232)]);
        Assert.Equal("sale.refused-by-module", await diner.Till.RefusalAsync(new CompleteSale(sale with { Lines = [sale.Lines[0] with { VariantId = null }] })));
        Assert.Equal(232, (await diner.Till.SendAsync(new CompleteSale(sale))).Total);
    }
}
