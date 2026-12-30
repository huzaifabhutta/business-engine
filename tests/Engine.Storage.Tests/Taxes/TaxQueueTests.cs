using System.Data.Common;
using Engine.Contracts.Receipts;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Core.Taxes;
using Engine.Runtime.Settings;
using Engine.Runtime.Taxes;
using Engine.Storage.Schema;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Taxes;

public sealed class TaxQueueTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task A_sale_of_a_connected_site_waits_in_the_queue_in_order(DatabaseKind kind)
    {
        await using var till = await TaxedTill.OpenAsync(kind, server);
        var (first, second) = (await TaxedTill.SellAsync(till), await TaxedTill.SellAsync(till));

        foreach (var (sale, number) in new[] { (first, 1), (second, 2) })
        {
            Assert.Equal(new TaxResult(TaxStatus.Pending, null, null, null), await TaxedTill.ResultAsync(till, sale.SaleId));
            Assert.Equal(number, await till.Site.Raw.ReadAsync<int>($"SELECT number FROM tax_submissions WHERE station_code = '1' AND document_id = '{TaxedTill.Text(till, sale.SaleId)}'"));
        }

        Assert.Equal(TaxStatus.Pending, (await till.SendAsync(new IssueReceipt(first.SaleId, ReceiptMedium.Paper))).TaxResult.Status);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_site_that_sends_nothing_has_no_queue(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var sale = await TaxedTill.SellAsync(till);
        var note = await TaxedTill.ReturnAsync(till, sale);

        Assert.Equal(TaxStatus.NotRequired, (await TaxedTill.ResultAsync(till, sale.SaleId)).Status);
        Assert.Equal(TaxStatus.NotRequired, (await TaxedTill.ResultAsync(till, note)).Status);
        Assert.Equal(0, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM tax_submissions"));
    }

    [Fact]
    public async Task A_sale_that_is_refused_leaves_nothing_in_the_queue()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        await till.RefusalAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 1))));
        Assert.Equal(0, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM tax_submissions"));
    }

    [Fact]
    public async Task A_return_says_that_it_waits_for_its_sale_unless_that_has_a_number()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var sale = await TaxedTill.SellAsync(till);
        Assert.Equal(new TaxResult(TaxStatus.Pending, null, null, TaxReasons.SaleWaits), await TaxedTill.ResultAsync(till, await TaxedTill.ReturnAsync(till, sale)));

        var known = await TaxedTill.SellAsync(till);
        await TaxedTill.SetAsync(till, known.SaleId, new TaxResult(TaxStatus.Issued, "9", "qr", null));
        Assert.Equal(new TaxResult(TaxStatus.Pending, null, null, null), await TaxedTill.ResultAsync(till, await TaxedTill.ReturnAsync(till, known)));
    }

    [Fact]
    public async Task A_return_needs_no_number_when_its_sale_came_before_the_connection()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var sale = await TaxedTill.SellAsync(till);
        await TaxedTill.ConnectAsync(till);
        Assert.Equal(TaxStatus.NotRequired, (await TaxedTill.ResultAsync(till, await TaxedTill.ReturnAsync(till, sale))).Status);
    }

    [Fact]
    public async Task A_sale_made_for_testing_cannot_be_returned_as_a_real_one()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var sale = await TaxedTill.SellAsync(till);
        await till.Site.BecomeLiveAsync(null);

        ReturnLine[] lines = [new(sale.Lines[1].LineId, 1, false)];
        Assert.Equal("return.other-mode", await till.RefusalAsync(new ReturnGoods(new ReturnDraft(Guid.NewGuid(), sale.SaleId, lines, [Till.Pay(PaymentMethod.Cash, 55.10m)], "Burnt"))));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_number_used_for_testing_cannot_be_used_for_real_sales_or_the_other_way_round(DatabaseKind kind)
    {
        await using var till = await TaxedTill.OpenAsync(kind, server);
        var sale = await TaxedTill.SellAsync(till);
        await AddExchangeAsync(till, sale.SaleId, "100002", isTestMode: true);
        await AddExchangeAsync(till, sale.SaleId, "700001", isTestMode: false);

        var live = Sample.Submission with { Mode = OperatingMode.Live };
        Assert.Equal("settings.tax-registration-used", await till.RefusalAsync(new ApplySettings(TaxedTill.Live(till, live))));
        var others = live with { Registrations = new Dictionary<string, string> { ["1"] = "700001" } };
        Assert.Equal("settings.mode-fixed", await till.RefusalAsync(new ApplySettings(TaxedTill.Live(till, others))));
        await till.Site.BecomeLiveAsync(others);

        var test = Sample.Settings(till.Site.Staff) with { Submission = Sample.Submission with { Registrations = new Dictionary<string, string> { ["1"] = "700001" } } };
        Assert.Equal("settings.tax-registration-used", await till.RefusalAsync(new ApplySettings(test)));
        Assert.StartsWith("settings.", await till.RefusalAsync(new ApplySettings(test with { Submission = Sample.Submission })), StringComparison.Ordinal);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Nobody_can_take_an_invoice_out_of_the_queue_or_remove_what_was_sent(DatabaseKind kind)
    {
        await using var till = await TaxedTill.OpenAsync(kind, server);
        var sale = await TaxedTill.SellAsync(till);
        await AddExchangeAsync(till, sale.SaleId, "100001", isTestMode: true);

        foreach (var sql in new[] { "UPDATE tax_submissions SET number = 9", "DELETE FROM tax_submissions", "DELETE FROM tax_exchanges", "DELETE FROM document_tax" })
        {
            var refusal = await Assert.ThrowsAnyAsync<DbException>(() => till.Site.Raw.ExecuteAsync(sql, till.Site.Business));
            Assert.Matches("protected|permission denied", refusal.Message);
        }
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_request_is_kept_with_its_reply_and_only_one_can_be_open(DatabaseKind kind)
    {
        await using var till = await TaxedTill.OpenAsync(kind, server);
        var sale = await TaxedTill.SellAsync(till);
        Assert.True(await till.SendAsync(new StartTaxRequest(sale.SaleId, "100001", "first")));
        Assert.False(await till.SendAsync(new StartTaxRequest(sale.SaleId, "100001", "second")));

        Assert.True(await till.SendAsync(new RecordTaxResult(sale.SaleId, new TaxResult(TaxStatus.Issued, "9", "qr", null), "نمبر 9")));

        Assert.Equal(new TaxResult(TaxStatus.Issued, "9", "qr", null), await TaxedTill.ResultAsync(till, sale.SaleId));
        Assert.Equal("first|نمبر 9|Issued", await till.Site.Raw.ReadAsync<string>("SELECT request || '|' || reply || '|' || status FROM tax_exchanges"));
        Assert.Equal(["tax.result"], (await till.Site.EventsAsync()).Select(e => e.Type).Where(t => t.StartsWith("tax.", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task A_document_with_an_answer_is_not_sent_again_and_keeps_its_answer()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        foreach (var status in new[] { TaxStatus.Issued, TaxStatus.Rejected, TaxStatus.NotRequired })
        {
            var (sale, first) = (await TaxedTill.SellAsync(till), new TaxResult(status, null, null, "first"));
            await till.SendAsync(new RecordTaxResult(sale.SaleId, first, null));

            Assert.False(await till.SendAsync(new StartTaxRequest(sale.SaleId, "100001", "{}")));
            Assert.False(await till.SendAsync(new RecordTaxResult(sale.SaleId, new TaxResult(TaxStatus.Issued, "9", "qr", null), null)));
            Assert.Equal(first, await TaxedTill.ResultAsync(till, sale.SaleId));
        }

        Assert.Equal(0, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM tax_exchanges"));

        // Only what was sent can be uncertain.
        var waiting = await TaxedTill.SellAsync(till);
        var uncertain = new RecordTaxResult(waiting.SaleId, new TaxResult(TaxStatus.Uncertain, null, null, TaxReasons.NoAnswer), null);
        Assert.False(await till.SendAsync(uncertain));
        await till.SendAsync(new StartTaxRequest(waiting.SaleId, "100001", "{}"));
        Assert.True(await till.SendAsync(uncertain));
        Assert.False(await till.SendAsync(new StartTaxRequest(waiting.SaleId, "100001", "{}")));

        Assert.Equal("tax.document-unknown", await till.RefusalAsync(new StartTaxRequest(Guid.NewGuid(), "100001", "{}")));
        Assert.Equal("tax.document-unknown", await till.RefusalAsync(new RecordTaxResult(Guid.NewGuid(), new TaxResult(TaxStatus.Issued, "9", "qr", null), null)));
    }

    [Fact]
    public async Task Nothing_is_sent_with_a_number_that_was_used_in_the_other_mode()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var sale = await TaxedTill.SellAsync(till);
        await AddExchangeAsync(till, sale.SaleId, "100001", isTestMode: false);
        Assert.Equal(TaxReasons.RegistrationMixed, await till.RefusalAsync(new StartTaxRequest(sale.SaleId, "100001", "{}")));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Invoices_that_waited_before_an_update_of_the_program_keep_their_place(DatabaseKind kind)
    {
        await using var till = await TaxedTill.OpenAsync(kind, server);
        var (first, second) = (await TaxedTill.SellAsync(till), await TaxedTill.SellAsync(till));
        var step = StructureStep.Engine.Single(s => s.Name.StartsWith("tax-queue-speed", StringComparison.Ordinal));

        // The table as it was before.
        await till.Site.Raw.ExecuteAsOwnerAsync(
            """
            DROP INDEX document_tax_waiting_by_station; DROP INDEX document_tax_waiting; DROP INDEX document_tax_undecided; DROP INDEX document_tax_by_number;
            ALTER TABLE document_tax DROP COLUMN station_code; ALTER TABLE document_tax DROP COLUMN queue_number;
            CREATE INDEX document_tax_without_number ON document_tax (business_id, status);
            """);
        await till.Site.Raw.ExecuteAsOwnerAsync(step.For(till.Site.Raw.Dialect));

        Assert.Equal([first.SaleId, second.SaleId], (await till.Site.AskAsync(new ReadTaxBacklog())).Invoices.Select(i => i.DocumentId));
        Assert.Equal(first.SaleId, Assert.Single(await till.ReadAsync(t => t.Tax.ReadNextAsync(true, CancellationToken.None))).DocumentId);
    }

    private static Task<int> AddExchangeAsync(Till till, Guid documentId, string registration, bool isTestMode)
    {
        var (business, site) = (TaxedTill.Text(till, till.Site.Business), TaxedTill.Text(till, till.Site.Site));
        return till.Site.Raw.ExecuteAsync(
            $"""
            INSERT INTO tax_exchanges (exchange_id, business_id, site_id, document_id, registration, is_test_mode, request, sent_at, status)
            VALUES ('{TaxedTill.Text(till, Guid.NewGuid())}', '{business}', '{site}', '{TaxedTill.Text(till, documentId)}', '{registration}', {(isTestMode ? 1 : 0)}, '', '', 'Issued')
            """,
            till.Site.Business);
    }
}
