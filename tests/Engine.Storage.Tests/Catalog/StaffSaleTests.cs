using Engine.Contracts.Catalog;
using Engine.Contracts.Commands;
using Engine.Runtime.Catalog;
using Engine.Storage.Tests.Sales;
using Modules.Clothing.Sample;

namespace Engine.Storage.Tests.Catalog;

public sealed class StaffSaleTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task Staff_see_the_items_that_a_business_offers_in_versions_and_all_others_as_they_are(DatabaseKind kind)
    {
        await using var till = await OpenAsync(kind);
        var medium = await till.SendAsync(new SaveVariant(Guid.NewGuid(), till.Large.ItemId, "M", "Blue", 1_950.50m));
        var entries = (await till.Site.AskAsync(new ReadCatalog())).Entries;
        Assert.Equal([new CatalogVariant(medium, "M, Blue", 1_950.50m)], entries.Single(e => e.ItemId == till.Large.ItemId).Variants);
        Assert.Equal([new CatalogVariant(null, null, till.Small.Price.Amount)], entries.Single(e => e.ItemId == till.Small.ItemId).Variants);
    }

    [Theory]
    [OnEachDatabase]
    public async Task What_staff_choose_becomes_lines_of_a_sale_with_the_ids_they_gave(DatabaseKind kind)
    {
        await using var till = await OpenAsync(kind);
        var medium = await till.SendAsync(new SaveVariant(Guid.NewGuid(), till.Large.ItemId, "M", "Blue", 1_950));
        LineChoice shirt = new(Guid.NewGuid(), new CatalogChoice(till.Large.ItemId, medium, [], 2, null, 1_950));
        LineChoice cloth = new(Guid.NewGuid(), new CatalogChoice(till.Small.ItemId, null, [], 120.5m, null, till.Small.Price.Amount));
        var lines = await till.Site.AskAsync(new PrepareLines([shirt, cloth]));
        Assert.Equal([shirt.LineId, cloth.LineId], lines.Select(l => l.LineId));
        Assert.Equal(($"{till.Large.Name}, M, Blue", medium, 2m, 1_950m), (lines[0].Name, lines[0].VariantId!.Value, lines[0].Quantity, lines[0].UnitPrice));

        // Someone at the counter sells by the metre, and more than a guest could order.
        Assert.Equal(120.5m, lines[1].Quantity);
    }

    [Fact]
    public async Task Another_price_or_nothing_of_an_item_makes_no_line()
    {
        await using var till = await OpenAsync(DatabaseKind.Sqlite);
        var choice = new CatalogChoice(till.Small.ItemId, null, [], 1, null, till.Small.Price.Amount);
        Assert.Equal("choice.price-changed", await RefusalAsync(till, choice with { Price = 1 }));
        Assert.Equal("choice.quantity-invalid", await RefusalAsync(till, choice with { Quantity = 0 }));
        Assert.Equal("choice.quantity-invalid", await RefusalAsync(till, choice with { Quantity = -1 }));
        Assert.Equal("choice.not-offered", await RefusalAsync(till, choice with { VariantId = Guid.NewGuid() }));
    }

    private static async Task<string> RefusalAsync(Till till, CatalogChoice choice) =>
        (await Assert.ThrowsAsync<CommandRefusedException>(() => till.Site.AskAsync(new PrepareLines([new(Guid.NewGuid(), choice)])))).Code;

    private async Task<Till> OpenAsync(DatabaseKind kind)
    {
        var site = await TestSite.CreateAsync(kind, server);
        await site.InstallAsync(new ClothingModule());
        return await Till.OpenAsync(site, ClothingModule.ModuleName);
    }
}
