using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Items;
using Engine.Storage.Tests.Sales;
using Modules.Clothing.Sample;

namespace Engine.Storage.Tests.Modules;

public sealed class SwitchingTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task A_module_that_is_switched_off_is_hidden_and_shows_its_old_data_when_it_is_on_again(DatabaseKind kind)
    {
        await using var till = await OpenAsync(kind, ClothingModule.ModuleName);
        var variant = new SaveVariant(Guid.NewGuid(), till.Large.ItemId, "M", "Blue", 1_800);
        await till.SendAsync(variant);
        Assert.Equal("sale.refused-by-module", await till.RefusalAsync(new CompleteSale(Sale(till))));

        await till.Site.SwitchAsync();
        Assert.Equal("module.off", await till.RefusalAsync(variant));
        Assert.Equal("module.off", await RefusalAsync(() => till.Site.AskAsync(new ListVariants(till.Large.ItemId))));
        Assert.Equal("report.unknown", await RefusalAsync(() => till.Site.AskAsync(Report(till))));
        var receipt = await SellAsync(till);
        Assert.Equal((0, "Item"), (receipt.Notes.Count, receipt.Labels["Item"]));

        await till.Site.SwitchAsync(ClothingModule.ModuleName);
        Assert.Equal("Blue", Assert.Single(await till.Site.AskAsync(new ListVariants(till.Large.ItemId))).Colour);
        Assert.Equal("sale.refused-by-module", await till.RefusalAsync(new CompleteSale(Sale(till))));
        Assert.NotNull(await till.Site.AskAsync(Report(till)));
    }

    [Fact]
    public async Task The_permission_of_a_module_belongs_to_its_lowest_role_and_those_above()
    {
        await using var till = await OpenAsync(DatabaseKind.Sqlite, ClothingModule.ModuleName);
        var variant = new SaveVariant(Guid.NewGuid(), till.Large.ItemId, "M", "Blue", 1_800);

        till.Site.Role = StaffRole.Operator;
        Assert.Equal("permission.missing", await till.RefusalAsync(variant));
        till.Site.Role = StaffRole.Manager;
        await till.SendAsync(variant);
        Assert.Equal(1, await till.Site.Raw.ReadAsync<long>("SELECT COUNT(*) FROM audit_entries WHERE action = 'clothing.save-variant'"));
    }

    [Fact]
    public async Task A_business_whose_module_is_not_in_the_program_is_refused()
    {
        await using var till = await OpenAsync(DatabaseKind.Sqlite, ClothingModule.ModuleName);
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => till.Site.SwitchAsync("pharmacies"));
        Assert.Equal("module.missing", refusal.Code);

        await till.Site.InstallAsync();
        Assert.Equal("module.missing", await till.RefusalAsync(new CompleteSale(Sale(till))));
    }

    [Theory]
    [InlineData(AttributeKind.Choice, "Summer", "summer")]
    [InlineData(AttributeKind.Number, "-1.5", "1,5")]
    [InlineData(AttributeKind.Date, "2026-12-28", "28.12.2026")]
    [InlineData(AttributeKind.YesNo, "true", "yes")]
    [InlineData(AttributeKind.Text, "", null)]
    public async Task Attributes_with_a_definition_are_checked_and_others_are_kept(AttributeKind attribute, string good, string? bad)
    {
        await using var till = await Till.OpenAsync(await TestSite.CreateAsync(DatabaseKind.Sqlite, server));
        await till.Site.InstallAsync(new FakeModule("fake", r => r.AddAttribute(new AttributeDefinition("known", attribute, ["Summer", "Winter"]))));
        await till.Site.SwitchAsync("fake");

        await till.SendAsync(new SaveItem(With("known", good)));
        if (bad is not null) Assert.Equal("attribute.value-invalid", await till.RefusalAsync(new SaveItem(With("known", bad))));
        await till.SendAsync(new SaveItem(With("unknown", "anything")));

        var saved = await till.ReadAsync(t => t.Items.FindAsync(till.Large.ItemId, CancellationToken.None));
        Assert.Equal("anything", saved!.Attributes["unknown"]);

        Item With(string name, string value) => till.Large with { Attributes = new Dictionary<string, string> { [name] = value } };
    }

    private static SaleDraft Sale(Till till) => till.Example(Till.Pay(PaymentMethod.Cash, 2_204));

    private static RunReport Report(Till till) => new("clothing.sales-by-size", [till.Site.Site], Today, Today);

    private static async Task<Receipt> SellAsync(Till till)
    {
        var sale = Sale(till);
        await till.SendAsync(new CompleteSale(sale));
        return await till.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper));
    }

    private static async Task<string> RefusalAsync(Func<Task> ask) => (await Assert.ThrowsAsync<CommandRefusedException>(ask)).Code;

    private async Task<Till> OpenAsync(DatabaseKind kind, params string[] modules)
    {
        var site = await TestSite.CreateAsync(kind, server);
        await site.InstallAsync(new ClothingModule());
        return await Till.OpenAsync(site, modules);
    }
}
