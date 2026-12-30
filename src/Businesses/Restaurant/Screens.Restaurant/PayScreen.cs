using App.Desk.Connection;
using App.Desk.Parts;
using App.Desk.Payments;
using App.Desk.Words;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;

namespace Screens.Restaurant;

/// <summary>The bill of a table: all of it at once, or each guest for their own dishes.</summary>
internal sealed class PayScreen : DeskScreen
{
    private readonly RestaurantWork _work;
    private readonly DeskWords _words;

    // One sale for as long as this screen is open. If an answer got lost, paying again finds the finished sale.
    private readonly Guid _saleId;
    private OrderInfo _order;
    private PaymentPanel? _panel;
    private bool _isLeaving;
    private decimal? _triedChange;

    public PayScreen(RestaurantWork work, OrderInfo order)
    {
        (_work, _words, _order) = (work, work.Desk.Words, order);
        _saleId = work.Desk.Client.CreateId();
    }

    public override string Title => $"{_words["pay"]}: {_work.TitleOf(_order.Content.Channel, _order.Content.Attributes)}";

    public override IReadOnlyList<Fact> Facts =>
    [
        .. _order.Content.Lines.Select(l => new Fact($"{DeskWords.Count(l.Quantity)} × {l.Name}", _words.Rupees(LineTotals.TotalOf(l)))),
        new(_words["total"], _words.Rupees(Subtotal)),
        .. Discount is { } discount ? [new(discount.NameIn(_words), _words.Rupees(DiscountAmount, "\u2212"))] : Array.Empty<Fact>(),
        .. _panel?.Facts ?? [],
    ];

    public override IReadOnlyList<Part> Parts => _panel?.Parts ?? [];

    public override IReadOnlyList<DeskAction> Actions =>
    [
        .. _panel?.Actions ?? [],
        .. _work.Site.IsStation && _panel is not null
            ? [new(_words[Discount is null ? "discount" : "discount.remove"], DeskKey.ControlD, ChangeDiscountAsync)]
            : Array.Empty<DeskAction>(),
        new(_words["pay.by-dish"], DeskKey.F8, SplitAsync, () => _order.Content.Advances.Count == 0 && (_order.Content.Lines.Count > 1 || _order.Content.Lines.Any(l => l.Quantity > 1))),
    ];

    internal override Func<Task> Back => () => _work.OpenOrderAsync(_work.Drafts.Of(_order));

    internal override Task OpenAsync() => ReadPriceAsync();

    internal override Task UpdateAsync(string? type) =>
        !_isLeaving && (type is null || type.StartsWith("order.", StringComparison.Ordinal)) ? CheckAsync() : Task.CompletedTask;

    internal override void Close() => _isLeaving = true;

    private decimal Subtotal => LineTotals.TotalOf(_order.Content.Lines);

    private DiscountChoice? Discount => _work.Discounts.GetValueOrDefault(_order.Content.OrderId);

    /// <summary>Zero without a discount, and also if it is no longer possible.</summary>
    private decimal DiscountAmount => Discount?.AmountOf(Subtotal) ?? 0;

    private PriceSale Sale => new(_order.Content.Lines, DiscountAmount) { SubjectId = _order.Content.OrderId };

    private Task ChangeDiscountAsync()
    {
        if (Discount is not null)
        {
            _work.Discounts.Remove(_order.Content.OrderId);
            return ReadPriceAsync();
        }

        new DiscountForm(_work.Desk, _work.Data.Staff, _work.Person, Sale, _order.Content.Advances.Sum(a => a.Amount), choice =>
        {
            _work.Discounts[_order.Content.OrderId] = choice;
            return ReadPriceAsync();
        }).Open();
        return Task.CompletedTask;
    }

    private async Task ReadPriceAsync()
    {
        var (order, discount) = (_order, Discount);
        var price = await _work.Desk.Client.AskAsync(Sale, _work.Desk.Session).ConfigureAwait(true);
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

        _panel = new PaymentPanel(_words, price, order.Content.Advances, _work.Site.IsStation, PayAsync, Show);
        Refresh();
    }

    private void Show(Part? part)
    {
        if (part is not null) Activate(part);
        Refresh();
    }

    private async Task PayAsync(IReadOnlyList<Payment> payments, decimal change)
    {
        _isLeaving = true;
        _triedChange = change;
        try
        {
            await _work.Desk.Client.SendAsync(new CompleteSale(new SaleDraft(_saleId, _order.Content.OrderId, _order.Content.Lines, DiscountAmount, payments)), _work.Desk.Session).ConfigureAwait(true);
        }
        catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException)
        {
            _isLeaving = false;
            _work.Desk.Explain(problem);
            await LookAgainAsync().ConfigureAwait(true);
            return;
        }

        await ShowReceiptAsync().ConfigureAwait(true);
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
            var isOurs = _triedChange is not null
                && (await _work.Desk.Client.AskAsync(new ListSales(null), _work.Desk.Session).ConfigureAwait(true)).Any(s => s.DocumentId == _saleId);
            if (_isLeaving) return;
            _isLeaving = true;
            if (isOurs)
            {
                await ShowReceiptAsync().ConfigureAwait(true);
                return;
            }

            _work.Desk.Say(_words["order-gone"], isBad: true);
            await _work.GoBackAsync(_order.Content.Attributes).ConfigureAwait(true);
            return;
        }

        if (now.Version == _order.Version) return;
        _work.Desk.Say(_words["pay.order-changed"], isBad: true);
        (_order, _panel) = (now, null);
        Refresh();
        await ReadPriceAsync().ConfigureAwait(true);
    }

    private async Task ShowReceiptAsync()
    {
        try
        {
            await _work.Data.ReadOrdersAsync().ConfigureAwait(true);
        }
        catch (NoConnectionException)
        {
            // The money is taken. The list comes when the connection is back.
        }

        var attributes = _order.Content.Attributes;
        var next = _work.FindRestOf(_order.Content.OrderId) is { } rest ? new NextStep(_words["pay.next-guest"], () => _work.PayAsync(rest)) : null;
        await _work.Desk.GoAsync(new ReceiptScreen(_work.Desk, _saleId, _triedChange!.Value, next, () => _work.GoBackAsync(attributes))).ConfigureAwait(true);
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
