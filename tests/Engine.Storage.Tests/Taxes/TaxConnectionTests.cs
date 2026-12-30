using Engine.Contracts.Cash;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Contracts.Tax;
using Engine.Core.Taxes;
using Engine.Runtime.Settings;
using Engine.Runtime.Taxes;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Taxes;

/// <summary>Whoever looks after the computer enters the numbers of the tax authority, and an owner begins with real sales.</summary>
public sealed class TaxConnectionTests(PostgresServer server)
{
    private static readonly Dictionary<string, string> Numbers = new() { ["1"] = "100001" };
    private static readonly Dictionary<string, string> RealNumbers = new() { ["1"] = "700001" };
    private static readonly Dictionary<string, string> Codes = new() { ["standard"] = "98010000" };

    [Theory]
    [OnEachDatabase]
    public async Task The_next_sale_waits_for_the_tax_authority_once_its_numbers_and_codes_are_entered(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var before = await TaxedTill.SellAsync(till);
        Assert.Equal(TaxStatus.NotRequired, (await TaxedTill.ResultAsync(till, before.SaleId)).Status);
        var empty = await till.Site.AskAsync(new ReadTaxConnection());
        Assert.True(empty is { Authority: "SAMPLE", IsSupported: true, IsTest: true, AreRatesConfirmed: false });
        Assert.Equal([new TaxStation("1", "Till 1", null)], empty.Stations.Select(s => s with { Name = "Till 1" }));
        Assert.Equal([new TaxCategoryCode("standard", 2, null)], empty.Categories);

        await till.SendAsync(new SaveTaxConnection(new Dictionary<string, string> { ["1"] = " 100001 ", ["2"] = " " }, Codes));

        var after = await TaxedTill.SellAsync(till);
        Assert.Equal(TaxStatus.Pending, (await TaxedTill.ResultAsync(till, after.SaleId)).Status);
        var entered = await till.Site.AskAsync(new ReadTaxConnection());
        Assert.Equal("100001", Assert.Single(entered.Stations).Registration);
        Assert.Equal("98010000", Assert.Single(entered.Categories).Classification);
        Assert.Equal(1, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM audit_entries WHERE action = 'tax.connection-saved'"));
    }

    [Theory]
    [InlineData("12a", "98010000", "tax.registration-invalid")]
    [InlineData("100001", "9801", "tax.classification-invalid")]
    public async Task A_number_or_code_that_the_authority_cannot_have_is_refused(string number, string code, string refusal)
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var wrong = new SaveTaxConnection(new Dictionary<string, string> { ["1"] = number }, new Dictionary<string, string> { ["standard"] = code });
        Assert.Equal(refusal, await till.RefusalAsync(wrong));
        Assert.Null(Assert.Single((await till.Site.AskAsync(new ReadTaxConnection())).Stations).Registration);
    }

    [Fact]
    public async Task Two_stations_cannot_have_the_same_number()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        Assert.Equal(
            "tax.registration-repeated",
            await till.RefusalAsync(new SaveTaxConnection(new Dictionary<string, string> { ["1"] = "100001", ["2"] = "100001" }, Codes)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_owner_goes_live_with_other_numbers_than_those_for_testing(DatabaseKind kind)
    {
        await using var till = await ReadyAsync(kind);
        var test = await TaxedTill.SellAsync(till);
        await till.SendAsync(new StartTaxRequest(test.SaleId, "100001", "{}"));
        await CloseAsync(till);

        Assert.Equal("settings.tax-registration-used", await till.RefusalAsync(new GoLive(Numbers)));
        Assert.Null(till.Site.Live.Connection);
        Assert.True(await till.SendAsync(new GoLive(new Dictionary<string, string> { ["1"] = " 700001 ", ["2"] = " " })));

        var real = till.Site.Live.Connection!;
        Assert.Equal((OperatingMode.Live, "700001"), (real.Mode, Assert.Single(real.Registrations).Value));
        Assert.Equal(Codes, real.Classifications);

        // The test records themselves stay what they are, and only say who went live.
        Assert.True((await till.Site.AskAsync(new ReadTaxConnection())).IsTest);
        Assert.Equal(1, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM audit_entries WHERE action = 'tax.went-live'"));
    }

    [Fact]
    public async Task A_site_that_is_live_does_not_go_live_again()
    {
        await using var till = await ReadyAsync(DatabaseKind.Sqlite);
        await BecomeLiveAsync(till);
        Assert.Equal("tax.live-already", await till.RefusalAsync(new GoLive(RealNumbers)));
        Assert.False((await till.DocumentAsync((await TaxedTill.SellAsync(till)).SaleId))!.IsTestMode);
    }

    [Fact]
    public async Task Nobody_goes_live_before_the_rates_are_confirmed_and_everything_is_entered()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        Assert.Equal("tax.connection-incomplete", await till.RefusalAsync(new GoLive(RealNumbers)));
        await till.SendAsync(new SaveTaxConnection(Numbers, new Dictionary<string, string>()));
        Assert.Equal("tax.connection-incomplete", await till.RefusalAsync(new GoLive(RealNumbers)));
        await till.SendAsync(new SaveTaxConnection(Numbers, Codes));
        Assert.Equal("tax.connection-incomplete", await till.RefusalAsync(new GoLive(new Dictionary<string, string>())));
        Assert.Equal("tax.rate-unconfirmed", await till.RefusalAsync(new GoLive(RealNumbers)));

        await ConfirmRatesAsync(till);
        await till.SendAsync(new GoLive(RealNumbers));
    }

    [Fact]
    public async Task Nobody_goes_live_while_something_that_began_as_a_test_is_still_open()
    {
        await using var till = await ReadyAsync(DatabaseKind.Sqlite);
        var order = OrderTests.Draft(till);
        await till.SendAsync(new PlaceOrder(order));
        Assert.Equal("tax.live-open-orders", await till.RefusalAsync(new GoLive(RealNumbers)));

        var invoice = OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 2_088));
        await till.SendAsync(new IssueInvoice(invoice));
        Assert.Equal("tax.live-open-orders", await till.RefusalAsync(new GoLive(RealNumbers)));

        await till.SendAsync(new ReceiveInvoicePayment(invoice.SaleId, [Till.Pay(PaymentMethod.Cash, 2_088)], Guid.NewGuid()));
        Assert.Equal("tax.live-day-open", await till.RefusalAsync(new GoLive(RealNumbers)));

        await CloseAsync(till);
        await till.SendAsync(new GoLive(RealNumbers));
    }

    [Fact]
    public async Task A_technician_enters_test_numbers_but_only_an_owner_goes_live_or_changes_real_ones()
    {
        await using var till = await ReadyAsync(DatabaseKind.Sqlite);
        await till.SendAsync(new SaveStaffMember(till.Site.Staff[StaffRole.Technician], "Bilal", StaffRole.Technician));
        till.Site.Role = StaffRole.Technician;
        await till.SendAsync(new SaveTaxConnection(new Dictionary<string, string> { ["1"] = "100009" }, Codes));
        Assert.Equal("permission.missing", await till.RefusalAsync(new GoLive(RealNumbers)));

        till.Site.Role = StaffRole.Owner;
        await BecomeLiveAsync(till);
        var changed = new SaveTaxConnection(new Dictionary<string, string> { ["1"] = "700002" }, Codes);
        foreach (var role in new[] { StaffRole.Technician, StaffRole.Manager })
        {
            till.Site.Role = role;
            Assert.Equal("permission.missing", await till.RefusalAsync(changed));
        }

        till.Site.Role = StaffRole.Owner;
        await till.SendAsync(changed);
        Assert.Equal("700002", Assert.Single((await till.Site.AskAsync(new ReadTaxConnection())).Stations).Registration);
    }

    [Fact]
    public async Task Other_changes_of_the_settings_keep_the_connection_and_cannot_replace_it()
    {
        await using var till = await ReadyAsync(DatabaseKind.Sqlite);
        await till.SendAsync(new SaveStaffMember(Guid.NewGuid(), "Nadia", StaffRole.Operator));
        Assert.Equal("100001", Assert.Single((await till.Site.AskAsync(new ReadTaxConnection())).Stations).Registration);

        var settings = (await till.ReadAsync(t => t.Settings.FindLatestAsync(CancellationToken.None)))!;
        await till.SendAsync(new ApplySettings(settings));
        Assert.Equal("settings.tax-connection-separate", await till.RefusalAsync(new ApplySettings(settings with { Submission = null })));
        Assert.Equal("settings.tax-connection-separate", await till.RefusalAsync(new ApplySettings(TaxedTill.Live(till, null))));
    }

    /// <summary>Stands for the real database that the program of a site makes.</summary>
    private static async Task BecomeLiveAsync(Till till)
    {
        await using var transaction = await till.Site.Database.BeginAsync(till.Site.Business, till.Site.Site, CancellationToken.None);
        await transaction.Tax.AddConnectionAsync(new TaxSubmission(OperatingMode.Live, RealNumbers, Codes), till.Site.User, CancellationToken.None);
        await transaction.CommitAsync();
    }

    /// <summary>A site that tries things out and could go live.</summary>
    private async Task<Till> ReadyAsync(DatabaseKind kind)
    {
        var till = await Till.OpenAsync(kind, server);
        await ConfirmRatesAsync(till);
        await till.SendAsync(new SaveTaxConnection(Numbers, Codes));
        return till;
    }

    private static Task<int> ConfirmRatesAsync(Till till) => till.SendAsync(new ChangeTaxRates(
        new DateOnly(2026, 12, 28), [new NewTaxRate("standard", "Cash", 16), new NewTaxRate("standard", "Digital", 8)], IsConfirmed: true));

    private static async Task CloseAsync(Till till)
    {
        var open = await till.Site.AskAsync(new ReadOpenDay());
        await till.SendAsync(new CloseDay(open.BusinessDate, [.. open.Holders.Select(h => new CashCount(h.HolderId, 2_000))]));
    }
}
