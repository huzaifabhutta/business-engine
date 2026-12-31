using System.Diagnostics;
using Engine.Contracts.Activity;
using Engine.Contracts.Cash;
using Engine.Contracts.Commands;
using Engine.Contracts.Customers;
using Engine.Contracts.Orders;
using Engine.Contracts.Queries;
using Engine.Contracts.Receipts;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Customers;

/// <summary>Buying on credit, paying later, and what the customer and the owner can read about it.</summary>
public sealed class CustomerAccountTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task A_payment_lowers_the_balance_is_in_the_drawer_and_gets_a_slip(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.CustomerCredit, 2_204))));
        var payment = Guid.NewGuid();
        till.Site.Time.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(1_204, await till.SendAsync(new ReceiveCustomerPayment(till.Customer, Till.Pay(PaymentMethod.Cash, 1_000)) { PaymentId = payment }));
        Assert.Equal("credit.payment-exists", await till.RefusalAsync(new ReceiveCustomerPayment(till.Customer, Till.Pay(PaymentMethod.Cash, 1_000)) { PaymentId = payment }));

        var move = Assert.Single((await till.Site.AskAsync(new ReadOpenDay())).Moves);
        Assert.Equal((till.Site.Device, CashMoveKind.PaidIn, 1_000m, true), (move.HolderId, move.Kind, move.Amount, move.IsAccountPayment));

        // A later payment does not change what the slip of this one says.
        till.Site.Time.Now += TimeSpan.FromMinutes(5);
        await till.SendAsync(new ReceiveCustomerPayment(till.Customer, new Payment(PaymentMethod.Raast, 204, "R-7")));
        var slip = await till.SendAsync(new IssuePaymentSlip(payment, ReceiptMedium.Paper));
        Assert.Equal(("Bilal", 1_000m, 1_204m, PaymentMethod.Cash, 1, false), (slip.CustomerName, slip.Amount, slip.Balance, slip.Method, slip.CopyNumber, slip.IsDuplicate));
        Assert.Equal("Payment received", slip.Labels["AccountPayment"]);
        Assert.True((await till.SendAsync(new IssuePaymentSlip(payment, ReceiptMedium.Paper))).IsDuplicate);
        Assert.Equal("credit.payment-unknown", await till.RefusalAsync(new IssuePaymentSlip(Guid.NewGuid(), ReceiptMedium.Paper)));

        till.Site.Role = StaffRole.Operator;
        till.Site.Time.Now += TimeSpan.FromDays(1);
        Assert.Equal("permission.missing", await till.RefusalAsync(new IssuePaymentSlip(payment, ReceiptMedium.Paper)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Only_who_has_a_limit_buys_on_credit_and_only_up_to_it(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var stranger = Guid.NewGuid();
        await till.SendAsync(new SaveContact(stranger, "Usman Traders", "0321 1111111"));
        var sale = till.Example(Till.Pay(PaymentMethod.CustomerCredit, 2_204)) with { ContactId = stranger };
        Assert.Equal("credit.not-allowed", await till.RefusalAsync(new CompleteSale(sale)));

        till.Site.Role = StaffRole.Operator;
        Assert.Equal("permission.missing", await till.RefusalAsync(new SetCreditLimit(stranger, 5_000)));
        till.Site.Role = StaffRole.Manager;
        Assert.Equal("credit.limit-invalid", await till.RefusalAsync(new SetCreditLimit(stranger, -1)));
        Assert.Equal("credit.customer-missing", await till.RefusalAsync(new SetCreditLimit(Guid.NewGuid(), 5_000)));
        await till.SendAsync(new SetCreditLimit(stranger, 2_204));

        // Whoever corrects the phone number does not change the limit.
        till.Site.Role = StaffRole.Operator;
        await till.SendAsync(new SaveContact(stranger, "Usman Traders", "0321 2222222"));
        await till.SendAsync(new CompleteSale(sale));
        Assert.Equal("credit.limit-exceeded", await till.RefusalAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.CustomerCredit, 2_204)) with { ContactId = stranger })));
        var account = await till.Site.AskAsync(new ReadCustomer(stranger, null));
        Assert.Equal((2_204m, 2_204m, "0321 2222222"), (account.Customer.Balance, account.Customer.CreditLimit, account.Customer.Phone));

        till.Site.Role = StaffRole.Manager;
        await till.SendAsync(new SetCreditLimit(stranger, null));
        var log = (await till.Site.AskAsync(new SearchActivity(Today, Today) { Actions = ["customer.limit-changed"] })).Entries;
        Assert.Equal("Usman Traders", log[0].Subject);
        var fact = Assert.Single(log[0].Facts);
        Assert.Equal(("limit", "2204.00", null), (fact.Name, fact.Before, fact.Now));
    }

    [Theory]
    [OnEachDatabase]
    public async Task The_account_shows_everything_that_was_bought_paid_and_given_back(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var onCredit = till.Example(Till.Pay(PaymentMethod.Cash, 2_000), Till.Pay(PaymentMethod.CustomerCredit, 204));
        await SendLaterAsync(new CompleteSale(onCredit));
        await SendLaterAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        await SendLaterAsync(new ReceiveCustomerPayment(till.Customer, new Payment(PaymentMethod.Raast, 104, "R-1")));
        ReturnLine[] lines = [new(onCredit.Lines[1].LineId, 1, true)];
        var price = (await till.Site.AskAsync(new PriceReturn(onCredit.SaleId, lines))).Total;
        await SendLaterAsync(new ReturnGoods(new ReturnDraft(Guid.NewGuid(), onCredit.SaleId, lines, [Till.Pay(PaymentMethod.CustomerCredit, price)], "Burnt")));

        // Nobody asked who this one was.
        await SendLaterAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204)) with { ContactId = null }));

        var account = await till.Site.AskAsync(new ReadCustomer(till.Customer, null));
        Assert.Equal(
            [
                (AccountEntryKind.Return, -price, -price, 100 - price), (AccountEntryKind.Payment, 104, -104, 100),
                (AccountEntryKind.Sale, 2_204, 0, 204), (AccountEntryKind.Sale, 2_204, 204, 204),
            ],
            account.Entries.Select(e => (e.Kind, e.Amount, e.Change, e.Balance)));
        Assert.Equal((PaymentMethod.Raast, "R-1", null), (account.Entries[1].Method, account.Entries[1].Reference, account.Entries[1].InvoiceNumber));
        Assert.Equal((2, 100 - price), (account.Customer.SaleCount, account.Customer.Balance));
        Assert.Equal(3_800 - (price / 1.16m), account.Customer.Net);
        Assert.Null(account.Next);
        Assert.Equal("credit.customer-missing", await RefusalAsync(till, new ReadCustomer(Guid.NewGuid(), null)));

        async Task SendLaterAsync<TResult>(ICommand<TResult> command)
        {
            till.Site.Time.Now += TimeSpan.FromMinutes(1);
            await till.SendAsync(command);
        }
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_order_by_phone_and_an_invoice_paid_on_credit_belong_to_the_customer(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var phone = OrderTests.Draft(till) with { Fulfilment = new Fulfilment(FulfilmentMethod.Pickup, till.Customer, null, null) };
        await till.SendAsync(new PlaceOrder(phone));
        await till.SendAsync(new CompleteSale(OrderTests.Sale(phone, Till.Pay(PaymentMethod.Cash, 2_088)) with { ContactId = null }));
        Assert.Equal(1, (await till.Site.AskAsync(new ReadCustomer(till.Customer, null))).Customer.SaleCount);

        // The invoice was printed before anybody knew who would pay it later.
        var table = OrderTests.Draft(till);
        await till.SendAsync(new PlaceOrder(table));
        var invoice = OrderTests.Sale(table, Till.Pay(PaymentMethod.Cash, 2_088)) with { ContactId = null };
        await till.SendAsync(new IssueInvoice(invoice));
        await till.SendAsync(new ReceiveInvoicePayment(invoice.SaleId, [Till.Pay(PaymentMethod.CustomerCredit, 2_088)], Guid.NewGuid()) { ContactId = till.Customer });
        var account = await till.Site.AskAsync(new ReadCustomer(till.Customer, null));
        Assert.Equal((2, 2_088m), (account.Customer.SaleCount, account.Customer.Balance));
        Assert.Equal("Bilal", (await till.SendAsync(new IssueReceipt(invoice.SaleId, ReceiptMedium.Paper))).CustomerName);

        // A cancelled invoice was never bought.
        var other = OrderTests.Draft(till) with { Fulfilment = phone.Fulfilment };
        await till.SendAsync(new PlaceOrder(other));
        var wrong = OrderTests.Sale(other, Till.Pay(PaymentMethod.Cash, 2_088));
        await till.SendAsync(new IssueInvoice(wrong));
        await till.SendAsync(new CancelInvoice(wrong.SaleId, "Wrong order"));
        Assert.Equal((2, 2), await CountAsync());

        async Task<(int Sales, int Entries)> CountAsync()
        {
            var now = await till.Site.AskAsync(new ReadCustomer(till.Customer, null));
            return (now.Customer.SaleCount, now.Entries.Count);
        }
    }

    [Theory]
    [OnEachDatabase]
    public async Task Customers_are_listed_by_name_page_after_page_or_only_those_who_owe(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        for (var i = 0; i < 120; i++) await till.SendAsync(new SaveContact(Guid.NewGuid(), $"Regular {i:000}", $"0300 {i:0000000}"));
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.CustomerCredit, 2_204))));

        var names = new List<string>();
        CustomerPage page;
        Guid? after = null;
        do
        {
            page = await till.Site.AskAsync(new ListCustomers(string.Empty, false, after));
            names.AddRange(page.Customers.Select(c => c.Name));
            after = page.Next;
        }
        while (after is not null);
        Assert.Equal(["Bilal", .. Enumerable.Range(0, 120).Select(i => $"Regular {i:000}")], names);
        Assert.Equal(2_204, page.TotalOwed);

        var owing = Assert.Single((await till.Site.AskAsync(new ListCustomers(string.Empty, true, null))).Customers);
        Assert.Equal((till.Customer, 2_204m, 1, 1_900m, till.Site.Time.Now), (owing.ContactId, owing.Balance, owing.SaleCount, owing.Net, owing.LastSaleAt));
        Assert.Equal(["Regular 042"], (await till.Site.AskAsync(new ListCustomers("0300 0000042", false, null))).Customers.Select(c => c.Name));

        till.Site.Role = StaffRole.Operator;
        Assert.Equal("permission.missing", await RefusalAsync(till, new ListCustomers(string.Empty, false, null)));
    }

    [Theory]
    [OnEachDatabase]
    [Trait("Speed", "Slow")]
    public async Task Customers_and_accounts_are_there_quickly_after_six_years(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.CustomerCredit, 2_204))));
        await FillAsync(till, customers: 20_000, sales: 200_000);

        var regular = (await till.Site.AskAsync(new ListCustomers("Regular 00001", false, null))).Customers[0].ContactId;
        var slowest = TimeSpan.Zero;
        foreach (var ask in new Func<Task>[]
        {
            () => till.Site.AskAsync(new ListCustomers(string.Empty, false, null)), () => till.Site.AskAsync(new ListCustomers(string.Empty, false, regular)),
            () => till.Site.AskAsync(new ListCustomers(string.Empty, true, null)), () => till.Site.AskAsync(new ListCustomers("Regular", false, null)),
            () => till.Site.AskAsync(new ReadCustomer(regular, null)),
        })
        {
            var start = Stopwatch.GetTimestamp();
            await ask();
            if (Stopwatch.GetElapsedTime(start) is var time && time > slowest) slowest = time;
        }

        TestContext.Current.SendDiagnosticMessage($"{kind}: the slowest took {slowest.TotalSeconds:0.00} s");
        Assert.InRange(slowest, TimeSpan.Zero, TimeSpan.FromSeconds(2));
    }

    private static async Task<string> RefusalAsync<TResult>(Till till, IQuery<TResult> query) =>
        (await Assert.ThrowsAsync<CommandRefusedException>(() => till.Site.AskAsync(query))).Code;

    /// <summary>Copies the only sale and the only customer many times. One sale in five was on credit.</summary>
    private static async Task FillAsync(Till till, int customers, int sales)
    {
        var raw = till.Site.Raw;
        var isLite = raw.Kind == DatabaseKind.Sqlite;
        string Id(int group, string number) => isLite
            ? $"'0000000{group}-0000-7000-8000-' || printf('%012X', {number})" : $"('0000000{group}-0000-7000-8000-' || lpad(to_hex({number}), 12, '0'))::uuid";
        string Padded(string number) => isLite ? $"printf('%05d', {number})" : $"lpad(({number})::text, 5, '0')";
        string Numbers(int count) => $"WITH RECURSIVE s(i) AS (SELECT 0 UNION ALL SELECT i + 1 FROM s WHERE i + 1 < {count})";
        await using var connection = await raw.OpenAsync(asOwner: true);
        await using var transaction = await connection.BeginTransactionAsync();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandTimeout = 60;
        command.CommandText =
            $"""
            INSERT INTO contacts (contact_id, business_id, name, phone, search_text)
            {Numbers(customers)} SELECT {Id(1, "s.i")}, c.business_id, 'Regular ' || {Padded("s.i")}, c.phone, 'regular ' || {Padded("s.i")} FROM s, contacts c;

            INSERT INTO documents (document_id, business_id, site_id, kind, contact_id, operator_id, invoice_number, completed_at, business_date, header_json, is_test_mode,
              discount_basis, language, labels_json, discount_paisa, net_paisa, tax_paisa)
            {Numbers(sales)} SELECT {Id(2, "s.i")}, d.business_id, d.site_id, d.kind, {Id(1, $"s.i % {customers}")}, d.operator_id, 'OLD-' || s.i, d.completed_at, d.business_date,
              d.header_json, d.is_test_mode, d.discount_basis, d.language, d.labels_json, d.discount_paisa, d.net_paisa, d.tax_paisa FROM s, documents d;

            INSERT INTO customer_entries (entry_id, business_id, site_id, contact_id, kind, change_paisa, document_id, occurred_at, business_date, user_id)
            {Numbers(sales / 5)} SELECT {Id(3, "s.i")}, e.business_id, e.site_id, {Id(1, $"(s.i * 5) % {customers}")}, e.kind, e.change_paisa, {Id(2, "s.i * 5")}, e.occurred_at,
              e.business_date, e.user_id FROM s, customer_entries e;
            """;
        await command.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
    }
}
