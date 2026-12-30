using Engine.Contracts.Modules;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Runtime.Items;
using Engine.Storage.Tests.Returns;
using Engine.Storage.Tests.Sales;
using Modules.Clothing.Sample;

namespace Engine.Storage.Tests.Modules;

public sealed class ClothingTests(PostgresServer server) : ModuleRules(server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);
    private readonly PostgresServer _server = server;

    [Theory]
    [OnEachDatabase]
    public async Task Clothes_are_sold_returned_and_reported_by_size(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, _server);
        await site.InstallAsync(CreateModule());
        var till = await Till.OpenAsync(site, ClothingModule.ModuleName);
        var kurta = till.Large with { Attributes = new Dictionary<string, string> { ["season"] = "Winter" } };
        await till.SendAsync(new SaveItem(kurta));
        var medium = await till.SendAsync(new SaveVariant(Guid.NewGuid(), kurta.ItemId, "M", "Blue", 1_800));
        var large = await till.SendAsync(new SaveVariant(Guid.NewGuid(), kurta.ItemId, "L", "Blue", 1_800));

        // 3 medium and 1 large for 1,800 each, with 16% tax.
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 8_352)) with
        {
            Lines = [Till.Line(kurta, 3) with { VariantId = medium }, Till.Line(kurta, 1) with { VariantId = large }],
            BillDiscount = 0,
        };
        await till.SendAsync(new CompleteSale(sale));
        await till.SendAsync(new ReturnGoods(
            ReturnTests.Draft(sale, [new(sale.Lines[0].LineId, 1, true)], Till.Pay(PaymentMethod.Cash, 2_088))));

        var report = await till.Site.AskAsync(new RunReport("clothing.sales-by-size", [site.Site], Today, Today));
        Assert.Equal(["L 1 1800", "M 2 3600"], report.Rows.Select(r => FormattableString.Invariant($"{r[0]} {r[1]:0.##} {r[2]:0.##}")));
        Assert.Equal([1m, 2m], (await site.AskAsync(new ListVariants(kurta.ItemId))).Select(v => v.Sold));

        var receipt = await till.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper));
        Assert.Equal(("Exchange", "Article"), (Assert.Single(receipt.Notes).Label, receipt.Labels["Item"]));
        Assert.Equal("attribute.value-invalid", await till.RefusalAsync(
            new SaveItem(kurta with { Attributes = new Dictionary<string, string> { ["season"] = "Monsoon" } })));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_change_by_a_module_reaches_other_screens_and_the_cloud_as_an_event(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, _server);
        await site.InstallAsync(CreateModule());
        var till = await Till.OpenAsync(site, ClothingModule.ModuleName);
        await till.SendAsync(new SaveVariant(Guid.NewGuid(), till.Large.ItemId, "M", "Blue", 1_800));

        var saved = (await site.EventsAsync())[^1];
        Assert.Equal("clothing.save-variant", saved.Type);
        Assert.Contains("\"size\":\"M\"", saved.PayloadJson, StringComparison.Ordinal);
    }

    protected override IModule CreateModule() => new ClothingModule();
}
