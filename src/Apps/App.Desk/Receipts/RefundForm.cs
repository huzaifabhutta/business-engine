using App.Desk.Connection;
using App.Desk.Dialogs;
using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;

namespace App.Desk.Receipts;

/// <summary>Pays back some lines of a sale, or all of them. A manager agrees with their PIN if the person may not do it alone.</summary>
internal sealed class RefundForm
{
    private static readonly PaymentMethod[] Methods = [PaymentMethod.Cash, PaymentMethod.Card, PaymentMethod.Raast, PaymentMethod.Wallet];
    private readonly Desk _desk;
    private readonly DeskWords _words;
    private readonly IReadOnlyList<StaffInfo> _staff;
    private readonly StaffInfo _person;
    private readonly SaleInfo _sale;
    private readonly Func<Guid, decimal, Task> _done;

    // The same one each time, so that sending again after a lost answer pays nothing back twice.
    private readonly Guid _returnId;
    private readonly Dictionary<Guid, decimal> _chosen = [];
    private readonly ListPart _lines;
    private readonly ListPart _methods;
    private readonly TextPart _reason;
    private readonly DeskForm _form;
    private decimal? _total;
    private int _asked;

    /// <param name="desk">The app.</param>
    /// <param name="staff">Everyone who works here.</param>
    /// <param name="person">Who pays back.</param>
    /// <param name="sale">The sale.</param>
    /// <param name="done">Gets the credit note, and how much cash to give back.</param>
    public RefundForm(Desk desk, IReadOnlyList<StaffInfo> staff, StaffInfo person, SaleInfo sale, Func<Guid, decimal, Task> done)
    {
        (_desk, _words, _staff, _person, _sale, _done) = (desk, desk.Words, staff, person, sale, done);
        _returnId = desk.Client.CreateId();
        _lines = new ListPart(_words["desk.receipt"], row => StepAsync(1, (Guid)row.Subject!)) { OpensWith = DeskKey.Space };
        _methods = new ListPart(_words["bills.how"]) { Shape = ListShape.Tabs };
        // What was charged to an account can go back there.
        var isOnAccount = sale.Payments.Any(p => p.Method == PaymentMethod.CustomerCredit);
        _methods.Fill((isOnAccount ? [.. Methods, PaymentMethod.CustomerCredit] : Methods).Select(m => new Row(_words[$"method.{m}"]) { Subject = m }));
        _methods.Choose(r => r.Subject is PaymentMethod method && method == sale.Payments[0].Method);
        _reason = new TextPart(_words["bills.why"]);
        _form = new DeskForm($"{_words["bills.take-back"]}: {sale.InvoiceNumber}", _lines, _reason, _methods)
        {
            Do =
            [
                new(_words["bills.pay-back"], DeskKey.Enter, PayBackAsync, () => _total > 0 && _reason.Trimmed.Length > 0) { IsMain = true, IsDanger = true },
                new(_words["desk.one-more"], DeskKey.Plus, () => StepAsync(1, (Guid)_lines.Chosen!.Subject!), () => _lines.IsActive),
                new(_words["desk.one-less"], DeskKey.Minus, () => StepAsync(-1, (Guid)_lines.Chosen!.Subject!), () => _lines.IsActive),
            ],
        };
        _reason.Typed = _form.Update;
        Render();
    }

    /// <summary>Nobody pays back what was never paid. An invoice of this kind is cancelled at its order.</summary>
    public static bool IsPossible(SaleInfo sale) =>
        sale is { Kind: DocumentKind.Sale, State: null or InvoiceState.Paid, Payments.Count: > 0 } && sale.Lines.Any(l => l.Quantity > l.Returned);

    public void Open() => _desk.Open(_form);

    private async Task StepAsync(int by, Guid lineId)
    {
        var line = _sale.Lines.Single(l => l.LineId == lineId);
        var quantity = Math.Clamp(_chosen.GetValueOrDefault(lineId) + by, 0, line.Quantity - line.Returned);
        if (quantity > 0) _chosen[lineId] = quantity;
        else _chosen.Remove(lineId);
        _total = null;
        Render();

        var turn = ++_asked;
        if (_chosen.Count == 0) return;
        var price = await _desk.Client.AskAsync(new PriceReturn(_sale.DocumentId, ChosenLines), _desk.Session).ConfigureAwait(true);
        if (turn != _asked) return;
        _total = price.Total;
        Render();
    }

    private ReturnLine[] ChosenLines => [.. _chosen.Select(c => new ReturnLine(c.Key, c.Value, IsBackInStock: false))];

    private void Render()
    {
        _lines.Fill(_sale.Lines.Where(l => l.Quantity > l.Returned).Select(l => new Row(l.Name)
        {
            Subject = l.LineId,
            Count = DeskWords.Count(_chosen.GetValueOrDefault(l.LineId)),
            Detail = _words["bills.of", ("count", DeskWords.Count(l.Quantity - l.Returned))],
            IsOn = _chosen.ContainsKey(l.LineId),
        }));
        _form.Say(new Fact(_words["bills.amount"], _total is { } total ? _words.Rupees(total) : "–", FactKind.Large));
        _form.Update();
    }

    private async Task PayBackAsync()
    {
        var (lines, total, method, reason) = (ChosenLines, _total!.Value, (PaymentMethod)_methods.Chosen!.Subject!, _reason.Trimmed);
        try
        {
            await SendAsync(null, reason).ConfigureAwait(true);
        }
        catch (SiteRefusedException refusal) when (ApprovalForm.Needs(refusal))
        {
            _desk.Close(_form);
            new ApprovalForm(_desk, _staff, _person).Ask("desk.refund", EnginePermissions.Return, SendAsync, reason);
        }

        async Task SendAsync(DeskPerson? helper, string why)
        {
            var draft = new ReturnDraft(_returnId, _sale.DocumentId, lines, [new Payment(method, total, null)], why);
            await _desk.Client.SendAsync(new ReturnGoods(draft), _desk.Session, helper).ConfigureAwait(true);
            await _done(_returnId, method == PaymentMethod.Cash ? total : 0).ConfigureAwait(true);
        }
    }
}
