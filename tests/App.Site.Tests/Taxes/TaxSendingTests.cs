using System.Diagnostics;
using System.Net;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Core.Amounts;
using Engine.Runtime.Taxes;

namespace App.Site.Tests.Taxes;

public sealed class TaxSendingTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_sale_gets_its_number_by_itself_and_soon()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await TestNode.OpenAsync(service.Address);
        node.TaxTimes = node.TaxTimes with { Pause = TimeSpan.FromMinutes(1) };
        await node.RestartAsync();
        var started = Stopwatch.GetTimestamp();
        var sale = await SellAsync(node);
        var result = await WaitAsync(node, sale, TaxStatus.Issued);

        // Woken by the sale. By itself it would only look again after a minute.
        Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(4), $"{Stopwatch.GetElapsedTime(started)}");
        Assert.EndsWith(result.TaxNumber!, result.QrContent, StringComparison.Ordinal);
        Assert.Null(PunjabSimulator.FindMistake(Assert.Single(service.Received)));
        var receipt = await node.Counter.SendAsync(new IssueReceipt(sale, ReceiptMedium.Paper));
        Assert.Equal((result, true), (receipt.TaxResult, receipt.IsTestMode));
    }

    [Fact]
    public async Task Invoices_that_waited_while_the_service_was_off_go_out_in_order_after_a_restart()
    {
        Uri address;
        await using (var off = await PunjabSimulator.StartAsync()) address = off.Address;
        await using var node = await TestNode.OpenAsync(address);
        List<Guid> sales = [await SellAsync(node), await SellAsync(node), await SellAsync(node)];
        Assert.Equal(TaxReasons.ServiceOff, (await WaitAsync(node, sales[0], TaxStatus.Pending, TaxReasons.ServiceOff)).Message);

        PunjabSimulator? service = null;
        await node.RestartAsync(async () => service = await PunjabSimulator.StartAsync(address));
        await using var _ = service!;

        await WaitAsync(node, sales[^1], TaxStatus.Issued);
        Assert.Equal(["LHR-1-000001", "LHR-1-000002", "LHR-1-000003"], service!.Received.Select(NumberOf));
    }

    [Fact]
    public async Task A_program_that_stops_while_it_waits_for_an_answer_stops_soon_and_does_not_send_again()
    {
        await using var service = await PunjabSimulator.StartAsync();
        service.Next = PunjabSimulator.Behaviour.Hang;
        await using var node = await TestNode.OpenAsync(service.Address);
        var sale = await SellAsync(node);
        for (var i = 0; service.Received.Length == 0; i++)
        {
            Assert.True(i < 500, "Nothing was sent.");
            await Task.Delay(20, Cancel);
        }

        var started = Stopwatch.GetTimestamp();
        await node.RestartAsync();
        Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(10), $"{Stopwatch.GetElapsedTime(started)}");

        service.Next = PunjabSimulator.Behaviour.Accept;
        await WaitAsync(node, sale, TaxStatus.Uncertain);
        await WaitAsync(node, await SellAsync(node), TaxStatus.Issued);
        Assert.Equal(["LHR-1-000001", "LHR-1-000002"], service.Received.Select(NumberOf));
    }

    [Theory]
    [InlineData(PunjabSimulator.Behaviour.Refuse, TaxStatus.Rejected, "Wrong POSID (401)")]
    [InlineData(PunjabSimulator.Behaviour.Hang, TaxStatus.Uncertain, TaxReasons.NoAnswer)]
    [InlineData(PunjabSimulator.Behaviour.HangUp, TaxStatus.Uncertain, TaxReasons.NoAnswer)]
    [InlineData(PunjabSimulator.Behaviour.Babble, TaxStatus.Uncertain, TaxReasons.AnswerUnclear)]
    public async Task Every_way_to_fail_ends_in_the_right_status_and_no_second_request(PunjabSimulator.Behaviour behaviour, TaxStatus status, string message)
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await TestNode.OpenAsync(service.Address);
        node.TaxTimes = node.TaxTimes with { Answer = TimeSpan.FromMilliseconds(300) };
        await node.RestartAsync();
        service.Next = behaviour;

        Assert.Equal(new TaxResult(status, null, null, message), await WaitAsync(node, await SellAsync(node), status));
        await Task.Delay(500, Cancel);
        Assert.Single(service.Received);
    }

    [Fact]
    public async Task A_decision_at_the_counter_gives_the_number_or_sends_the_invoice_again()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await TestNode.OpenAsync(service.Address);
        service.Next = PunjabSimulator.Behaviour.HangUp;
        var (found, missing) = (await SellAsync(node), await SellAsync(node));
        await WaitAsync(node, found, TaxStatus.Uncertain);
        await WaitAsync(node, missing, TaxStatus.Uncertain);
        Assert.Equal([found, missing], (await node.Counter.AskAsync(new ReadTaxBacklog())).Invoices.Select(i => i.DocumentId));

        service.Next = PunjabSimulator.Behaviour.Accept;
        Assert.Equal("tax.number-invalid", (await node.Counter.RefusalAsync(new EnterTaxNumber(found, "LHR-1-000001"))).Code);
        var entered = await node.Counter.SendAsync(new EnterTaxNumber(found, "9000052011142444901"));
        Assert.EndsWith("9000052011142444901", entered.QrContent, StringComparison.Ordinal);
        await node.Counter.SendAsync(new SendInvoiceAgain(missing));

        await WaitAsync(node, missing, TaxStatus.Issued);
        Assert.Empty((await node.Counter.AskAsync(new ReadTaxBacklog())).Invoices);
        Assert.Equal(["LHR-1-000001", "LHR-1-000002", "LHR-1-000002"], service.Received.Select(NumberOf));
    }

    [Fact]
    public async Task Nobody_can_invent_an_answer_of_the_tax_authority_over_the_network()
    {
        await using var node = await TestNode.OpenAsync();
        var sale = await SellAsync(node);
        foreach (object command in new object[] { new RecordTaxResult(sale, new TaxResult(TaxStatus.Issued, "9000001", null, null), null), new StartTaxRequest(sale, "100001", "{}") })
        {
            using var answer = await node.Counter.PostAsync(command);
            Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
        }

        Assert.Equal(new TaxResult(TaxStatus.NotRequired, null, null, null), await node.Counter.AskAsync(new ReadTaxResult(sale)));
        Assert.Equal("tax.document-unknown", (await node.Counter.RefusalAsync(new ReadTaxResult(Guid.NewGuid()))).Code);
    }

    private static async Task<Guid> SellAsync(TestNode node)
    {
        var line = new SaleLine(Guid.NewGuid(), node.Tea.ItemId, null, null, "Tea", 1, node.Tea.Price.Amount, 0, node.Tea.TaxCategory);
        var sale = new SaleDraft(Guid.NewGuid(), null, [line], 0, [new Payment(PaymentMethod.Cash, Money.Round(116m).Amount, null)]);
        await node.Counter.SendAsync(new CompleteSale(sale));
        return sale.SaleId;
    }

    private static async Task<TaxResult> WaitAsync(TestNode node, Guid sale, TaxStatus status, string? reason = null)
    {
        for (var i = 0; ; i++)
        {
            var result = await node.Counter.AskAsync(new ReadTaxResult(sale));
            if (result.Status == status && (reason is null || result.Message == reason)) return result;
            Assert.True(i < 500, $"It is still {result}.");
            await Task.Delay(20, Cancel);
        }
    }

    private static string? NumberOf(string invoice)
    {
        using var json = System.Text.Json.JsonDocument.Parse(invoice);
        return json.RootElement.GetProperty("USIN").GetString();
    }
}
