using Engine.Contracts.Commands;
using Engine.Contracts.Receipts;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Core.Taxes;
using Engine.Runtime.Settings;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Settings;

public sealed class SiteProfileTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);
    private static readonly SaveSiteProfile Corrected = new(" Karachi Grill ", "Gulberg", "12 Main Boulevard, Lahore", " 1234567-8 ", "ur", 15);

    [Theory]
    [OnEachDatabase]
    public async Task An_owner_corrects_the_profile_and_everything_else_stays(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.SetUpAsync();
        var before = await site.AskAsync(new ReadSiteProfile());
        Assert.Equal(("Sample Business", "LHR", null, true, Today), (before.BusinessName, before.SiteCode, before.TaxRegistration, before.IsTest, before.Today));

        Assert.Equal(2, await site.SendAsync(Corrected));

        var after = await site.AskAsync(new ReadSiteProfile());
        Assert.Equal(before.TaxRates, after.TaxRates);
        Assert.Equal(
            before with
            {
                BusinessName = "Karachi Grill",
                SiteName = "Gulberg",
                Address = "12 Main Boulevard, Lahore",
                TaxRegistration = "1234567-8",
                Language = "ur",
                OperatorDiscountPercent = 15,
                TaxRates = after.TaxRates,
            },
            after);
        Assert.Equal(1, await site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM audit_entries WHERE action = 'settings.profile-saved'"));

        await site.SendAsync(Corrected with { TaxRegistration = "  " });
        Assert.Null((await site.AskAsync(new ReadSiteProfile())).TaxRegistration);
    }

    [Fact]
    public async Task A_new_receipt_shows_the_corrected_name_and_an_old_one_keeps_what_it_said()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var old = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(old));
        await till.SendAsync(Corrected);
        var next = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(next));

        Assert.Equal("Sample Business", (await till.SendAsync(new IssueReceipt(old.SaleId, ReceiptMedium.Paper))).Header.BusinessName);
        Assert.Equal("Karachi Grill", (await till.SendAsync(new IssueReceipt(next.SaleId, ReceiptMedium.Paper))).Header.BusinessName);
    }

    [Fact]
    public async Task A_new_rate_counts_from_its_first_day_and_older_bills_and_their_returns_keep_theirs()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var old = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(old));
        await till.SendAsync(new ChangeTaxRates(Today.AddDays(1), [new NewTaxRate("standard", "Cash", 10)], true));

        // Still the same day: 16% on 1,900.
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));

        till.Site.Time.Now = till.Site.Time.Now.AddDays(1);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_090))));
        var note = await till.SendAsync(new ReturnGoods(
            new ReturnDraft(Guid.NewGuid(), old.SaleId, [new ReturnLine(old.Lines[1].LineId, 4, true)], [Till.Pay(PaymentMethod.Cash, 220.40m)], "Not wanted")));
        Assert.Equal((190m, 30.40m), (note.Net, note.Tax));

        var rates = (await till.Site.AskAsync(new ReadSiteProfile())).TaxRates;
        Assert.Equal(new SiteTaxRate("standard", "Cash", 10, Today.AddDays(1), "Ayesha"), rates[0]);
        Assert.Equal(3, rates.Count);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_rate_for_the_same_day_is_replaced(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.SetUpAsync();
        foreach (var percent in new[] { 5m, 15m })
            await site.SendAsync(new ChangeTaxRates(Today, [new NewTaxRate("standard", "Cash", percent), new NewTaxRate("standard", "Digital", 5)], false));

        var rates = (await site.AskAsync(new ReadSiteProfile())).TaxRates;
        Assert.Equal([("Cash", 15m, null), ("Digital", 5m, null)], rates.Where(r => r.StartsOn == Today).Select(r => (r.PaymentKind!, r.Percent, r.ConfirmedBy)));
        Assert.Equal(4, rates.Count);
    }

    [Fact]
    public async Task Wrong_entries_are_refused_and_change_nothing()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        await site.SetUpAsync();
        var cash = new NewTaxRate("standard", "Cash", 5);

        Assert.Equal("settings.text-invalid", await site.RefusalAsync(Corrected with { BusinessName = " " }));
        Assert.Equal("settings.text-invalid", await site.RefusalAsync(Corrected with { SiteName = new string('x', 61) }));
        Assert.Equal("settings.text-invalid", await site.RefusalAsync(Corrected with { Address = "Lahore\u001b@" }));
        Assert.Equal("settings.language-unknown", await site.RefusalAsync(Corrected with { Language = "fr" }));
        Assert.Equal("settings.discount-invalid", await site.RefusalAsync(Corrected with { OperatorDiscountPercent = 101 }));
        Assert.Equal("tax.rate-missing", await site.RefusalAsync(new ChangeTaxRates(Today, [], true)));
        Assert.Equal("tax.rate-too-early", await site.RefusalAsync(new ChangeTaxRates(Today.AddDays(-1), [cash], true)));
        Assert.Equal("tax.rate-invalid", await site.RefusalAsync(new ChangeTaxRates(Today, [cash with { Percent = 100.5m }], true)));
        Assert.Equal("tax.category-unknown", await site.RefusalAsync(new ChangeTaxRates(Today, [cash with { Category = "luxury" }], true)));
        Assert.Equal("tax.category-unknown", await site.RefusalAsync(new ChangeTaxRates(Today, [cash with { PaymentKind = null }], true)));
        Assert.Equal("tax.rules-conflict", await site.RefusalAsync(new ChangeTaxRates(Today, [cash, cash with { Percent = 6 }], true)));

        await site.SendAsync(new ApplySettings(Live(site)));
        Assert.Equal("tax.rate-unconfirmed", await site.RefusalAsync(new ChangeTaxRates(Today, [cash], false)));
        Assert.Equal(2, (await site.AskAsync(new ReadSiteProfile())).TaxRates.Count);
        Assert.Equal(0, await site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM audit_entries WHERE action IN ('settings.profile-saved', 'settings.tax-rates-changed')"));
    }

    [Theory]
    [InlineData(StaffRole.Operator)]
    [InlineData(StaffRole.Manager)]
    public async Task Only_owners_read_or_change_the_profile_and_the_rates(StaffRole role)
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        await site.SetUpAsync();
        site.Role = role;
        Assert.Equal("permission.missing", (await Assert.ThrowsAsync<CommandRefusedException>(() => site.AskAsync(new ReadSiteProfile()))).Code);
        Assert.Equal("permission.missing", await site.RefusalAsync(Corrected));
        Assert.Equal("permission.missing", await site.RefusalAsync(new ChangeTaxRates(Today, [new NewTaxRate("standard", "Cash", 5)], true)));
    }

    private static SiteSettings Live(TestSite site)
    {
        var settings = Sample.Settings(site.Staff);
        return settings with { Mode = OperatingMode.Live, TaxRules = [.. settings.TaxRules.Select(r => r with { Confirmation = new TaxConfirmation("Ayesha", Today) })] };
    }
}
