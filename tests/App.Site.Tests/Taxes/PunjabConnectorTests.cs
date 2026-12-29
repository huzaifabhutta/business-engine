using System.Text.Json;
using Connectors.Punjab;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;

namespace App.Site.Tests.Taxes;

public sealed class PunjabConnectorTests
{
    private static readonly TaxDocument Sale = new(
        DocumentKind.Sale, "LHR-1-000007", null, new DateTimeOffset(2026, 12, 28, 21, 5, 9, TimeSpan.FromHours(5)), "100001", true,
        [
            new("K", "Karahi کڑاہی", "98010000", 2, 16, 1_800, 90, 273.60m, 1_983.60m),
            new("N", "Naan", "98010000", 1.5m, 16, 60, 0, 9.60m, 69.60m),
        ],
        [new Payment(PaymentMethod.Cash, 2_053.20m, null)]);

    private static readonly TaxDocument Return = Sale with
    {
        Kind = DocumentKind.CreditNote,
        InvoiceNumber = "LHR-1-000008",
        OriginalInvoiceNumber = "LHR-1-000007",
        Lines = [Sale.Lines[1]],
        Payments = [new Payment(PaymentMethod.Cash, 69.60m, null)],
    };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public void A_sale_is_written_with_the_fields_of_the_published_document()
    {
        using var connector = new PunjabConnector(new Uri("http://127.0.0.1:9"));
        var json = connector.Write(Sale);
        Assert.Null(PunjabSimulator.FindMistake(json));
        Assert.Equal(
            """
            {"InvoiceNumber":"","POSID":100001,"USIN":"LHR-1-000007","RefUSIN":null,"DateTime":"2026-12-28 21:05:09","TotalSaleValue":1860,"TotalTaxCharged":283.20,"TotalQuantity":3.5,"Discount":90,"FurtherTax":0,"TotalBillAmount":2053.20,"PaymentMode":1,"InvoiceType":1,"Items":[{"ItemCode":"K","ItemName":"Karahi کڑاہی","PCTCode":"98010000","Quantity":2,"TaxRate":16,"SaleValue":1800,"Discount":90,"FurtherTax":0,"TaxCharged":273.60,"TotalAmount":1983.60,"InvoiceType":1,"RefUSIN":null},{"ItemCode":"N","ItemName":"Naan","PCTCode":"98010000","Quantity":1.5,"TaxRate":16,"SaleValue":60,"Discount":0,"FurtherTax":0,"TaxCharged":9.60,"TotalAmount":69.60,"InvoiceType":1,"RefUSIN":null}]}
            """.Trim(),
            System.Text.RegularExpressions.Regex.Unescape(json.Replace("\\u0022", "\"", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_return_is_a_credit_invoice_that_names_its_sale()
    {
        using var connector = new PunjabConnector(new Uri("http://127.0.0.1:9"));
        var json = connector.Write(Return);
        Assert.Null(PunjabSimulator.FindMistake(json));
        using var invoice = JsonDocument.Parse(json);
        Assert.Equal((3, "LHR-1-000007"), (invoice.RootElement.GetProperty("InvoiceType").GetInt32(), invoice.RootElement.GetProperty("RefUSIN").GetString()));
        Assert.Equal((3, "LHR-1-000007"), (
            invoice.RootElement.GetProperty("Items")[0].GetProperty("InvoiceType").GetInt32(), invoice.RootElement.GetProperty("Items")[0].GetProperty("RefUSIN").GetString()));
    }

    [Theory]
    [InlineData(1, PaymentMethod.Cash)]
    [InlineData(1, PaymentMethod.CustomerCredit)]
    [InlineData(2, PaymentMethod.Card)]
    [InlineData(2, PaymentMethod.Raast, PaymentMethod.Wallet)]
    [InlineData(5, PaymentMethod.Cash, PaymentMethod.Card)]
    [InlineData(6, PaymentMethod.Cheque)]
    public void Each_way_to_pay_has_a_payment_mode_of_the_authority(int mode, params PaymentMethod[] methods)
    {
        using var connector = new PunjabConnector(new Uri("http://127.0.0.1:9"));
        using var invoice = JsonDocument.Parse(connector.Write(Sale with { Payments = [.. methods.Select(m => new Payment(m, 1, null))] }));
        Assert.Equal(mode, invoice.RootElement.GetProperty("PaymentMode").GetInt32());
    }

    [Fact]
    public void Long_names_are_cut_without_leaving_half_a_character()
    {
        using var connector = new PunjabConnector(new Uri("http://127.0.0.1:9"));
        var name = new string('x', 149) + "🍲🍲";
        using var invoice = JsonDocument.Parse(connector.Write(Sale with { Lines = [Sale.Lines[0] with { Name = name, Code = new string('1', 60) }] }));
        var item = invoice.RootElement.GetProperty("Items")[0];
        Assert.Equal((new string('x', 149), 50), (item.GetProperty("ItemName").GetString(), item.GetProperty("ItemCode").GetString()!.Length));
    }

    [Theory]
    [InlineData("100001", "98010000", null)]
    [InlineData("LHR", "98010000", TaxReasons.RegistrationMissing)]
    [InlineData("", "98010000", TaxReasons.RegistrationMissing)]
    [InlineData("100001", "9801", TaxReasons.ClassificationMissing)]
    [InlineData("100001", "9801.200", TaxReasons.ClassificationMissing)]
    [InlineData("100001", null, TaxReasons.ClassificationMissing)]
    public void Numbers_that_the_authority_cannot_know_are_noticed_before_sending(string registration, string? classification, string? gap)
    {
        using var connector = new PunjabConnector(new Uri("http://127.0.0.1:9"));
        Assert.Equal(gap, connector.FindGap(Sale with { Registration = registration, Lines = [Sale.Lines[0], Sale.Lines[1] with { Classification = classification }] }));
    }

    [Theory]
    [InlineData("""{"InvoiceNumber":"9000052011142444901","Code":"100","Response":"ok","Errors":null}""", TaxStatus.Issued, "9000052011142444901")]
    [InlineData("""{"InvoiceNumber":90000520191112000369,"Response":"Invoice received successfully","Code":"100"}""", TaxStatus.Issued, "90000520191112000369")]
    [InlineData("""{"InvoiceNumber":"9000052011142444901","Code":100}""", TaxStatus.Issued, "9000052011142444901")]
    [InlineData("""  "{\"InvoiceNumber\":90000520191112000369,\"Code\":\"100\"}"  """, TaxStatus.Issued, "90000520191112000369")]
    [InlineData("""{"InvoiceNumber":"126983DJCN820607","Code":"100","Response":"ok","Errors":null}""", TaxStatus.Issued, "126983DJCN820607")]
    [InlineData("""{"InvoiceNumber":"NotAvailable","Code":"100"}""", TaxStatus.Uncertain, TaxReasons.AnswerUnclear)]
    [InlineData("""{"InvoiceNumber":"Not Available","Code":"402","Response":"Wrong POSID","Errors":"POSID"}""", TaxStatus.Rejected, "Wrong POSID POSID (402)")]
    [InlineData("""{"InvoiceNumber":null,"Code":"500","Response":null,"Errors":null}""", TaxStatus.Rejected, "500")]
    [InlineData("""{"InvoiceNumber":"9000052011142444901","Code":"402","Response":"Wrong"}""", TaxStatus.Uncertain, TaxReasons.AnswerUnclear)]
    [InlineData("""{"InvoiceNumber":"Not Available","Code":"100"}""", TaxStatus.Uncertain, TaxReasons.AnswerUnclear)]
    [InlineData("""{"Message":"An error has occurred."}""", TaxStatus.Uncertain, TaxReasons.AnswerUnclear)]
    [InlineData("""["Service is responding"]""", TaxStatus.Uncertain, TaxReasons.AnswerUnclear)]
    [InlineData("<html>Internal error</html>", TaxStatus.Uncertain, TaxReasons.AnswerUnclear)]
    [InlineData("", TaxStatus.Uncertain, TaxReasons.AnswerUnclear)]
    [InlineData("null", TaxStatus.Uncertain, TaxReasons.AnswerUnclear)]
    [InlineData("\"half", TaxStatus.Uncertain, TaxReasons.AnswerUnclear)]
    public async Task Every_answer_has_one_meaning_and_a_doubtful_one_is_uncertain(string answer, TaxStatus status, string numberOrMessage)
    {
        await using var service = await PunjabSimulator.StartAsync();
        (service.Next, service.Nonsense) = (PunjabSimulator.Behaviour.Babble, answer);
        using var connector = new PunjabConnector(service.Address);

        var reply = await connector.SendAsync(connector.Write(Sale), Cancel);
        Assert.Equal((status, numberOrMessage, answer), (reply.Result.Status, reply.Result.TaxNumber ?? reply.Result.Message, reply.Text));
        Assert.Equal(status == TaxStatus.Issued, reply.Result.QrContent?.EndsWith($"PRAInvNo={numberOrMessage}", StringComparison.Ordinal) == true);
    }

    [Fact]
    public async Task An_accepted_and_a_refused_invoice_get_their_status()
    {
        await using var service = await PunjabSimulator.StartAsync();
        using var connector = new PunjabConnector(service.Address);
        Assert.True(await connector.IsReadyAsync(Cancel));
        Assert.Equal((TaxStatus.Issued, "9000052011142444901"), StatusAndNumber(await connector.SendAsync(connector.Write(Sale), Cancel)));
        Assert.Equal((TaxStatus.Issued, "9000052011142444902"), StatusAndNumber(await connector.SendAsync(connector.Write(Return), Cancel)));

        service.Next = PunjabSimulator.Behaviour.Refuse;
        Assert.Equal(new TaxResult(TaxStatus.Rejected, null, null, "Wrong POSID (401)"), (await connector.SendAsync(connector.Write(Sale), Cancel)).Result);
        Assert.Equal(3, service.Received.Length);
    }

    [Fact]
    public async Task A_connection_that_closes_after_sending_is_uncertain_and_the_invoice_goes_out_only_once()
    {
        await using var service = await PunjabSimulator.StartAsync();
        using var connector = new PunjabConnector(service.Address);
        Assert.Equal(TaxStatus.Issued, (await connector.SendAsync(connector.Write(Sale), Cancel)).Result.Status);

        service.Next = PunjabSimulator.Behaviour.HangUp;
        for (var i = 1; i <= 5; i++)
        {
            var reply = await connector.SendAsync(connector.Write(Return), Cancel);
            Assert.Equal(new TaxReply(new TaxResult(TaxStatus.Uncertain, null, null, TaxReasons.NoAnswer), null), reply);
            Assert.Equal(1 + i, service.Received.Length);
        }
    }

    [Fact]
    public async Task A_service_that_is_off_certainly_got_nothing()
    {
        Uri address;
        await using (var service = await PunjabSimulator.StartAsync())
        {
            address = service.Address;
            using var working = new PunjabConnector(address);
            service.IsWorking = false;
            Assert.False(await working.IsReadyAsync(Cancel));

            // Another program that uses the same port.
            (service.IsWorking, service.Greeting) = (true, "Welcome");
            Assert.False(await working.IsReadyAsync(Cancel));
        }

        using var connector = new PunjabConnector(address);
        Assert.False(await connector.IsReadyAsync(Cancel));
        Assert.Equal(new TaxReply(new TaxResult(TaxStatus.Pending, null, null, TaxReasons.ServiceOff), null), await connector.SendAsync(connector.Write(Sale), Cancel));
    }

    [Theory]
    [InlineData("9000052011142444901", true)]
    [InlineData("90000520191112000369", true)]
    [InlineData("126983DJCN820607", true)]
    [InlineData("126983djcn820607", true)]
    [InlineData("NotAvailable", false)]
    [InlineData("LHR-1-000001", false)]
    [InlineData("100001", false)]
    [InlineData("۹۰۰۰۰۵۲۰۱۱۱۴۲۴۴۴۹۰۱", false)]
    [InlineData("9000052011142444901&x=1", false)]
    [InlineData("", false)]
    public void A_typed_number_is_only_accepted_if_it_can_be_one_of_the_authority(string text, bool isNumber)
    {
        using var connector = new PunjabConnector(new Uri("http://127.0.0.1:9"));
        var result = connector.Recognise(text);
        Assert.Equal(isNumber, result is not null);

        // The authority writes capital letters, and people type what is easier.
        var number = text.ToUpperInvariant();
        if (result is not null) Assert.Equal((TaxStatus.Issued, number, true), (result.Status, result.TaxNumber, result.QrContent!.EndsWith($"PRAInvNo={number}", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("http://192.168.1.20:80")]
    [InlineData("https://example.com")]
    public void Invoices_never_go_to_another_computer(string address) =>
        Assert.Throws<ArgumentException>(() => new PunjabConnector(new Uri(address)));

    [Fact]
    public async Task A_service_that_points_to_another_address_is_not_followed()
    {
        await using var other = await PunjabSimulator.StartAsync();
        await using var service = await RedirectingService.StartAsync(other.Address);
        using var connector = new PunjabConnector(service.Address);
        Assert.Equal(TaxStatus.Uncertain, (await connector.SendAsync(connector.Write(Sale), Cancel)).Result.Status);
        Assert.Empty(other.Received);
    }

    private static (TaxStatus Status, string? Number) StatusAndNumber(TaxReply reply) => (reply.Result.Status, reply.Result.TaxNumber);
}
