using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Runtime.Settings;
using Engine.Runtime.Taxes;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Taxes;

public sealed class TaxSenderTests(PostgresServer server)
{
    private readonly FakeAuthority _authority = new();

    [Theory]
    [OnEachDatabase]
    public async Task Waiting_invoices_are_sent_one_after_the_other_in_the_order_of_the_sales(DatabaseKind kind)
    {
        await using var till = await TaxedTill.OpenAsync(kind, server);
        var sales = new List<SaleDraft>();
        for (var i = 0; i < 5; i++) sales.Add(await TaxedTill.SellAsync(till));
        _authority.Answer = async (document, cancel) =>
        {
            await Task.Delay(5, cancel);
            return FakeAuthority.Accept(document);
        };

        await using var sender = new RunningSender(till, _authority);
        var last = await sender.WaitAsync(sales[^1].SaleId, TaxStatus.Issued);

        Assert.Equal(new TaxResult(TaxStatus.Issued, "T-LHR-1-000005", "qr:LHR-1-000005", null), last);
        Assert.Equal(Enumerable.Range(1, 5).Select(n => $"LHR-1-00000{n}"), _authority.Numbers);
        Assert.Equal(1, _authority.MostAtOnce);
        Assert.Equal(5, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM tax_exchanges WHERE status = 'Issued' AND reply = 'accepted' AND registration = '100001'"));
    }

    [Fact]
    public async Task A_slow_registration_does_not_hold_up_another()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var slow = await TaxedTill.SellAsync(till);
        var quick = await SellAtSecondStationAsync(till);
        var answer = new TaskCompletionSource();
        _authority.Answer = async (document, cancel) =>
        {
            if (document.Registration == "100001") await answer.Task.WaitAsync(cancel);
            return FakeAuthority.Accept(document);
        };

        await using var sender = new RunningSender(till, _authority);
        await sender.WaitAsync(quick.SaleId, TaxStatus.Issued);
        Assert.Equal(TaxStatus.Pending, (await TaxedTill.ResultAsync(till, slow.SaleId)).Status);

        // It was slow, not lost, so it still gets its number, and it was sent only once.
        answer.SetResult();
        await sender.WaitAsync(slow.SaleId, TaxStatus.Issued);
        Assert.Equal(2, _authority.Received.Length);
    }

    [Fact]
    public async Task Two_stations_with_one_registration_take_turns()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var shared = Sample.Submission with { Registrations = new Dictionary<string, string> { ["1"] = "100001", ["2"] = "100001" } };
        await till.SendAsync(new ApplySettings(Sample.Settings(till.Site.Staff) with { Submission = shared }));
        await TaxedTill.SellAsync(till);
        var last = await SellAtSecondStationAsync(till);
        _authority.Answer = async (document, cancel) =>
        {
            await Task.Delay(50, cancel);
            return FakeAuthority.Accept(document);
        };

        await using var sender = new RunningSender(till, _authority);
        await sender.WaitAsync(last.SaleId, TaxStatus.Issued);
        Assert.Equal((1, "LHR-1-000001", "LHR-2-000001"), (_authority.MostAtOnce, _authority.Numbers[0], _authority.Numbers[1]));
    }

    [Fact]
    public async Task Without_an_answer_it_is_uncertain_and_never_sent_again()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var (lost, next) = (await TaxedTill.SellAsync(till), await TaxedTill.SellAsync(till));
        _authority.Answer = async (document, cancel) =>
        {
            if (document.InvoiceNumber == "LHR-1-000001") await Task.Delay(Timeout.Infinite, cancel);
            return FakeAuthority.Accept(document);
        };

        await using (var sender = new RunningSender(till, TimeSpan.FromMilliseconds(100), _authority))
        {
            await sender.WaitAsync(lost.SaleId, TaxStatus.Uncertain, TaxReasons.NoAnswer);
            await sender.WaitAsync(next.SaleId, TaxStatus.Issued);
        }

        // Also not after a restart.
        var after = await TaxedTill.SellAsync(till);
        await using var again = new RunningSender(till, _authority);
        await again.WaitAsync(after.SaleId, TaxStatus.Issued);
        Assert.Equal(["LHR-1-000001", "LHR-1-000002", "LHR-1-000003"], _authority.Numbers);
        Assert.Equal(TaxStatus.Uncertain, (await TaxedTill.ResultAsync(till, lost.SaleId)).Status);
    }

    [Fact]
    public async Task What_was_cut_off_while_sending_is_uncertain_after_the_restart()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var (cut, next) = (await TaxedTill.SellAsync(till), await TaxedTill.SellAsync(till));

        // This is what a power cut leaves behind: the request is saved, and nobody knows whether it went out.
        await till.SendAsync(new StartTaxRequest(cut.SaleId, "100001", "{}"));

        await using var sender = new RunningSender(till, _authority);
        await sender.WaitAsync(cut.SaleId, TaxStatus.Uncertain, TaxReasons.Interrupted);
        await sender.WaitAsync(next.SaleId, TaxStatus.Issued);
        Assert.Equal(["LHR-1-000002"], _authority.Numbers);
    }

    [Fact]
    public async Task An_error_after_sending_is_uncertain_too_and_is_reported()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var sale = await TaxedTill.SellAsync(till);
        _authority.Answer = (_, _) => throw new InvalidOperationException("Broken");

        await using var sender = new RunningSender(till, _authority);
        await sender.WaitAsync(sale.SaleId, TaxStatus.Uncertain, TaxReasons.AnswerUnclear);
        Assert.Equal("Broken", Assert.Single(sender.Problems).Message);
    }

    [Fact]
    public async Task A_refused_invoice_keeps_the_reason_and_the_next_one_follows()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var (refused, next) = (await TaxedTill.SellAsync(till), await TaxedTill.SellAsync(till));
        _authority.Answer = (document, _) => Task.FromResult(document.InvoiceNumber == "LHR-1-000001"
            ? new TaxReply(new TaxResult(TaxStatus.Rejected, null, null, "Wrong code"), "no") : FakeAuthority.Accept(document));

        await using var sender = new RunningSender(till, _authority);
        await sender.WaitAsync(next.SaleId, TaxStatus.Issued);
        Assert.Equal(new TaxResult(TaxStatus.Rejected, null, null, "Wrong code"), await TaxedTill.ResultAsync(till, refused.SaleId));
        Assert.Equal(2, _authority.Received.Length);
    }

    [Fact]
    public async Task Nothing_is_sent_while_the_service_is_off_and_everything_in_order_afterwards()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var first = await TaxedTill.SellAsync(till);
        _authority.IsOn = false;

        await using var sender = new RunningSender(till, _authority);
        await sender.WaitAsync(first.SaleId, TaxStatus.Pending, TaxReasons.ServiceOff);

        // The next one knows at once that it does not go out now.
        var second = await TaxedTill.SellAsync(till);
        Assert.Equal(TaxReasons.ServiceOff, (await TaxedTill.ResultAsync(till, second.SaleId)).Message);
        var commands = await CountCommandsAsync(till);
        await Task.Delay(150, TestContext.Current.CancellationToken);
        Assert.Equal(commands, await CountCommandsAsync(till));
        Assert.Empty(_authority.Received);

        _authority.IsOn = true;
        Assert.Null((await sender.WaitAsync(second.SaleId, TaxStatus.Issued)).Message);
        Assert.Equal(["LHR-1-000001", "LHR-1-000002"], _authority.Numbers);
    }

    [Fact]
    public async Task What_certainly_did_not_arrive_is_sent_again()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var sale = await TaxedTill.SellAsync(till);
        var attempts = 0;
        _authority.Answer = (document, _) => Task.FromResult(++attempts < 3
            ? new TaxReply(new TaxResult(TaxStatus.Pending, null, null, TaxReasons.ServiceOff), null) : FakeAuthority.Accept(document));

        await using var sender = new RunningSender(till, _authority);
        await sender.WaitAsync(sale.SaleId, TaxStatus.Issued);
        Assert.Equal((2, 1), (
            await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM tax_exchanges WHERE status = 'Pending'"),
            await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM tax_exchanges WHERE status = 'Issued'")));
    }

    [Fact]
    public async Task A_missing_setting_is_named_and_sending_goes_on_once_it_is_there()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var none = Sample.Submission with { Registrations = new Dictionary<string, string>() };
        await till.SendAsync(new ApplySettings(Sample.Settings(till.Site.Staff) with { Submission = none }));
        var sale = await TaxedTill.SellAsync(till);
        _authority.Gap = TaxReasons.ClassificationMissing;

        await using (var unknown = new RunningSender(till))
        {
            await unknown.WaitAsync(sale.SaleId, TaxStatus.Pending, TaxReasons.RegistrationMissing);
            await TaxedTill.ConnectAsync(till);
            await unknown.WaitAsync(sale.SaleId, TaxStatus.Pending, TaxReasons.ConnectorMissing);
        }

        await using var sender = new RunningSender(till, _authority);
        await sender.WaitAsync(sale.SaleId, TaxStatus.Pending, TaxReasons.ClassificationMissing);
        _authority.Gap = null;
        await sender.WaitAsync(sale.SaleId, TaxStatus.Issued);
    }

    [Fact]
    public async Task A_return_is_sent_only_after_its_sale_has_a_number()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var sale = await TaxedTill.SellAsync(till);
        var note = await TaxedTill.ReturnAsync(till, sale);
        var other = await TaxedTill.SellAsync(till);
        _authority.Answer = (document, _) => Task.FromResult(document.InvoiceNumber == "LHR-1-000001"
            ? new TaxReply(new TaxResult(TaxStatus.Rejected, null, null, "No"), "no") : FakeAuthority.Accept(document));

        await using var sender = new RunningSender(till, _authority);
        await sender.WaitAsync(other.SaleId, TaxStatus.Issued);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Equal(new TaxResult(TaxStatus.Pending, null, null, TaxReasons.SaleWaits), await TaxedTill.ResultAsync(till, note));

        await TaxedTill.SetAsync(till, sale.SaleId, new TaxResult(TaxStatus.Issued, "T-1", "qr", null));
        await sender.WaitAsync(note, TaxStatus.Issued);
        var sent = _authority.Received[^1];
        Assert.Equal((DocumentKind.CreditNote, "LHR-1-000002", "LHR-1-000001"), (sent.Kind, sent.InvoiceNumber, sent.OriginalInvoiceNumber));
    }

    [Fact]
    public async Task Invoices_made_for_testing_are_never_sent_by_a_site_that_really_sells()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var test = await TaxedTill.SellAsync(till);
        var live = Sample.Submission with { Mode = Core.Taxes.OperatingMode.Live, Registrations = new Dictionary<string, string> { ["1"] = "700001" } };
        await till.SendAsync(new ApplySettings(TaxedTill.Live(till, live)));
        var real = await TaxedTill.SellAsync(till);

        await using (var sender = new RunningSender(till, _authority))
        {
            await sender.WaitAsync(real.SaleId, TaxStatus.Issued);
            await sender.WaitAsync(test.SaleId, TaxStatus.NotRequired);
        }

        Assert.Equal(("LHR-1-000002", "700001", false), (Assert.Single(_authority.Received).InvoiceNumber, _authority.Received[0].Registration, _authority.Received[0].IsTestMode));

        // The other way round, a real invoice waits until the site sells again.
        var waiting = await TaxedTill.SellAsync(till);
        await till.SendAsync(new ApplySettings(Sample.Settings(till.Site.Staff) with { Submission = Sample.Submission }));
        await using var testing = new RunningSender(till, _authority);
        var second = await TaxedTill.SellAsync(till);
        await testing.WaitAsync(second.SaleId, TaxStatus.Issued);
        Assert.Equal(TaxStatus.Pending, (await TaxedTill.ResultAsync(till, waiting.SaleId)).Status);
    }

    [Fact]
    public async Task An_answer_that_could_not_be_saved_is_saved_later_instead_of_being_forgotten()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var sale = await TaxedTill.SellAsync(till);
        await using var sender = new RunningSender(till, new ForgetfulEngine(till.Site.Engine), _authority);
        await sender.WaitAsync(sale.SaleId, TaxStatus.Issued);
        Assert.Equal("The disk is full", Assert.Single(sender.Problems).Message);
        Assert.Single(_authority.Received);
    }

    [Fact]
    public async Task The_document_holds_what_the_authority_needs_and_its_amounts_add_up()
    {
        await using var till = await TaxedTill.OpenAsync(DatabaseKind.Sqlite, server);
        var inclusive = Sample.Item("INC", "Karahi کڑاہی", 1_160) with { PriceBasis = Core.Billing.PriceBasis.IncludesTax };
        await till.SendAsync(new Runtime.Items.SaveItem(inclusive));
        var sale = new SaleDraft(Guid.NewGuid(), null, [Till.Line(till.Large, 1), Till.Line(inclusive, 1)], 296, [Till.Pay(PaymentMethod.Cash, 2_720.70m)]);
        var price = await till.Site.AskAsync(new PriceSale(sale.Lines, sale.BillDiscount));
        await till.SendAsync(new CompleteSale(sale with { Payments = [Till.Pay(PaymentMethod.Cash, price.Cash.Total)] }));

        await using var sender = new RunningSender(till, _authority);
        await sender.WaitAsync(sale.SaleId, TaxStatus.Issued);

        var document = Assert.Single(_authority.Received);
        Assert.Equal(("LHR-1-000001", null, "100001", true), (document.InvoiceNumber, document.OriginalInvoiceNumber, document.Registration, document.IsTestMode));
        Assert.Equal((TimeSpan.FromHours(5), 15), (document.CompletedAt.Offset, document.CompletedAt.Hour));
        Assert.Equal(("L", "Large", "98010000", 1m, 16m), (document.Lines[0].Code, document.Lines[0].Name, document.Lines[0].Classification, document.Lines[0].Quantity, document.Lines[0].TaxRatePercent));
        Assert.Equal((1_800m, 1_000m), (document.Lines[0].Amount, document.Lines[1].Amount));
        Assert.All(document.Lines, l => Assert.Equal(l.Total, l.Amount - l.Discount + l.Tax));
        Assert.Equal(price.Cash.Total, document.Lines.Sum(l => l.Total));
        Assert.Equal(price.Cash.Total, document.Payments.Sum(p => p.Amount));
    }

    private static Task<int> CountCommandsAsync(Till till) => till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM commands");

    private static async Task<SaleDraft> SellAtSecondStationAsync(Till till)
    {
        var (first, second) = (till.Site.Device, Guid.NewGuid());
        till.Site.Device = second;
        await till.SendAsync(new RequestDevice("Second", till.Site.DeviceKey));
        till.Site.Device = first;
        await till.SendAsync(new ApproveDevice(second, "2"));
        till.Site.Device = second;
        var sale = await TaxedTill.SellAsync(till);
        till.Site.Device = first;
        return sale;
    }

    /// <summary>Fails once when it should save an answer.</summary>
    private sealed class ForgetfulEngine(IEngine engine) : IEngine
    {
        private bool _hasFailed;

        public Task<TResult> ExecuteAsync<TResult>(ICommand<TResult> command, CommandContext context, CancellationToken cancel = default)
        {
            if (command is not RecordTaxResult || _hasFailed) return engine.ExecuteAsync(command, context, cancel);
            _hasFailed = true;
            throw new IOException("The disk is full");
        }
    }
}
