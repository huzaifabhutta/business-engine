using Engine.Contracts.Tax;
using Engine.Runtime.Recovery;
using Engine.Storage.Tests.Taxes;

namespace Engine.Storage.Tests.Recovery;

public sealed class ContinueSiteTests(PostgresServer server)
{
    [Theory, OnEachDatabase]
    public async Task After_restoring_a_backup_nothing_that_waited_for_a_tax_number_is_sent_by_itself(DatabaseKind kind)
    {
        await using var till = await TaxedTill.OpenAsync(kind, server);
        var (issued, waiting) = (await TaxedTill.SellAsync(till), await TaxedTill.SellAsync(till));
        await TaxedTill.SetAsync(till, issued.SaleId, new TaxResult(TaxStatus.Issued, "9000001", null, null));
        var note = await TaxedTill.ReturnAsync(till, waiting);

        till.Site.MoveToNewComputer();
        Assert.Equal(2, await till.SendAsync(new ContinueSite(ContinueReason.Restored, till.Site.Time.Now)));
        Assert.Equal(TaxStatus.Issued, (await TaxedTill.ResultAsync(till, issued.SaleId)).Status);
        foreach (var document in new[] { waiting.SaleId, note })
            Assert.Equal(new TaxResult(TaxStatus.Uncertain, null, null, TaxReasons.Restored), await TaxedTill.ResultAsync(till, document));

        // A manager who did not find it at the authority sends it again.
        await till.SendAsync(new SendInvoiceAgain(waiting.SaleId));
        Assert.Equal(TaxStatus.Pending, (await TaxedTill.ResultAsync(till, waiting.SaleId)).Status);
        Assert.Contains("site.continued", (await till.Site.EventsAsync()).Select(e => e.Type));
    }

    [Theory, OnEachDatabase]
    public async Task A_computer_that_got_its_records_from_the_cloud_goes_on_sending(DatabaseKind kind)
    {
        await using var till = await TaxedTill.OpenAsync(kind, server);
        var sale = await TaxedTill.SellAsync(till);
        till.Site.MoveToNewComputer();
        Assert.Equal(0, await till.SendAsync(new ContinueSite(ContinueReason.Replaced, till.Site.Time.Now)));
        Assert.Equal(TaxStatus.Pending, (await TaxedTill.ResultAsync(till, sale.SaleId)).Status);
        Assert.Equal(2, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(DISTINCT number_code) FROM site_nodes"));
    }

    [Fact]
    public async Task Records_of_no_site_cannot_be_continued()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        Assert.Equal("settings.missing", await site.RefusalAsync(new ContinueSite(ContinueReason.Restored, site.Time.Now)));
    }
}
