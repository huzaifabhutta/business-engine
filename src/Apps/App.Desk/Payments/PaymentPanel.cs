using App.Desk.Customers;
using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;

namespace App.Desk.Payments;

/// <summary>
/// Takes money for any kind of business. What is owed in cash and digitally is known before anyone chooses, because the tax can depend
/// on it. The engine works out both totals. This only divides them.
/// </summary>
internal sealed class PaymentPanel
{
    private const int MostShares = 20;
    private static readonly PaymentMethod[] Digital = [PaymentMethod.Card, PaymentMethod.Raast, PaymentMethod.Wallet];
    private static readonly decimal[] Notes = [5_000, 1_000, 500, 100];
    private readonly DeskWords _words;
    private readonly BillTotals _totals;
    private readonly IReadOnlyList<Payment> _advances;
    private readonly bool _canTake;
    private readonly Func<IReadOnlyList<Payment>, decimal, Guid?, Task> _finish;
    private readonly Action<Part?> _changed;
    private readonly Func<IReadOnlyList<Payment>, Task>? _print;
    private readonly OrderInvoice? _invoice;
    private readonly CreditAccount? _credit;
    private readonly ListPart _modes;
    private readonly TextPart _received;
    private readonly ListPart _notes;
    private readonly ListPart _methods;
    private readonly TextPart _reference;
    private readonly CountPart _count;
    private readonly List<PaymentShare> _shares = [];

    // Nothing is chosen at first, so that one key too many never takes money.
    private PaymentMode? _mode;

    /// <param name="words">All words.</param>
    /// <param name="price">What the engine says is owed.</param>
    /// <param name="advances">What was already paid.</param>
    /// <param name="canTake">Whether this computer may take payments.</param>
    /// <param name="finish">Gets the payments, the change to give back, and who pays later.</param>
    /// <param name="changed">Draws it again, and goes to a part if one is given.</param>
    /// <param name="print">Prints the invoice before the money is there. It gets the payments that the customer plans.</param>
    /// <param name="invoice">The invoice that was printed before, or null.</param>
    /// <param name="credit">Finds who pays later, or null where nobody can.</param>
    public PaymentPanel(
        DeskWords words, SalePrice price, IReadOnlyList<Payment> advances, bool canTake, Func<IReadOnlyList<Payment>, decimal, Guid?, Task> finish, Action<Part?> changed,
        Func<IReadOnlyList<Payment>, Task>? print = null, OrderInvoice? invoice = null, CreditAccount? credit = null)
    {
        (_print, _invoice, _credit) = (print, invoice, credit);
        if (credit is not null) credit.Changed = changed;
        (_words, _totals, _advances, _canTake, _finish, _changed) = (words, new BillTotals(price, advances), advances, canTake, finish, changed);
        _modes = new ListPart(words["pay"], row => ChooseAsync((PaymentMode)row.Subject!)) { Shape = ListShape.Totals };
        RenderModes();

        _received = new TextPart(words["pay.received"]) { Hint = words["pay.received-hint"], IsLeftToRight = true, HasPad = true, Longest = 15, Typed = () => changed(null) };
        _notes = new ListPart(words["desk.notes"], TakeNote) { Shape = ListShape.Notes, OpensWith = DeskKey.Space };
        _notes.Fill(
        [
            .. Notes.Select(n => new Row(words.Rupees(n)) { Subject = n, Worth = n }),
            new Row(words["pay.exact"]) { Subject = "exact", Value = words.Rupees(_totals.DueFor(PaymentMethod.Cash)) },
        ]);

        _methods = new ListPart(words["column.PaymentMethod"]) { Shape = ListShape.Tabs };
        _methods.Fill(Digital.Select(m => new Row(words[$"method.{m}"]) { Subject = m }));
        _reference = new TextPart(words["pay.reference"]) { Hint = words["pay.reference-hint"], IsLeftToRight = true, Longest = 60 };

        _count = new CountPart(words["pay.how-many"], 2) { Typed = Divide };
        if (canTake && invoice is not null) Plan([.. invoice.Payments.Skip(advances.Count)]);
        Divide();
    }

    public IReadOnlyList<Part> Parts => !_canTake ? [] : _mode switch
    {
        PaymentMode.Cash => [_received, _notes, _modes],
        PaymentMode.Digital => [_methods, _reference, _modes],
        PaymentMode.Account => [.. _credit!.Parts, _modes],
        null => [_modes],
        _ => [_count, .. _shares.SelectMany(s => new Part[] { s.Amount, s.Method }), _modes],
    };

    public IReadOnlyList<Fact> Facts
    {
        get
        {
            if (!_canTake)
            {
                return [.. _modes.Rows.Select(m => new Fact(m.Title, $"{m.Value} ({m.Detail})")), new(string.Empty, _words["pay.not-here"], FactKind.Hint)];
            }

            return _mode switch
            {
                PaymentMode.Cash =>
                [
                    .. Replacement,
                    new(_words["pay.to-pay"], _words.Rupees(Due), FactKind.Figure),
                    new(_received.Label, _received.Trimmed.Length == 0 ? _words["pay.exact"] : Amounts.Read(_received.Text) is { } received ? _words.Rupees(received) : "–", FactKind.Figure),
                    new(_words["pay.change"], Change is >= 0 and var change ? _words.Rupees(change) : "–", FactKind.Figure),
                ],
                PaymentMode.Digital => [.. Replacement, new(_words["pay.total"], _words.Rupees(Due), FactKind.Figure)],
                PaymentMode.Account => [.. Replacement, .. _credit!.FactsFor(Due)],
                null => [new(string.Empty, _words["pay.choose"], FactKind.Figure)],
                _ => [.. Replacement, new(_words["pay.total"], _words.Rupees(Due), FactKind.Figure), new(string.Empty, _words["pay.mixed-hint"], FactKind.Hint)],
            };
        }
    }

    public IReadOnlyList<DeskAction> Actions => !_canTake ? [] :
    [
        .. _mode is null
            ? Array.Empty<DeskAction>()
            : [new(PayWords, DeskKey.Enter, PayAsync, CanPay) { IsMain = true, IsPay = true }],
        .. _print is null || _mode is null or PaymentMode.Account || Due == 0
            ? Array.Empty<DeskAction>()
            : [new(_words["pay.print-invoice"], DeskKey.ControlP, () => _print([.. _advances, .. Payments]), () => _mode == PaymentMode.Cash || CanPay()) { IsMain = true }],
        new(_words["pay.cash"], DeskKey.F5, () => ChooseAsync(PaymentMode.Cash)) { IsKeyOnly = true },
        new(_words["pay.digital"], DeskKey.F6, () => ChooseAsync(PaymentMode.Digital)) { IsKeyOnly = true },
        new(_words["pay.shares"], DeskKey.F7, () => ChooseAsync(PaymentMode.Shares)),
        .. _credit is null ? Array.Empty<DeskAction>() : [new(_words["pay.account"], DeskKey.ControlU, () => ChooseAsync(PaymentMode.Account))],
    ];

    /// <summary>The tax can be another one than on the printed invoice.</summary>
    private Fact[] Replacement =>
        _invoice is not null && Due + _totals.Paid != _invoice.Total ? [new(string.Empty, _words["pay.invoice-replaced"], FactKind.Warning)] : [];

    private string PayWords => _mode switch
    {
        PaymentMode.Shares => _words["pay.finish"],
        PaymentMode.Account => _credit!.LaterOf(Due) is { } later ? _words["pay.account-charge", ("amount", _words.Rupees(later))] : _words["pay.account"],
        _ => _words["pay.take", ("amount", _words.Rupees(Due))],
    };

    /// <summary>What is still to be paid after the advance payments.</summary>
    private decimal Due => _mode switch
    {
        PaymentMode.Cash => _totals.DueFor(PaymentMethod.Cash),
        PaymentMode.Digital => _totals.DueFor(PaymentMethod.Card),
        PaymentMode.Account => _totals.DueFor(PaymentMethod.CustomerCredit),
        _ => _totals.DueFor([.. _shares.Select(s => s.Chosen)]),
    };

    private decimal? Change => _received.Trimmed.Length == 0 ? 0 : Amounts.Read(_received.Text) - Due;

    /// <summary>The customer said how they pay.</summary>
    public async Task ChooseAsync(PaymentMode mode)
    {
        _mode = mode;
        RenderModes();
        _modes.Choose(r => r.Subject is PaymentMode one && one == mode);
        _changed(Parts[0]);
        if (mode == PaymentMode.Account) await _credit!.OpenAsync().ConfigureAwait(true);
    }

    private void RenderModes()
    {
        _modes.Fill(
        [
            Mode(PaymentMode.Cash, DeskKey.F5, "pay.cash", PaymentMethod.Cash),
            Mode(PaymentMode.Digital, DeskKey.F6, "pay.digital", PaymentMethod.Card),
        ]);

        Row Mode(PaymentMode mode, DeskKey key, string name, PaymentMethod method) => new(_words[name])
        {
            Subject = mode,
            Key = key,
            IsFaint = _mode is not null && _mode != mode,
            Value = _words.Rupees(_totals.DueFor(method)),
            Detail = _words["pay.tax", ("amount", _words.Rupees(_totals.For(method).Tax))],
        };
    }

    private bool CanPay() => _mode switch
    {
        PaymentMode.Cash => Change >= 0,
        PaymentMode.Digital => true,
        PaymentMode.Account => _credit!.CanCharge(Due),
        _ => _count.Value == _shares.Count && _shares.All(s => s.Value > 0) && _shares.Sum(s => s.Value) == Due,
    };

    private Payment[] Payments => _mode switch
    {
        _ when Due == 0 => [],
        PaymentMode.Cash => [new(PaymentMethod.Cash, Due, null)],
        PaymentMode.Digital => [new((PaymentMethod)_methods.Chosen!.Subject!, Due, _reference.Trimmed.Length > 0 ? _reference.Trimmed : null)],
        PaymentMode.Account => _credit!.PaymentsOf(Due),
        _ => [.. _shares.Select(s => new Payment(s.Chosen, s.Value!.Value, null))],
    };

    private Task PayAsync() => _finish([.. _advances, .. Payments], _mode == PaymentMode.Cash ? Change!.Value : 0, _mode == PaymentMode.Account ? _credit!.ContactId : null);

    /// <summary>Each note comes on top of those before, as the customer puts them down.</summary>
    private Task TakeNote(Row row)
    {
        _received.Text = Amounts.Write(row.Worth is { } note ? (Amounts.Read(_received.Text) ?? 0) + note : Due);
        return Task.CompletedTask;
    }

    /// <summary>Most customers pay the way they said when the invoice was printed.</summary>
    private void Plan(Payment[] planned)
    {
        if (planned.Length == 0) return;
        _mode = planned.Length > 1 ? PaymentMode.Shares : planned[0].Method == PaymentMethod.Cash ? PaymentMode.Cash : PaymentMode.Digital;
        _methods.Choose(r => r.Subject is PaymentMethod method && method == planned[0].Method);
        RenderModes();
        _modes.Choose(r => r.Subject is PaymentMode mode && mode == _mode);
        if (_mode != PaymentMode.Shares) return;
        _count.Text = $"{planned.Length}";
        Divide();
        for (var i = 0; i < planned.Length; i++) _shares[i].Plan(planned[i]);
    }

    /// <summary>One bill with several payments. Amounts that nobody typed share what is left, so they always add up.</summary>
    private void Divide()
    {
        if (_count.Value is >= 2 and <= MostShares and var count)
        {
            while (_shares.Count < count) _shares.Add(new PaymentShare(_words, _shares.Count + 1, [PaymentMethod.Cash, .. Digital], Divide));
            if (_shares.Count > count) _shares.RemoveRange((int)count, _shares.Count - (int)count);
        }

        PaymentShare[] open = [.. _shares.Where(s => s.IsOpen)];
        var left = _totals.DueFor([.. _shares.Select(s => s.Chosen)]) - _shares.Where(s => !s.IsOpen).Sum(s => s.Value ?? 0);
        var equal = Amounts.ShareEqually(Math.Max(left, 0), Math.Max(open.Length, 1));
        for (var i = 0; i < open.Length; i++) open[i].Fill(equal[i]);
        _changed(null);
    }
}
