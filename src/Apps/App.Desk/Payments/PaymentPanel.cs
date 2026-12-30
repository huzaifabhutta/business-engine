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
    private const int MostNotes = 5;
    private static readonly PaymentMethod[] Digital = [PaymentMethod.Card, PaymentMethod.Raast, PaymentMethod.Wallet];
    private static readonly decimal[] Notes = [100, 500, 1_000, 5_000];
    private readonly DeskWords _words;
    private readonly SalePrice _price;
    private readonly IReadOnlyList<Payment> _advances;
    private readonly bool _canTake;
    private readonly Func<IReadOnlyList<Payment>, decimal, Task> _finish;
    private readonly Action<Part?> _changed;
    private readonly Func<IReadOnlyList<Payment>, Task>? _print;
    private readonly OrderInvoice? _invoice;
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
    /// <param name="finish">Gets the payments and the change to give back.</param>
    /// <param name="changed">Draws it again, and goes to a part if one is given.</param>
    /// <param name="print">Prints the invoice before the money is there. It gets the payments that the customer plans.</param>
    /// <param name="invoice">The invoice that was printed before, or null.</param>
    public PaymentPanel(
        DeskWords words, SalePrice price, IReadOnlyList<Payment> advances, bool canTake, Func<IReadOnlyList<Payment>, decimal, Task> finish, Action<Part?> changed,
        Func<IReadOnlyList<Payment>, Task>? print = null, OrderInvoice? invoice = null)
    {
        (_print, _invoice) = (print, invoice);
        (_words, _price, _advances, _canTake, _finish, _changed) = (words, price, advances, canTake, finish, changed);
        _modes = new ListPart(words["pay"], row => ChooseAsync((PaymentMode)row.Subject!)) { Shape = ListShape.Tabs };
        RenderModes();

        _received = new TextPart(words["pay.received"]) { Hint = words["pay.received-hint"], IsLeftToRight = true, Longest = 15, Typed = () => changed(null) };
        _notes = new ListPart(words["desk.notes"], row => { _received.Text = Amounts.Write((decimal)row.Subject!); return Task.CompletedTask; })
        {
            Shape = ListShape.Tabs,
            OpensWith = DeskKey.Space,
        };
        _notes.Fill(LikelyNotes(DueFor(PaymentMethod.Cash)).Select(n => new Row(words.Rupees(n)) { Subject = n }));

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
        null => [_modes],
        _ => [_count, .. _shares.SelectMany(s => new Part[] { s.Amount, s.Method }), _modes],
    };

    public IReadOnlyList<Fact> Facts
    {
        get
        {
            if (!_canTake)
            {
                return [.. _modes.Rows.Take(2).Select(m => new Fact(m.Title, $"{m.Value} ({m.Detail})")), new(string.Empty, _words["pay.not-here"], FactKind.Hint)];
            }

            return _mode switch
            {
                PaymentMode.Cash => [.. Replacement, new(_words["pay.change"], Change is >= 0 and var change ? _words.Rupees(change) : "–", FactKind.Large)],
                PaymentMode.Digital => [.. Replacement, new(_words["pay.total"], _words.Rupees(Due), FactKind.Large)],
                null => [],
                _ => [.. Replacement, new(_words["pay.total"], _words.Rupees(Due), FactKind.Large), new(string.Empty, _words["pay.mixed-hint"], FactKind.Hint)],
            };
        }
    }

    public IReadOnlyList<DeskAction> Actions => !_canTake ? [] :
    [
        .. _mode is null
            ? Array.Empty<DeskAction>()
            : [new(_mode == PaymentMode.Shares ? _words["pay.finish"] : _words["pay.take", ("amount", _words.Rupees(Due))], DeskKey.Enter, PayAsync, CanPay) { IsMain = true, IsPay = true }],
        .. _print is null || _mode is null || Due == 0
            ? Array.Empty<DeskAction>()
            : [new(_words["pay.print-invoice"], DeskKey.ControlP, () => _print([.. _advances, .. Payments]), () => _mode == PaymentMode.Cash || CanPay())],
        new(_words["pay.cash"], DeskKey.F5, () => ChooseAsync(PaymentMode.Cash)),
        new(_words["pay.digital"], DeskKey.F6, () => ChooseAsync(PaymentMode.Digital)),
        new(_words["pay.shares"], DeskKey.F7, () => ChooseAsync(PaymentMode.Shares)),
    ];

    /// <summary>The tax can be another one than on the printed invoice.</summary>
    private Fact[] Replacement =>
        _invoice is not null && Due + _advances.Sum(a => a.Amount) != _invoice.Total ? [new(string.Empty, _words["pay.invoice-replaced"], FactKind.Warning)] : [];

    /// <summary>What is still to be paid after the advance payments.</summary>
    private decimal Due => _mode switch
    {
        PaymentMode.Cash => DueFor(PaymentMethod.Cash),
        PaymentMode.Digital => DueFor(PaymentMethod.Card),
        _ => DueFor([.. _shares.Select(s => s.Chosen)]),
    };

    private decimal? Change => _received.Trimmed.Length == 0 ? 0 : Amounts.Read(_received.Text) - Due;

    private SaleTotal TotalFor(params IEnumerable<PaymentMethod> methods) =>
        _advances.Select(a => a.Method).Concat(methods).All(m => m is not PaymentMethod.Cash and not PaymentMethod.CustomerCredit) ? _price.Digital : _price.Cash;

    private decimal DueFor(params PaymentMethod[] methods) => TotalFor(methods).Total - _advances.Sum(a => a.Amount);

    private Task ChooseAsync(PaymentMode mode)
    {
        _mode = mode;
        RenderModes();
        _modes.Choose(r => r.Subject is PaymentMode one && one == mode);
        _changed(Parts[0]);
        return Task.CompletedTask;
    }

    private void RenderModes()
    {
        _modes.Fill(
        [
            Mode(PaymentMode.Cash, "pay.cash", PaymentMethod.Cash), Mode(PaymentMode.Digital, "pay.digital", PaymentMethod.Card),
            new Row(_words["pay.shares"]) { Subject = PaymentMode.Shares, IsOn = _mode == PaymentMode.Shares },
        ]);

        Row Mode(PaymentMode mode, string key, PaymentMethod method) => new(_words[key])
        {
            Subject = mode,
            IsOn = _mode == mode,
            Value = _words.Rupees(DueFor(method)),
            Detail = _words["pay.tax", ("amount", _words.Rupees(TotalFor(method).Tax))],
        };
    }

    private bool CanPay() => _mode switch
    {
        PaymentMode.Cash => Change >= 0,
        PaymentMode.Digital => true,
        _ => _count.Value == _shares.Count && _shares.All(s => s.Value > 0) && _shares.Sum(s => s.Value) == Due,
    };

    private Payment[] Payments => _mode switch
    {
        _ when Due == 0 => [],
        PaymentMode.Cash => [new(PaymentMethod.Cash, Due, null)],
        PaymentMode.Digital => [new((PaymentMethod)_methods.Chosen!.Subject!, Due, _reference.Trimmed.Length > 0 ? _reference.Trimmed : null)],
        _ => [.. _shares.Select(s => new Payment(s.Chosen, s.Value!.Value, null))],
    };

    private Task PayAsync() => _finish([.. _advances, .. Payments], _mode == PaymentMode.Cash ? Change!.Value : 0);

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
        var left = DueFor([.. _shares.Select(s => s.Chosen)]) - _shares.Where(s => !s.IsOpen).Sum(s => s.Value ?? 0);
        var equal = Amounts.ShareEqually(Math.Max(left, 0), Math.Max(open.Length, 1));
        for (var i = 0; i < open.Length; i++) open[i].Fill(equal[i]);
        _changed(null);
    }

    /// <summary>The exact amount, and what people are likely to hand over.</summary>
    private static IEnumerable<decimal> LikelyNotes(decimal due) => Notes.Select(n => decimal.Ceiling(due / n) * n).Prepend(due).Distinct().Take(MostNotes);
}
