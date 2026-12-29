using Engine.Contracts.Commands;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;

namespace Engine.Storage.Tests.Items;

public sealed class SoldOutTests(PostgresServer server)
{
    private static readonly Guid Half = Guid.NewGuid();
    private static readonly Guid Full = Guid.NewGuid();

    [Theory]
    [OnEachDatabase]
    public async Task What_is_sold_out_is_refused_by_name_until_somebody_brings_it_back(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var line = Till.Line(till.Large, 1);
        await till.SendAsync(new ChangeAvailability(till.Large.ItemId, null, Availability.SoldOut));

        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => till.SendAsync(Place(line with { VariantId = Half })));
        Assert.Equal(("order.sold-out", $"{line.Name} is sold out."), (refusal.Code, refusal.Message));
        await till.SendAsync(Place(Till.Line(till.Small, 1)));

        // Whoever holds it in their hand may still buy it.
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        till.Site.Time.Now += TimeSpan.FromDays(3);
        Assert.Equal([new SoldOutInfo(till.Large.ItemId, null, null)], await till.Site.AskAsync(new ListSoldOut()));

        await till.SendAsync(new ChangeAvailability(till.Large.ItemId, null, Availability.Available));
        Assert.Empty(await till.Site.AskAsync(new ListSoldOut()));
        await till.SendAsync(Place(line));
        Assert.Equal("item.unknown", await till.RefusalAsync(new ChangeAvailability(Guid.NewGuid(), null, Availability.SoldOut)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Sold_out_for_today_ends_with_the_business_day_and_not_at_midnight(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await till.SendAsync(new ChangeAvailability(till.Large.ItemId, null, Availability.SoldOut));
        await till.SendAsync(new ChangeAvailability(till.Large.ItemId, null, Availability.SoldOutToday));
        var end = Assert.Single(await till.Site.AskAsync(new ListSoldOut())).Until!.Value;
        Assert.Equal(TimeSpan.FromHours(5), end.ToOffset(TimeSpan.FromHours(5)).TimeOfDay);
        Assert.InRange(end - till.Site.Time.Now, TimeSpan.Zero, TimeSpan.FromDays(1));

        till.Site.Time.Now = end - TimeSpan.FromSeconds(1);
        Assert.Equal("order.sold-out", await till.RefusalAsync(Place(Till.Line(till.Large, 1))));
        till.Site.Time.Now = end;
        await till.SendAsync(Place(Till.Line(till.Large, 1)));
        Assert.Empty(await till.Site.AskAsync(new ListSoldOut()));
    }

    [Theory]
    [OnEachDatabase]
    public async Task One_variant_can_be_sold_out_while_the_others_are_not(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var line = Till.Line(till.Large, 1);
        await till.SendAsync(new ChangeAvailability(till.Large.ItemId, Half, Availability.SoldOut));
        Assert.Equal("order.sold-out", await till.RefusalAsync(Place(line with { VariantId = Half })));
        await till.SendAsync(Place(line with { VariantId = Full }));

        await till.SendAsync(new ChangeAvailability(till.Large.ItemId, Full, Availability.SoldOut));
        await till.SendAsync(new ChangeAvailability(till.Large.ItemId, Half, Availability.Available));
        await till.SendAsync(Place(line with { VariantId = Half }));
        Assert.Equal("order.sold-out", await till.RefusalAsync(Place(line with { VariantId = Full })));
    }

    [Theory]
    [OnEachDatabase]
    public async Task What_was_ordered_before_stays_and_only_more_of_it_is_refused(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var order = Place(Till.Line(till.Large, 2)).Order;
        await till.SendAsync(new PlaceOrder(order));
        await till.SendAsync(new ChangeAvailability(till.Large.ItemId, null, Availability.SoldOut));

        // Something else is added, and the line is divided in two.
        var changed = order with { Lines = [order.Lines[0] with { Quantity = 1 }, Till.Line(till.Large, 1), Till.Line(till.Small, 1)] };
        await till.SendAsync(new ChangeOrder(changed, 1));
        Assert.Equal("order.sold-out", await till.RefusalAsync(new ChangeOrder(changed with { Lines = [.. changed.Lines, Till.Line(till.Large, 1)] }, 2)));
        await till.SendAsync(new CompleteSale(OrderTests.Sale(changed, Till.Pay(PaymentMethod.Cash, 4_234))));
    }

    [Fact]
    public async Task The_cloud_knows_what_is_sold_out_after_the_normal_sending()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        await pair.Till.SendAsync(new ChangeAvailability(pair.Till.Large.ItemId, Half, Availability.SoldOutToday));
        await pair.SendAllAsync();
        Assert.Equal(Half, Assert.Single(await pair.AskCloudAsync(new ListSoldOut())).VariantId);
        await pair.CheckSameAsync("sold_out");

        await pair.Till.SendAsync(new ChangeAvailability(pair.Till.Large.ItemId, Half, Availability.Available));
        await pair.SendAllAsync();
        Assert.Empty(await pair.AskCloudAsync(new ListSoldOut()));
        await pair.CheckSameAsync("sold_out");
    }

    private static PlaceOrder Place(SaleLine line) => new(new OrderDraft(
        Guid.NewGuid(), "counter", [line], new Fulfilment(FulfilmentMethod.Immediate, null, null, null), []));
}
