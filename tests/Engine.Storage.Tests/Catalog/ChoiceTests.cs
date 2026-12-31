using Engine.Contracts.Catalog;
using Engine.Contracts.Commands;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Runtime.Items;
using Engine.Runtime.Requests;
using Engine.Storage.Sync;
using Engine.Storage.Tests.Modules.Restaurant;
using Engine.Storage.Tests.Requests;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Orders;

namespace Engine.Storage.Tests.Catalog;

public sealed class ChoiceTests(PostgresServer server) : IAsyncLifetime
{
    private RequestCloud _cloud = null!;
    private Diner _diner = null!;

    public async ValueTask InitializeAsync()
    {
        _cloud = await RequestCloud.OpenAsync(server);
        _diner = await Diner.FillAsync(_cloud.Till);
        await _cloud.Pair.SendAllAsync();
    }

    public ValueTask DisposeAsync() => _cloud.DisposeAsync();

    [Fact]
    public async Task Choices_become_the_same_lines_as_the_staff_would_make()
    {
        await _cloud.SendAsync(Request(
            Karahi(1_920, _diner.Spicy, _diner.Butter) with { Quantity = 2, Note = "  کم نمک " }, Naan with { Quantity = 6, Note = "  " }));
        var request = Assert.Single(await _cloud.ReadForSiteAsync());
        Assert.Equal("phone-1", Assert.Single(RequestList.Create([request], [], []).Requests).Sender);
        var order = request.Content;
        Assert.Equal((Channels.DineIn, $"{_diner.One.TableId}"), (order.Channel, order.Attributes![OrderAttributes.Table]));
        Assert.Empty(order.Advances);
        Assert.Equal(2, order.Lines.Select(l => l.LineId).Distinct().Count());

        // The extras are in the order of the menu, in which the staff see them too.
        Assert.Equal(
            Diner.Line(_diner.Karahi, _diner.Full, 2, _diner.Butter, _diner.Spicy) with { LineId = order.Lines[0].LineId, Name = "Chicken Karahi, Full, Butter, Very spicy", Attributes = null },
            order.Lines[0] with { Attributes = null });
        Assert.Equal(
            new Dictionary<string, string> { [LineAttributes.Extras] = $"{_diner.Butter.ExtraId},{_diner.Spicy.ExtraId}", [LineAttributes.Note] = "کم نمک" }, order.Lines[0].Attributes);
        Assert.Equal(("Naan", 6m, 40m, null), (order.Lines[1].Name, order.Lines[1].Quantity, order.Lines[1].UnitPrice, order.Lines[1].Attributes));
    }

    [Fact]
    public async Task Another_price_than_the_one_of_now_is_refused_and_the_message_names_the_new_one()
    {
        Assert.Equal("choice.price-changed", await RefusalAsync(Naan with { Price = 1 }));
        Assert.Equal("choice.price-changed", await RefusalAsync(Karahi(1_800, _diner.Butter)));
        Assert.Equal("choice.price-changed", await RefusalAsync(Naan with { Price = -40 }));

        await SendAsOwnerAsync(new SaveDish(_diner.NaanDish with { Sizes = [_diner.Plain with { Price = 45.50m }] }));
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => _cloud.SendAsync(Request(Naan)));
        Assert.Equal(("choice.price-changed", "The price of Naan is now Rs 45.5."), (refusal.Code, refusal.Message));
        await _cloud.SendAsync(Request(Naan with { Price = 45.5m }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(0.5)]
    [InlineData(101)]
    [InlineData(1e15)]
    public async Task A_quantity_that_nobody_can_order_is_refused(double quantity) =>
        Assert.Equal("choice.quantity-invalid", await RefusalAsync(Naan with { Quantity = (decimal)quantity }));

    [Fact]
    public async Task What_is_not_offered_is_refused()
    {
        Assert.Equal("choice.not-offered", await RefusalAsync(Naan with { ItemId = Guid.NewGuid() }));
        Assert.Equal("choice.not-offered", await RefusalAsync(Naan with { VariantId = _diner.Half.SizeId }));
        Assert.Equal("choice.not-offered", await RefusalAsync(Naan with { VariantId = null }));
        Assert.Equal("choice.not-offered", await RefusalAsync(Naan with { OptionIds = [_diner.Butter.ExtraId], Price = 160 }));
        Assert.Equal("choice.not-offered", await RefusalAsync(Karahi(2_040, _diner.Butter, _diner.Butter)));

        // An item that is sold, but is not on the menu.
        Assert.Equal("choice.not-offered", await RefusalAsync(new CatalogChoice(_cloud.Till.Large.ItemId, null, [], 1, null, _cloud.Till.Large.Price.Amount)));
        await SendAsOwnerAsync(new SaveItem(_diner.Naan with { IsActive = false }));
        Assert.Equal("choice.not-offered", await RefusalAsync(Naan));
    }

    [Fact]
    public async Task Too_much_or_nothing_at_all_is_refused_and_so_is_what_is_sold_out()
    {
        Assert.Equal("order.empty", await RefusalAsync());
        Assert.Equal("choice.too-many", await RefusalAsync([.. Enumerable.Repeat(Naan, 51)]));
        Assert.Equal("choice.note-long", await RefusalAsync(Naan with { Note = new string('ن', 201) }));
        await _cloud.SendAsync(Request([.. Enumerable.Repeat(Naan with { Note = new string('ن', 200) }, 50)]));

        await _cloud.Till.SendAsync(new ChangeAvailability(_diner.Naan.ItemId, null, Availability.SoldOut));
        await _cloud.Pair.SendAllAsync();
        Assert.Equal("order.sold-out", await RefusalAsync(Naan));
    }

    [Fact]
    public async Task A_business_without_a_menu_gets_its_items_with_the_note_and_without_options()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Postgres, server);
        var (site, database) = (till.Site, (PostgresDatabase)till.Site.Database);
        var sender = new SyncIdentity(site.Business, site.Site, Guid.NewGuid(), SyncPair.Key);
        await new CloudInbox(database, site.Modules.Structures, site.Time).AllowAsync(site.Business, site.Site, SyncPair.Key, TestContext.Current.CancellationToken);
        var waiting = new CloudRequests(database, site.Time);
        await waiting.ReadAsync(sender, TestContext.Current.CancellationToken);
        site.Use(new RequestChoicesHandler(new SystemIdSource(site.Time)));

        var choice = new CatalogChoice(till.Large.ItemId, null, [], 2, "Gift", till.Large.Price.Amount);
        var request = new RequestChoices(Guid.NewGuid(), "web", new Fulfilment(FulfilmentMethod.Pickup, null, null, null), null, [choice]);
        Assert.Equal("choice.not-offered", await till.RefusalAsync(request with { Choices = [choice with { OptionIds = [Guid.NewGuid()] }] }));
        await site.SendAsync(request);
        var line = Assert.Single(Assert.Single(await waiting.ReadAsync(sender, TestContext.Current.CancellationToken)).Content.Lines);
        Assert.Equal((till.Large.Name, 2m, till.Large.Price.Amount, till.Large.TaxCategory), (line.Name, line.Quantity, line.UnitPrice, line.TaxCategory));
        Assert.Equal(new Dictionary<string, string> { ["note"] = "Gift" }, line.Attributes);
    }

    private CatalogChoice Naan => new(_diner.Naan.ItemId, _diner.Plain.SizeId, [], 1, null, 40);

    private CatalogChoice Karahi(decimal price, params Extra[] extras) => new(_diner.Karahi.ItemId, _diner.Full.SizeId, [.. extras.Select(e => e.ExtraId)], 1, null, price);

    private RequestChoices Request(params CatalogChoice[] choices) => new(
        Guid.NewGuid(), Channels.DineIn, new Fulfilment(FulfilmentMethod.Immediate, null, null, null),
        new Dictionary<string, string> { [OrderAttributes.Table] = $"{_diner.One.TableId}" }, choices)
    { Sender = "phone-1" };

    private Task<string> RefusalAsync(params CatalogChoice[] choices) => _cloud.RefusalAsync(Request(choices));

    private async Task SendAsOwnerAsync<TResult>(ICommand<TResult> command)
    {
        _cloud.Till.Site.Role = StaffRole.Owner;
        await _cloud.Till.SendAsync(command);
        await _cloud.Pair.SendAllAsync();
    }
}
