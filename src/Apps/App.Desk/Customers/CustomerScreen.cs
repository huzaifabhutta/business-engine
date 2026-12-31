using App.Desk.Parts;
using App.Desk.Payments;
using App.Desk.Words;
using Engine.Contracts.Customers;
using Engine.Contracts.Sales;

namespace App.Desk.Customers;

/// <summary>What one customer bought, paid and still owes.</summary>
internal sealed class CustomerScreen : DeskScreen
{
    private static readonly PaymentMethod[] Methods =
        [PaymentMethod.Cash, PaymentMethod.Card, PaymentMethod.Raast, PaymentMethod.Wallet, PaymentMethod.BankTransfer, PaymentMethod.Cheque];

    private readonly Desk _desk;
    private readonly DeskWords _words;
    private readonly Guid _contactId;
    private readonly Func<Task> _back;
    private readonly ListPart _list;
    private readonly List<AccountEntry> _entries = [];
    private CustomerSummary? _customer;
    private string? _next;
    private int _asked;

    /// <param name="desk">The app.</param>
    /// <param name="contactId">The customer.</param>
    /// <param name="back">Back to where the customer was found.</param>
    public CustomerScreen(Desk desk, Guid contactId, Func<Task> back)
    {
        (_desk, _words, _contactId, _back) = (desk, desk.Words, contactId, back);
        _list = new ListPart(_words["customers.entry"], row => PrintAgainAsync((Guid)row.Subject!)) { Shape = ListShape.Wide, WhenEmpty = _words["customers.no-entries"] };
    }

    public override string Title => _customer?.Name ?? _words["customers"];

    public override IReadOnlyList<Part> Parts => _customer is null ? [] : [_list];

    public override IReadOnlyList<Fact> Facts => _customer is not { } customer ? [] :
    [
        .. customer.Phone is { } phone ? [new(_words["customers.phone"], phone)] : Array.Empty<Fact>(),
        new(_words[customer.Balance < 0 ? "customers.in-credit" : "customers.balance"], _words.Rupees(decimal.Abs(customer.Balance)), FactKind.Large),
        new(_words["customers.limit"], customer.CreditLimit is { } limit ? _words.Rupees(limit) : "–"),
        new(_words["customers.orders"], $"{customer.SaleCount}"),
    ];

    public override IReadOnlyList<DeskAction> Actions => _customer is null ? [] :
    [
        new(_words["customers.pay"], DeskKey.F5, TakePaymentAsync) { IsMain = true },
        .. _next is null ? Array.Empty<DeskAction>() : [new(_words["activity.older"], DeskKey.F6, ReadOlderAsync)],
    ];

    internal override Func<Task> Back => _back;

    internal override Task OpenAsync() => ReadAsync();

    internal override Task UpdateAsync(string? type) =>
        type is null || type.Split('.')[0] is "contact" or "customer" or "sale" or "invoice" ? ReadAsync() : Task.CompletedTask;

    private async Task ReadAsync()
    {
        var turn = ++_asked;
        var account = await _desk.Client.AskAsync(new ReadCustomer(_contactId, null), _desk.Session).ConfigureAwait(true);
        if (turn != _asked) return;
        _entries.Clear();
        Show(account);
    }

    private async Task ReadOlderAsync()
    {
        var turn = ++_asked;
        var account = await _desk.Client.AskAsync(new ReadCustomer(_contactId, _next), _desk.Session).ConfigureAwait(true);
        if (turn == _asked) Show(account);
    }

    private void Show(CustomerAccount account)
    {
        (_customer, _next) = (account.Customer, account.Next);
        _entries.AddRange(account.Entries);
        _list.Fill(_entries.Select(e => new Row(Join(_words[$"customers.{e.Kind}"], e.InvoiceNumber ?? (e.Method is { } method ? _words[$"method.{method}"] : null), e.Reference))
        {
            Subject = e.EntryId,
            Detail = DeskWords.DayAndTime(TimeZoneInfo.ConvertTime(e.At, _desk.Time.LocalTimeZone).DateTime),
            Middle = $"{_words["customers.balance"]} {_words.Rupees(e.Balance)}",
            Value = _words.Rupees(e.Amount),
        }));
        Refresh();
    }

    private Task TakePaymentAsync()
    {
        var (paymentId, balance) = (_desk.Client.CreateId(), _customer!.Balance);
        var amount = new TextPart(_words["customers.amount"], balance > 0 ? Amounts.Write(balance) : string.Empty) { IsLeftToRight = true, HasPad = true, Longest = 15 };
        var methods = new ListPart(_words["column.PaymentMethod"]) { Shape = ListShape.Tabs };
        methods.Fill(Methods.Select(m => new Row(_words[$"method.{m}"]) { Subject = m }));
        var reference = new TextPart(_words["pay.reference"]) { Hint = _words["customers.reference-hint"], IsLeftToRight = true, Longest = 60 };
        var form = new DeskForm(_words["customers.pay"], amount, methods, reference);
        form.Do = [new(_words["customers.pay"], DeskKey.Enter, SendAsync, () => Amounts.Read(amount.Text) > 0) { IsMain = true, IsPay = true }];
        amount.Typed = ShowBalance;
        ShowBalance();
        _desk.Open(form);
        return Task.CompletedTask;

        void ShowBalance()
        {
            form.Say(
                new(_words["customers.balance"], _words.Rupees(balance)),
                new(_words["customers.afterwards"], Amounts.Read(amount.Text) is > 0 and var typed ? _words.Rupees(balance - typed) : "–", FactKind.Figure));
            form.Update();
        }

        async Task SendAsync()
        {
            var payment = new Payment((PaymentMethod)methods.Chosen!.Subject!, Amounts.Read(amount.Text)!.Value, reference.Trimmed.Length > 0 ? reference.Trimmed : null);
            await _desk.Client.SendAsync(new ReceiveCustomerPayment(_contactId, payment) { PaymentId = paymentId }, _desk.Session).ConfigureAwait(true);
            _desk.Close(form);
            _desk.Say(_words["customers.paid"]);
            await _desk.GoAsync(new SlipScreen(_desk, paymentId, GoBackAsync)).ConfigureAwait(true);
        }
    }

    /// <summary>Without a printer it would be counted as a copy although nobody gets one.</summary>
    private async Task PrintAgainAsync(Guid entryId)
    {
        var isPayment = _entries.Any(e => e.EntryId == entryId && e.Kind == AccountEntryKind.Payment);
        if (await ReceiptScreen.FindPrinterAsync(_desk).ConfigureAwait(true) is null) _desk.Say(_words["desk.no-printer"], isBad: true);
        else await _desk.GoAsync(isPayment ? new SlipScreen(_desk, entryId, GoBackAsync) : new ReceiptScreen(_desk, entryId, 0, null, GoBackAsync)).ConfigureAwait(true);
    }

    private Task GoBackAsync() => _desk.GoAsync(this);

    private static string Join(params string?[] texts) => string.Join(" · ", texts.Where(t => !string.IsNullOrEmpty(t)));
}
