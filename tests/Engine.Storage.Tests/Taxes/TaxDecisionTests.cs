using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Runtime.Taxes;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Taxes;

public sealed class TaxDecisionTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task The_manager_sees_every_invoice_without_a_number_and_why_with_decisions_first(DatabaseKind kind)
    {
        await using var till = await TaxedTill.OpenAsync(kind, server);
        var (waiting, issued) = (await TaxedTill.SellAsync(till), await TaxedTill.SellAsync(till));
        await AnswerAsync(till, issued, new TaxResult(TaxStatus.Issued, "T-2", "qr", null));
        var rejected = await TaxedTill.SellAsync(till);
        await AnswerAsync(till, rejected, new TaxResult(TaxStatus.Rejected, null, null, "Wrong code"));
        var uncertain = await TaxedTill.SellAsync(till);
        await AnswerAsync(till, uncertain, new TaxResult(TaxStatus.Uncertain, null, null, TaxReasons.NoAnswer));
        var note = await TaxedTill.ReturnAsync(till, rejected);

        var queue = await till.Site.AskAsync(new ReadTaxBacklog());

        Assert.Equal((true, 2), (queue.IsConnected, queue.WaitingCount));
        Assert.Equal([rejected.SaleId, uncertain.SaleId, waiting.SaleId, note], queue.Invoices.Select(i => i.DocumentId));
        Assert.Equal(
            new TaxBacklogInvoice(rejected.SaleId, DocumentKind.Sale, "LHR-1-000003", null, till.Site.Time.Now, 2_204m, TaxStatus.Rejected, "Wrong code"), queue.Invoices[0]);
        Assert.Equal((DocumentKind.CreditNote, "LHR-1-000003", TaxReasons.SaleWaits), (queue.Invoices[3].Kind, queue.Invoices[3].OriginalInvoiceNumber, queue.Invoices[3].Reason));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Invoices_of_another_site_of_the_business_are_neither_listed_nor_sent(DatabaseKind kind)
    {
        await using var till = await TaxedTill.OpenAsync(kind, server);
        await TaxedTill.SellAsync(till);
        await using var transaction = await till.Site.Database.BeginAsync(till.Site.Business, Guid.NewGuid(), CancellationToken.None);
        Assert.Empty(await transaction.Tax.ListAsync(true, 10, CancellationToken.None));
        Assert.Equal(0, await transaction.Tax.CountWaitingAsync(CancellationToken.None));
        Assert.Empty(await transaction.Tax.ReadNextAsync(true, CancellationToken.None));
    }

    [Fact]
    public async Task A_site_that_sends_nothing_says_so()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        await TaxedTill.SellAsync(till);
        var queue = await till.Site.AskAsync(new ReadTaxBacklog());
        Assert.Equal((false, 0, 0), (queue.IsConnected, queue.WaitingCount, queue.Invoices.Count));
    }

    [Fact]
    public async Task An_operator_neither_sees_the_list_nor_decides()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var sale = await TaxedTill.SellAsync(till);
        await AnswerAsync(till, sale, new TaxResult(TaxStatus.Uncertain, null, null, TaxReasons.NoAnswer));

        till.Site.Role = StaffRole.Operator;
        Assert.Equal("permission.missing", (await Assert.ThrowsAsync<Contracts.Commands.CommandRefusedException>(() => till.Site.AskAsync(new ReadTaxBacklog()))).Code);
        Assert.Equal("permission.missing", await till.RefusalAsync(new SendInvoiceAgain(sale.SaleId)));
        Assert.Equal("permission.missing", await till.RefusalAsync(new EnterTaxNumber(sale.SaleId, "T-9")));
        Assert.Equal(TaxStatus.Uncertain, (await till.Site.AskAsync(new ReadTaxResult(sale.SaleId))).Status);
    }

    [Theory]
    [InlineData(TaxStatus.Rejected)]
    [InlineData(TaxStatus.Uncertain)]
    public async Task A_manager_sends_an_invoice_again_and_it_goes_before_later_ones(TaxStatus status)
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var (sale, later) = (await TaxedTill.SellAsync(till), await TaxedTill.SellAsync(till));
        await AnswerAsync(till, sale, new TaxResult(status, null, null, "Before"));

        till.Site.Role = StaffRole.Manager;
        await till.SendAsync(new SendInvoiceAgain(sale.SaleId));
        Assert.Equal("tax.nothing-to-decide", await till.RefusalAsync(new SendInvoiceAgain(sale.SaleId)));

        var authority = new FakeAuthority();
        await using var sender = new RunningSender(till, authority);
        await sender.WaitAsync(later.SaleId, TaxStatus.Issued);
        Assert.Equal(["LHR-1-000001", "LHR-1-000002"], authority.Numbers);
        Assert.Equal(2, await till.Site.Raw.ReadAsync<int>($"SELECT COUNT(*) FROM tax_exchanges WHERE document_id = '{TaxedTill.Text(till, sale.SaleId)}'"));
        Assert.Equal($$"""{"before":"{{status}}","reason":"Before","number":null}""", await ReadAuditAsync(till, "tax.sent-again"));
    }

    [Fact]
    public async Task A_manager_enters_the_number_that_was_found_at_the_authority()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var (sale, other) = (await TaxedTill.SellAsync(till), await TaxedTill.SellAsync(till));
        await AnswerAsync(till, sale, new TaxResult(TaxStatus.Uncertain, null, null, TaxReasons.NoAnswer));
        await AnswerAsync(till, other, new TaxResult(TaxStatus.Issued, "T-2", "qr", null));

        till.Site.Role = StaffRole.Manager;
        Assert.Equal("tax.number-invalid", await till.RefusalAsync(new EnterTaxNumber(sale.SaleId, "2")));
        Assert.Equal("tax.number-used", await till.RefusalAsync(new EnterTaxNumber(sale.SaleId, "T-2")));
        Assert.Equal("tax.nothing-to-decide", await till.RefusalAsync(new EnterTaxNumber(other.SaleId, "T-3")));
        Assert.Equal("tax.document-unknown", await till.RefusalAsync(new EnterTaxNumber(Guid.NewGuid(), "T-3")));

        var expected = new TaxResult(TaxStatus.Issued, "T-1", "qr:T-1", null);
        Assert.Equal(expected, await till.SendAsync(new EnterTaxNumber(sale.SaleId, " T-1 ")));
        Assert.Equal(expected, await TaxedTill.ResultAsync(till, sale.SaleId));
        Assert.Equal("""{"before":"Uncertain","reason":"tax.no-answer","number":"T-1"}""", await ReadAuditAsync(till, "tax.number-entered"));

        // A return that waited for it can go out now.
        var note = await TaxedTill.ReturnAsync(till, sale);
        Assert.Null((await TaxedTill.ResultAsync(till, note)).Message);
    }

    private static async Task AnswerAsync(Till till, SaleDraft sale, TaxResult result)
    {
        await till.SendAsync(new StartTaxRequest(sale.SaleId, "100001", "{}"));
        Assert.True(await till.SendAsync(new RecordTaxResult(sale.SaleId, result, null)));
    }

    /// <summary>What was written down about the one decision of the manager.</summary>
    private static Task<string> ReadAuditAsync(Till till, string action) => till.Site.Raw.ReadAsync<string>(
        $"SELECT CASE WHEN COUNT(*) = 1 THEN MAX(details_json) ELSE 'not once' END FROM audit_entries WHERE action = '{action}' AND user_id = '{TaxedTill.Text(till, till.Site.Staff[StaffRole.Manager])}'");
}
