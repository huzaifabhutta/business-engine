using Engine.Contracts.Cash;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Contracts.Tax;
using Engine.Core.Taxes;
using Engine.Runtime.Settings;
using Engine.Storage.Schema;
using Engine.Storage.Sync;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant;
using Modules.SelfOrdering;

namespace Engine.Storage.Tests.Sync;

public sealed class SettingsCopyTests(PostgresServer server)
{
    private static readonly TaxSubmission Real = Sample.Submission with { Mode = OperatingMode.Live, Registrations = new Dictionary<string, string> { ["1"] = "900001" } };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_table_is_copied_or_has_a_written_reason_to_stay_empty()
    {
        await using var till = await OpenAsync();
        var database = (SqliteDatabase)till.Site.Database;
        var all = (await till.Site.Raw.ReadAsync<string>("SELECT group_concat(name) FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'")).Split(',');
        string[] ofModules = [.. till.Site.Modules.Structures.SelectMany(ModuleTableRules.TablesOf)];
        Assert.Equal(all.Except(ofModules).Order(), SettingsCopy.Copied.Concat(SettingsCopy.Left.Keys).Order());

        // Whoever adds a table to a module decides here whether a business has to keep it when it begins to sell.
        Assert.Equal(["restaurant_invoiced", "restaurant_paid", "restaurant_paid_tables", "restaurant_sent", "restaurant_tickets"], ofModules.Except(database.SettingsTables).Order());
    }

    [Fact]
    public async Task All_settings_arrive_and_nothing_that_was_sold()
    {
        await using var till = await OpenAsync();
        await MixedWork.DineAsync(till);
        await MixedWork.InvoiceAsync(till);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_000), Till.Pay(PaymentMethod.CustomerCredit, 204))));
        await using var copy = await CopyAsync(till);

        foreach (var table in SettingsCopy.Copied.Concat(((SqliteDatabase)copy.Database).SettingsTables).Distinct().Except(["site_settings"]))
            Assert.Equal((table, await ContentAsync(till.Site, table)), (table, await ContentAsync(copy, table)));
        foreach (var table in new[] { "devices", "staff_pins", "items", "item_descriptions", "contacts", "restaurant_tables", "restaurant_dishes", "restaurant_room_parts", "restaurant_costs" })
            Assert.True(await CountAsync(copy, table) > 0, table);

        // Something was there to be left behind.
        foreach (var table in new[] { "documents", "orders", "cash_entries", "customer_entries", "counters", "events", "restaurant_tickets", "restaurant_paid" })
            Assert.True(await CountAsync(till.Site, table) > 0, table);
        string[] left = [.. SettingsCopy.Left.Keys.Except(["tax_connections", "structure_steps"]), "restaurant_invoiced", "restaurant_paid", "restaurant_paid_tables", "restaurant_sent", "restaurant_tickets"];
        foreach (var table in left) Assert.Equal((table, 0), (table, await CountAsync(copy, table)));
    }

    [Fact]
    public async Task A_test_database_beside_a_real_one_has_no_numbers_and_sells_without_waiting_for_any()
    {
        await using var till = await OpenAsync();
        await till.SendAsync(new SaveReceiptDesign(null, "Thank you"));
        await using var real = await CopyAsync(till);
        await using var copy = await CreateEmptyAsync(till);
        await FillAsync(real, copy, TaxSubmission.ForTestsAlone);
        var settings = await SettingsAsync(copy);
        Assert.Equal("Thank you", settings.Receipt!.ClosingLine);
        Assert.Equal((OperatingMode.Test, null), (settings.Mode, settings.Submission));
        Assert.Equal(0, await copy.Raw.ReadAsync<int>("SELECT COUNT(*) FROM tax_connections WHERE submission_json LIKE '%00001%'"));
        var draft = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await copy.SendAsync(new CompleteSale(draft));
        Assert.Equal(TaxStatus.NotRequired, (await copy.AskAsync(new ReadTaxResult(draft.SaleId))).Status);

        // The name of the business can still be changed for practising.
        await copy.SendAsync(new ApplySettings(settings with { SiteName = "Canal Road" }));
        Assert.Equal("900001", (await SettingsAsync(real)).Submission!.Registrations["1"]);
    }

    [Fact]
    public async Task The_new_database_has_its_own_mode_and_sells_from_the_first_number()
    {
        await using var till = await OpenAsync();
        await till.SendAsync(new ApplySettings((await SettingsAsync(till.Site)) with { SiteName = "Canal Road" }));
        await till.SendAsync(new ChangeTaxRates((await till.Site.AskAsync(new ReadOpenDay())).BusinessDate, [new("standard", "Cash", 16), new("standard", "Digital", 8)], IsConfirmed: true));
        var practised = await till.DocumentAsync(await SiteOutboxTests.SellAsync(till));
        await using var copy = await CopyAsync(till);

        var settings = await SettingsAsync(copy);
        Assert.Equal((OperatingMode.Live, "900001", "Canal Road"), (settings.Mode, settings.Submission!.Registrations["1"], settings.SiteName));
        Assert.Equal(1, await CountAsync(copy, "site_settings"));
        Assert.Equal(OperatingMode.Test, (await SettingsAsync(till.Site)).Mode);
        Assert.Equal(0, await copy.Raw.ReadAsync<int>("SELECT COUNT(*) FROM tax_connections WHERE submission_json LIKE '%100001%'"));

        var draft = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await copy.SendAsync(new CompleteSale(draft));
        await using var reading = await copy.Database.BeginReadAsync(copy.Business, copy.Site, Cancel);
        var first = (await reading.Documents.FindAsync(draft.SaleId, Cancel))!;
        Assert.Equal(practised!.InvoiceNumber, first.InvoiceNumber);
        Assert.Equal(0, (await reading.Customers.BalanceAsync(till.Customer, Cancel)).Amount);
        Assert.Equal(1, await CountAsync(till.Site, "documents"));
    }

    [Fact]
    public async Task Staff_sign_in_with_the_same_pin_on_the_same_device()
    {
        await using var till = await OpenAsync();
        await using var copy = await CopyAsync(till);
        Assert.Equal(SignInStatus.SignedIn, (await copy.SendAsync(new SignIn(TestSite.OwnerPin))).Status);
        Assert.Equal(0, await CountAsync(till.Site, "sign_ins"));
    }

    [Fact]
    public async Task A_database_that_belongs_to_a_site_is_never_filled_again()
    {
        await using var till = await OpenAsync();
        await using var copy = await CopyAsync(till);
        await SiteOutboxTests.SellAsync(till);
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => FillAsync(till, copy));
        Assert.Contains("already belongs to a site", refused.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<InvalidOperationException>(() => FillAsync(copy, till.Site));
    }

    [Fact]
    public async Task If_one_table_fails_the_new_database_stays_empty()
    {
        await using var till = await OpenAsync();
        await using var copy = await CreateEmptyAsync(till);
        await copy.Raw.ExecuteAsync("CREATE TRIGGER broken BEFORE INSERT ON contacts BEGIN SELECT RAISE(ABORT, 'The disk is full'); END");
        await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => FillAsync(till, copy));
        foreach (var table in new[] { "site_settings", "devices", "staff_pins", "items", "tax_connections" }) Assert.Equal((table, 0), (table, await CountAsync(copy, table)));
        await copy.Raw.ExecuteAsync("DROP TRIGGER broken");
        await FillAsync(till, copy);
        Assert.Equal(OperatingMode.Live, (await SettingsAsync(copy)).Mode);
    }

    private static Task FillAsync(Till till, TestSite copy) => FillAsync(till.Site, copy);

    private static Task FillAsync(TestSite from, TestSite to, TaxSubmission? connection = null) => SettingsCopy.CopyAsync((SqliteDatabase)from.Database, (SqliteDatabase)to.Database, connection ?? Real, from.User, from.Time.Now, Cancel);

    private static async Task<TestSite> CopyAsync(Till till)
    {
        var copy = await CreateEmptyAsync(till);
        await FillAsync(till, copy);
        return copy;
    }

    private static async Task<TestSite> CreateEmptyAsync(Till till)
    {
        var copy = TestSite.On(RawDatabase.CreateEmpty());
        await copy.InstallAsync(new RestaurantModule(), new SelfOrderingModule());
        copy.ActAs(till.Site);
        return copy;
    }

    private static async Task<SiteSettings> SettingsAsync(TestSite site)
    {
        await using var reading = await site.Database.BeginReadAsync(site.Business, site.Site, Cancel);
        return (await reading.Settings.FindLatestAsync(Cancel))!;
    }

    private static Task<int> CountAsync(TestSite site, string table) => site.Raw.ReadAsync<int>($"SELECT COUNT(*) FROM {table}");

    private static async Task<string> ContentAsync(TestSite site, string table)
    {
        var columns = (await site.Raw.ReadAsync<string>($"SELECT group_concat(name) FROM pragma_table_info('{table}')")).Split(',');
        return await site.Raw.ReadAsync<string>(
            $"SELECT COALESCE(group_concat(row, char(10)), '') FROM (SELECT json_array({string.Join(", ", columns.Select(c => $"typeof({c}), {c}"))}) AS row FROM {table} ORDER BY 1)");
    }

    private async Task<Till> OpenAsync()
    {
        var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server, [new RestaurantModule(), new SelfOrderingModule()]);
        site.Submission = Sample.Submission;
        return await Till.OpenAsync(site, "restaurant");
    }
}
