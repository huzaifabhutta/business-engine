using App.Desk.Connection;
using App.Desk.Customers;
using App.Desk.Parts;
using App.Desk.Payments;
using App.Desk.Words;
using Engine.Contracts.Commands;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Settings;

namespace Screens.Restaurant;

/// <summary>The bill of a table: all of it at once, or each guest for their own dishes.</summary>
internal sealed class PayScreen : DeskScreen
{
    private readonly RestaurantWork _work;
    private readonly DeskWords _words;

    // One sale for as long as this screen is open. If an answer got lost, paying again finds the finished sale. For an invoice that is
    // already printed, it is the one that takes its place if the guest pays another way.
    private readonly Guid _saleId;
    private readonly ListPart _lines;
    private OrderInfo _order;
    private PaymentPanel? _panel;
    private PaymentMode? _mode;
    private bool _isLeaving;
    private decimal? _triedChange;

    /// <summary>Money belongs to a drawer and to somebody who may take it.</summary>
    private bool CanTake => _work.Site.IsStation && _work.Person.May(EnginePermissions.Sell);

    /// <param name="work">What the screens share.</param>
    /// <param name="order">What the guests ordered.</param>
    /// <param name="mode">How they pay, if they said so already.</param>
    public PayScreen(RestaurantWork work, OrderInfo order, PaymentMode? mode = null)
    {
        (_work, _words, _order, _mode) = (work, work.Desk.Words, order, mode);
        _saleId = work.Desk.Client.CreateId();
        _lines = new ListPart(_words["desk.order"]);
        RenderLines();
    }

    public override string Title => $"{_words["pay"]}: {_work.TitleOf(_order.Content.Channel, _order.Content.Attributes)}";

    public override IReadOnlyList<Fact> Facts =>
    [
        .. Invoice is { } invoice
            ? [new($"{_words["pay.awaiting"]} · {_work.Minutes(_order)}", invoice.InvoiceNumber, FactKind.Warning)]
            : Array.Empty<Fact>(),
        new(_words["total"], _words.Rupees(Subtotal)),
        .. Discount is { } discount ? [new(discount.NameIn(_words), _words.Rupees(DiscountAmount, "\u2212"))] : Array.Empty<Fact>(),
        .. _panel?.Facts ?? [],
    ];

    public override IReadOnlyList<Part> Parts => _panel is null ? [] : [.. _panel.Parts, _lines];

    public override IReadOnlyList<DeskAction> Actions =>
    [
        .. _panel?.Actions ?? [],
        .. CanTake && _panel is not null && Invoice is not null
            ?
            [
                new(_words["pay.print-again"], DeskKey.ControlP, () => ShowAsync(Invoice.SaleId, 0)),
                new(_words["pay.cancel-invoice"], DeskKey.F8, CancelInvoice) { IsDanger = true },
            ]
            : Array.Empty<DeskAction>(),
        .. CanTake && _panel is not null && Invoice is null
            ? [new(_words[Discount is null ? "discount" : "discount.remove"], DeskKey.ControlD, ChangeDiscountAsync)]
            : Array.Empty<DeskAction>(),
        .. Invoice is null
            ? [new(_words["pay.by-dish"], DeskKey.F8, SplitAsync, () => _order.Content.Advances.Count == 0 && (_order.Content.Lines.Count > 1 || _order.Content.Lines.Any(l => l.Quantity > 1)))]
            : Array.Empty<DeskAction>(),
    ];

    internal override Func<Task> Back => () => Invoice is null ? _work.OpenOrderAsync(_work.Drafts.Of(_order)) : _work.GoBackAsync(_order.Content.Attributes);

    internal override Task OpenAsync() => ReadPriceAsync();

    internal override Task UpdateAsync(string? type) =>
        !_isLeaving && (type is null || type.StartsWith("order.", StringComparison.Ordinal)) ? CheckAsync() : Task.CompletedTask;

    internal override void Close() => _isLeaving = true;

    private decimal Subtotal => LineTotals.TotalOf(_order.Content.Lines);

    private OrderInvoice? Invoice => _order.Invoice;

    /// <summary>A printed invoice has its discount already.</summary>
    private DiscountChoice? Discount => Invoice is not null ? null : _work.Discounts.GetValueOrDefault(_order.Content.OrderId);

    /// <summary>Zero without a discount, and also if it is no longer possible.</summary>
    private decimal DiscountAmount => Discount?.AmountOf(Subtotal) ?? 0;

    private PriceSale Sale => new(_order.Content.Lines, DiscountAmount) { SubjectId = _order.Content.OrderId };

    private void RenderLines() => _lines.Fill(_order.Content.Lines.Select(_work.RowOf));

    private Task ChangeDiscountAsync()
    {
        if (Discount is not null)
        {
            _work.Discounts.Remove(_order.Content.OrderId);
            return ReadPriceAsync();
        }

        new DiscountForm(_work.Desk, _work.Data.Staff, _work.Person, Sale, Title, _order.Content.Advances.Sum(a => a.Amount), choice =>
        {
            _work.Discounts[_order.Content.OrderId] = choice;
            return ReadPriceAsync();
        }).Open();
        return Task.CompletedTask;
    }

    private async Task ReadPriceAsync()
    {
        var (order, discount) = (_order, Discount);
        var price = Invoice is { } invoice
            ? await _work.Desk.Client.AskAsync(new PriceInvoice(invoice.SaleId), _work.Desk.Session).ConfigureAwait(true)
            : await _work.Desk.Client.AskAsync(Sale, _work.Desk.Session).ConfigureAwait(true);
        if (!ReferenceEquals(order, _order) || discount != Discount) return;
        var paid = order.Content.Advances.Sum(a => a.Amount);
        if (discount is not null && (DiscountAmount == 0 || price.ApprovalNeeded is not null || price.Cash.Total < paid || price.Digital.Total < paid))
        {
            // The order is not the one that the discount was for.
            _work.Discounts.Remove(order.Content.OrderId);
            _work.Desk.Say(_words["discount.again"], isBad: true);
            await ReadPriceAsync().ConfigureAwait(true);
            return;
        }

        _panel = new PaymentPanel(_words, price, order.Content.Advances, CanTake, PayAsync, Show, Invoice is null ? PrintInvoiceAsync : null, Invoice,
            _work.Site.Parts.Contains(EngineParts.Credit) ? new CreditAccount(_work.Desk, order.Content.Fulfilment.ContactId) : null);
        if (_mode is { } mode && Invoice is null && CanTake) await _panel.ChooseAsync(mode).ConfigureAwait(true);
        _mode = null;
        Refresh();
    }

    private void Show(Part? part)
    {
        if (part is not null) Activate(part);
        Refresh();
    }

    private async Task PayAsync(IReadOnlyList<Payment> payments, decimal change, Guid? contactId)
    {
        _triedChange = change;
        ICommand<CompletedSale> command = Invoice is { } invoice ? new ReceiveInvoicePayment(invoice.SaleId, payments, _saleId) { ContactId = contactId }
            : new CompleteSale(DraftOf(payments) with { ContactId = contactId });
        if (await TrySendAsync(command).ConfigureAwait(true) is { } paid) await ShowReceiptAsync(paid.SaleId).ConfigureAwait(true);
    }

    /// <summary>The guests get the invoice first. Someone notes the money when it is there.</summary>
    private async Task PrintInvoiceAsync(IReadOnlyList<Payment> payments)
    {
        _triedChange = null;
        if (await TrySendAsync(new IssueInvoice(DraftOf(payments))).ConfigureAwait(true) is { } issued) await ShowReceiptAsync(issued.SaleId).ConfigureAwait(true);
    }

    private SaleDraft DraftOf(IReadOnlyList<Payment> payments) => new(_saleId, _order.Content.OrderId, _order.Content.Lines, DiscountAmount, payments);

    private async Task<CompletedSale?> TrySendAsync(ICommand<CompletedSale> command)
    {
        _isLeaving = true;
        try
        {
            return await _work.Desk.Client.SendAsync(command, _work.Desk.Session).ConfigureAwait(true);
        }
        catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException)
        {
            _isLeaving = false;

            // Somebody else already noted the money.
            if (problem is SiteRefusedException { Code: "invoice.settled" }) _triedChange = null;
            _work.Desk.Explain(problem);
            await LookAgainAsync().ConfigureAwait(true);
            return null;
        }
    }

    private Task CancelInvoice()
    {
        var invoice = Invoice!;
        var reason = new TextPart(_words["cancel-why"]);
        var form = new DeskForm(_words["pay.cancel-invoice"], reason);
        form.Say(new Fact(string.Empty, _words["pay.cancel-invoice-hint"], FactKind.Hint));
        form.Do = [new(_words["pay.cancel-invoice"], DeskKey.Enter, SendAsync, () => reason.Trimmed.Length > 0) { IsMain = true, IsDanger = true }];
        reason.Typed = form.Update;
        _work.Desk.Open(form);
        return Task.CompletedTask;

        async Task SendAsync()
        {
            _isLeaving = true;
            try
            {
                await _work.Desk.Client.SendAsync(new CancelInvoice(invoice.SaleId, reason.Trimmed), _work.Desk.Session).ConfigureAwait(true);
            }
            catch
            {
                _isLeaving = false;
                await LookAgainAsync().ConfigureAwait(true);
                throw;
            }

            _work.Desk.Close(form);
            _work.Desk.Say(_words["pay.invoice-cancelled"]);
            await _work.Data.ReadOrdersAsync().ConfigureAwait(true);
            if (_work.Data.FindOrder(_order.Content.OrderId) is { } order) await _work.OpenOrderAsync(_work.Drafts.Of(order)).ConfigureAwait(true);
        }
    }

    /// <summary>The order may have changed or ended, and that may be why it did not work.</summary>
    private async Task LookAgainAsync()
    {
        try
        {
            await _work.Data.ReadOrdersAsync().ConfigureAwait(true);
            await CheckAsync().ConfigureAwait(true);
        }
        catch (NoConnectionException)
        {
            // It looks again when the connection is back.
        }
    }

    private async Task CheckAsync()
    {
        if (_work.Data.FindOrder(_order.Content.OrderId) is not { } now)
        {
            // It can be this very payment, whose answer got lost. Then the guest still gets the change and the receipt.
            var ours = _triedChange is null
                ? null
                : (await _work.Desk.Client.AskAsync(new ListSales(null), _work.Desk.Session).ConfigureAwait(true))
                    .FirstOrDefault(s => s.DocumentId == _saleId || (s.DocumentId == Invoice?.SaleId && s.State == InvoiceState.Paid));
            if (_isLeaving) return;
            _isLeaving = true;
            if (ours is not null)
            {
                await ShowReceiptAsync(ours.DocumentId).ConfigureAwait(true);
                return;
            }

            _work.Desk.Say(_words["order-gone"], isBad: true);
            await _work.GoBackAsync(_order.Content.Attributes).ConfigureAwait(true);
            return;
        }

        if (now.Invoice?.SaleId == _saleId)
        {
            // The answer to our own invoice got lost.
            _isLeaving = true;
            await ShowReceiptAsync(_saleId).ConfigureAwait(true);
            return;
        }

        if (now.Version == _order.Version && now.Invoice?.SaleId == Invoice?.SaleId) return;
        _work.Desk.Say(_words["pay.order-changed"], isBad: true);
        (_order, _panel) = (now, null);
        RenderLines();
        Refresh();
        await ReadPriceAsync().ConfigureAwait(true);
    }

    private async Task ShowReceiptAsync(Guid documentId)
    {
        try
        {
            await _work.Data.ReadOrdersAsync().ConfigureAwait(true);
        }
        catch (NoConnectionException)
        {
            // It is saved. The list comes when the connection is back.
        }

        await ShowAsync(documentId, _triedChange ?? 0).ConfigureAwait(true);
    }

    /// <summary>After a payment, the guest of an invoice that stays as it is already has it.</summary>
    private async Task ShowAsync(Guid documentId, decimal change)
    {
        var attributes = _order.Content.Attributes;
        var isKept = _triedChange is not null && documentId == Invoice?.SaleId;
        var next = _work.FindRestOf(_order.Content.OrderId) is { } rest ? new NextStep(_words["pay.next-guest"], () => _work.PayAsync(rest)) : null;
        await _work.Desk.GoAsync(new ReceiptScreen(_work.Desk, documentId, change, next, () => _work.GoOnAsync(attributes), isKept)).ConfigureAwait(true);
    }

    private Task SplitAsync()
    {
        // The order as it is now. If an answer gets lost, sending exactly the same again is recognised by the site.
        var order = _order;
        new SplitForm(_work, order, SendAsync).Open();
        return Task.CompletedTask;

        async Task SendAsync(IReadOnlyList<SplitLine> lines, Guid newOrderId)
        {
            _isLeaving = true;
            try
            {
                await _work.Desk.Client.SendAsync(new SplitOrder(order.Content.OrderId, order.Version, newOrderId, lines), _work.Desk.Session).ConfigureAwait(true);
            }
            catch
            {
                // What happened meanwhile was not looked at, because this screen was about to go.
                _isLeaving = false;
                await LookAgainAsync().ConfigureAwait(true);
                throw;
            }

            await _work.Data.ReadOrdersAsync().ConfigureAwait(true);
            _work.RememberSplit(newOrderId, order.Content.OrderId);
            if (_work.Data.FindOrder(newOrderId) is { } part) await _work.PayAsync(part).ConfigureAwait(true);
        }
    }
}
