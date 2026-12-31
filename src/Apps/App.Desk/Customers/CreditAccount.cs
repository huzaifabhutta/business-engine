using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Customers;
using Engine.Contracts.Sales;

namespace App.Desk.Customers;

/// <summary>Somebody known pays later: all of a bill, or what is left after some cash.</summary>
internal sealed class CreditAccount
{
    private readonly Desk _desk;
    private readonly DeskWords _words;
    private readonly ContactSearch _search;
    private readonly ListPart _chosen;
    private readonly TextPart _cash;
    private Guid? _known;
    private CustomerSummary? _customer;

    /// <param name="desk">The app.</param>
    /// <param name="contactId">Whom the order is for, or null if nobody knows.</param>
    public CreditAccount(Desk desk, Guid? contactId)
    {
        (_desk, _words, _known) = (desk, desk.Words, contactId);
        _search = new ContactSearch(desk, _words["customers.find"], contact => ReadAsync(contact!.ContactId));
        _chosen = new ListPart(_words["customers.change"], _ => ForgetAsync());
        _cash = new TextPart(_words["pay.account-cash"]) { Hint = _words["pay.account-cash-hint"], IsLeftToRight = true, HasPad = true, Longest = 15, Typed = () => Changed(null) };
    }

    /// <summary>Draws the screen again, and goes to a part if one is given.</summary>
    public Action<Part?> Changed { get; set; } = _ => { };

    public Guid? ContactId => _customer?.ContactId;

    public IReadOnlyList<Part> Parts => _customer is null ? [_search.Field, _search.Found] : [_cash, _chosen];

    /// <summary>The customer of the order is found at once.</summary>
    public Task OpenAsync() => _customer is null && _known is { } known ? ReadAsync(known) : Task.CompletedTask;

    /// <summary>What there is to know before anyone charges it.</summary>
    /// <param name="due">What is still to be paid.</param>
    public IReadOnlyList<Fact> FactsFor(decimal due)
    {
        if (_customer is not { } customer) return [new(_words["pay.to-pay"], _words.Rupees(due), FactKind.Figure)];
        var later = LaterOf(due);
        return
        [
            new(customer.Name, customer.Phone ?? string.Empty),
            new(_words["customers.balance"], _words.Rupees(customer.Balance)),
            new(_words["customers.available"], Left is { } left ? _words.Rupees(Math.Max(0, left)) : "–"),
            new(_words["customers.on-account"], later is { } amount ? _words.Rupees(amount) : "–", FactKind.Figure),
            .. Left is null ? [new(string.Empty, _words["customers.no-credit"], FactKind.Warning)]
                : later > Left ? [new(string.Empty, _words["customers.over-limit"], FactKind.Warning)] : Array.Empty<Fact>(),
        ];
    }

    /// <summary>What is charged to the account, or null if the cash is not an amount below what is due.</summary>
    public decimal? LaterOf(decimal due) => Cash is >= 0 and var cash && cash < due ? due - cash : null;

    /// <summary>The site decides. This only keeps a button away that would be refused.</summary>
    public bool CanCharge(decimal due) => LaterOf(due) is { } later && later <= Left;

    public Payment[] PaymentsOf(decimal due)
    {
        var credit = new Payment(PaymentMethod.CustomerCredit, LaterOf(due)!.Value, null);
        return Cash > 0 ? [new(PaymentMethod.Cash, Cash.Value, null), credit] : [credit];
    }

    private decimal? Cash => _cash.Trimmed.Length == 0 ? 0 : Amounts.Read(_cash.Text);

    /// <summary>How much more they may owe, or null without a limit.</summary>
    private decimal? Left => _customer?.CreditLimit - _customer?.Balance;

    private async Task ReadAsync(Guid contactId)
    {
        _customer = (await _desk.Client.AskAsync(new ReadCustomer(contactId, null), _desk.Session).ConfigureAwait(true)).Customer;
        _chosen.Fill([new Row(_words["customers.change"]) { Subject = contactId }]);
        Changed(_cash);
    }

    private Task ForgetAsync()
    {
        (_customer, _known) = (null, null);
        Changed(_search.Field);
        return Task.CompletedTask;
    }
}
