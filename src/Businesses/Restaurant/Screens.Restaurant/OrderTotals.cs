using App.Desk.Connection;
using App.Desk.Parts;
using App.Desk.Payments;
using Engine.Contracts.Sales;

namespace Screens.Restaurant;

/// <summary>
/// What an order costs in cash and by card, before the guests decide. A press on one of them takes the money that way. The engine works
/// out both, also before the order is saved.
/// </summary>
internal sealed class OrderTotals
{
    private readonly RestaurantWork _work;
    private readonly DeskKey? _key;
    private (Guid OrderId, SaleLine[] Lines, decimal Discount, Guid? InvoiceId)? _asked;
    private BillTotals? _bill;
    private bool _isFaint;

    /// <param name="work">What the screens share.</param>
    /// <param name="key">The key that also leads to the payment, if there is one.</param>
    /// <param name="pay">Goes to the payment.</param>
    public OrderTotals(RestaurantWork work, DeskKey? key, Func<PaymentMode, Task> pay)
    {
        (_work, _key) = (work, key);
        List = new ListPart(work.Desk.Words["pay"], row => pay((PaymentMode)row.Subject!)) { Shape = ListShape.Totals };
    }

    public ListPart List { get; }

    /// <summary>Shows the totals of an order.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="lines">Its lines as they are on the screen.</param>
    /// <param name="isFaint">Whether it has to be saved first.</param>
    public void Show(Guid orderId, SaleLine[] lines, bool isFaint)
    {
        _isFaint = isFaint;
        var invoiceId = _work.Data.FindOrder(orderId)?.Invoice?.SaleId;
        var discount = invoiceId is null ? _work.DiscountOn(orderId, lines) : 0;
        if (_asked is not { } last || last.OrderId != orderId || last.Discount != discount || last.InvoiceId != invoiceId || !last.Lines.SequenceEqual(lines))
        {
            (_asked, _bill) = ((orderId, lines, discount, invoiceId), null);
            if (lines.Length > 0) _work.Desk.Follow(ReadAsync(orderId, lines, discount, invoiceId));
        }

        Render();
    }

    private async Task ReadAsync(Guid orderId, SaleLine[] lines, decimal discount, Guid? invoiceId)
    {
        try
        {
            var price = invoiceId is { } saleId
                ? await _work.Desk.Client.AskAsync(new PriceInvoice(saleId), _work.Desk.Session).ConfigureAwait(true)
                : await _work.Desk.Client.AskAsync(new PriceSale(lines, discount) { SubjectId = orderId }, _work.Desk.Session).ConfigureAwait(true);
            if (!IsNewest()) return;
            _bill = new BillTotals(price, _work.Data.FindOrder(orderId)?.Content.Advances ?? []);
            Render();
        }
        catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException or OperationCanceledException)
        {
            // The next change asks again, and so does the payment.
            if (IsNewest()) _asked = null;
        }

        bool IsNewest() => _asked is { } now && ReferenceEquals(now.Lines, lines);
    }

    private void Render()
    {
        var words = _work.Desk.Words;
        List.Fill(_asked is null or { Lines.Length: 0 } ? [] : [Total(PaymentMode.Cash, "pay.cash", PaymentMethod.Cash), Total(PaymentMode.Digital, "pay.digital", PaymentMethod.Card)]);

        Row Total(PaymentMode mode, string name, PaymentMethod method) => new(words[name])
        {
            Subject = mode,
            Key = _key,
            Value = _bill is null ? "–" : words.Rupees(_bill.DueFor(method)),
            Detail = _bill is null ? null : words["pay.tax", ("amount", words.Rupees(_bill.For(method).Tax))],
            IsFaint = _isFaint,
        };
    }
}
