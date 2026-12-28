using Engine.Contracts.Cash;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace App.Site.Demonstration;

/// <summary>Plays one day of the invented restaurant: guests come, eat and pay, a few things go wrong, and the cash is counted.</summary>
internal sealed class DemoDay(DemoRestaurant restaurant, DemoClock clock, DateOnly date, TimeSpan offset)
{
    // The same numbers each time, so a demonstration can be prepared and shown again.
#pragma warning disable CA5394 // Nothing here is secret.
    private readonly Random _random = new(date.DayNumber);
    private readonly PriorityQueue<Func<CancellationToken, Task>, (DateTimeOffset At, int Order)> _plan = new();
    private readonly HashSet<Guid> _taken = [];
    private decimal _cash;

    /// <summary>Plays the day.</summary>
    /// <param name="until">Nothing after this happens. Null is a whole day with its closing. The day of today always stays open.</param>
    /// <param name="cancel">Stops playing.</param>
    /// <returns>A task that ends with the day.</returns>
    public async Task PlayAsync(DateTimeOffset? until, CancellationToken cancel)
    {
        Plan(At(12, 0), OpenAsync);
        var guests = date.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday ? _random.Next(48, 62) : _random.Next(28, 42);
        for (var i = 0; i < guests; i++)
        {
            // A third comes for lunch, and the others in the evening.
            var time = _random.Next(3) == 0 ? At(12, 30).AddMinutes(_random.Next(170)) : At(19, 0).AddMinutes(_random.Next(255));
            Plan(time, OrderAsync);
        }

        if (_random.Next(2) == 0) Plan(At(21, 40), CancelAsync);
        if (_random.Next(3) == 0) Plan(At(22, 20), ReturnAsync);

        while (_plan.TryDequeue(out var step, out var when))
        {
            if (until is { } end && when.At >= end) return;
            clock.Now = when.At;
            await step(cancel).ConfigureAwait(false);
        }

        if (until is null) await CloseAsync(cancel).ConfigureAwait(false);
    }

    /// <summary>Lets guests sit at some tables, so that the demonstration does not begin with an empty hall.</summary>
    /// <param name="now">The real time.</param>
    /// <param name="cancel">Stops playing.</param>
    /// <returns>A task that ends when they have ordered.</returns>
    public async Task SeatGuestsAsync(DateTimeOffset now, CancellationToken cancel)
    {
        var open = await restaurant.AskAsync(new ListOpenOrders(), cancel).ConfigureAwait(false);
        for (var i = open.Count; i < 7; i++)
        {
            var time = now.AddMinutes((i - 7) * 2);
            if (time > clock.Now) clock.Now = time;
            await OrderAsync(cancel).ConfigureAwait(false);
        }
    }

    private DateTimeOffset At(int hour, int minute) => new(date.ToDateTime(new TimeOnly(hour, minute)), offset);

    private void Plan(DateTimeOffset time, Func<CancellationToken, Task> step) => _plan.Enqueue(step, (time, _plan.Count));

    private async Task OpenAsync(CancellationToken cancel)
    {
        await MoveAsync(CashMoveKind.OpeningFloat, 10_000, null, cancel).ConfigureAwait(false);
        await MoveAsync(CashMoveKind.PaidOut, 100 * _random.Next(18, 60), "Vegetables", cancel).ConfigureAwait(false);
        if (_random.Next(3) == 0) await MoveAsync(CashMoveKind.PaidOut, 3_200, "Gas cylinder", cancel).ConfigureAwait(false);
    }

    private async Task MoveAsync(CashMoveKind kind, decimal amount, string? reason, CancellationToken cancel)
    {
        await restaurant.SendAsync(new MoveCash(restaurant.Counter, kind, amount, reason), restaurant.Cashier, cancel).ConfigureAwait(false);
        _cash += kind == CashMoveKind.PaidOut ? -amount : amount;
    }

    private async Task OrderAsync(CancellationToken cancel)
    {
        var free = restaurant.Tables.Where(t => !_taken.Contains(t.TableId)).ToArray();
        var table = free.Length > 0 && _random.Next(100) < 75 ? free[_random.Next(free.Length)] : null;
        var waiter = restaurant.Waiters[_random.Next(restaurant.Waiters.Count)];
        var order = CreateOrder(table, waiter.UserId);
        if (table is not null) _taken.Add(table.TableId);
        await restaurant.SendAsync(new PlaceOrder(order), waiter, cancel).ConfigureAwait(false);
        Plan(clock.Now.AddMinutes(_random.Next(12, 20)), FinishTicketsAsync);

        var isMore = table is not null && _random.Next(3) == 0;
        if (isMore)
        {
            Plan(clock.Now.AddMinutes(_random.Next(8, 25)), async stop =>
            {
                if (await FindAsync(order.OrderId, stop).ConfigureAwait(false) is not { } now) return;
                await restaurant.SendAsync(new ChangeOrder(now.Content with { Lines = [.. now.Content.Lines, Choose()] }, now.Version), waiter, stop).ConfigureAwait(false);
                Plan(clock.Now.AddMinutes(12), FinishTicketsAsync);
            });
        }

        Plan(clock.Now.AddMinutes(table is null ? _random.Next(15, 35) : _random.Next(40, 80)), stop => PayAsync(order.OrderId, stop));
    }

    private OrderDraft CreateOrder(Table? table, Guid waiter)
    {
        var attributes = new Dictionary<string, string> { [OrderAttributes.Waiter] = $"{waiter}" };
        var fulfilment = new Fulfilment(FulfilmentMethod.Immediate, null, null, null);
        var channel = table is null ? Channels.Takeaway : Channels.DineIn;
        if (table is not null)
        {
            attributes[OrderAttributes.Table] = $"{table.TableId}";
        }
        else if (_random.Next(2) == 0)
        {
            var (id, name, phone) = restaurant.Contacts[_random.Next(restaurant.Contacts.Count)];
            (channel, fulfilment) = (Channels.Phone, new Fulfilment(FulfilmentMethod.Pickup, id, null, null));
            attributes[OrderAttributes.Customer] = $"{name}, {phone}";
        }

        SaleLine[] lines = [.. Enumerable.Range(0, table is null ? _random.Next(1, 4) : _random.Next(2, 6)).Select(_ => Choose()).DistinctBy(l => l.VariantId)];
        return new OrderDraft(Guid.NewGuid(), channel, lines, fulfilment, [], attributes);
    }

    private SaleLine Choose()
    {
        var group = restaurant.Menu[_random.Next(restaurant.Menu.Count)];
        var line = group[_random.Next(group.Length)](1);
        return line.UnitPrice <= 150 ? line with { Quantity = _random.Next(2, 7) } : line;
    }

    private async Task FinishTicketsAsync(CancellationToken cancel)
    {
        foreach (var place in restaurant.Places)
        {
            var tickets = await restaurant.AskAsync(new ListKitchenTickets(place.PlaceId), cancel).ConfigureAwait(false);
            foreach (var ticket in tickets.Where(t => t.DoneAt is null && t.SentAt <= clock.Now.AddMinutes(-10)))
                await restaurant.SendAsync(new FinishKitchenTicket(ticket.Number, true), restaurant.Waiters[0], cancel).ConfigureAwait(false);
        }
    }

    private async Task PayAsync(Guid orderId, CancellationToken cancel)
    {
        if (await FindAsync(orderId, cancel).ConfigureAwait(false) is not { } order) return;
        var price = await restaurant.AskAsync(new PriceSale(order.Content.Lines, 0), cancel).ConfigureAwait(false);
        var method = _random.Next(100) switch { < 62 => PaymentMethod.Cash, < 80 => PaymentMethod.Card, < 91 => PaymentMethod.Raast, _ => PaymentMethod.Wallet };
        var total = method == PaymentMethod.Cash ? price.Cash.Total : price.Digital.Total;
        Payment[] payments = [new(method, total, null)];
        if (_random.Next(12) == 0 && price.Cash.Total > 2_000)
        {
            // Two people share. One of them pays in cash, so the rate for cash applies.
            var first = decimal.Floor(price.Cash.Total / 2);
            payments = [new(PaymentMethod.Cash, first, null), new(PaymentMethod.Card, price.Cash.Total - first, null)];
        }

        var sale = new SaleDraft(Guid.NewGuid(), orderId, order.Content.Lines, 0, payments);
        await restaurant.SendAsync(new CompleteSale(sale), restaurant.Cashier, cancel).ConfigureAwait(false);
        await restaurant.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper), restaurant.Cashier, cancel).ConfigureAwait(false);
        if (_random.Next(60) == 0) await restaurant.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper), restaurant.Cashier, cancel).ConfigureAwait(false);
        _cash += payments.Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Amount);
        Release(order);
    }

    private async Task CancelAsync(CancellationToken cancel)
    {
        var open = await restaurant.AskAsync(new ListOpenOrders(), cancel).ConfigureAwait(false);
        if (open.Count == 0) return;
        var order = open[^1];
        await restaurant.SendAsync(
            new ChangeFulfilment(order.Content.OrderId, FulfilmentStatus.Cancelled, null, "The guests could not wait"), restaurant.Manager, cancel).ConfigureAwait(false);
        Release(order);
    }

    private async Task ReturnAsync(CancellationToken cancel)
    {
        var sold = (await restaurant.AskAsync(new ListSales(null), cancel).ConfigureAwait(false)).FirstOrDefault(s => s.Kind == DocumentKind.Sale);
        if (sold is null) return;
        ReturnLine[] lines = [new(sold.Lines[0].LineId, 1, false)];
        var price = await restaurant.AskAsync(new PriceReturn(sold.DocumentId, lines), cancel).ConfigureAwait(false);
        var draft = new ReturnDraft(Guid.NewGuid(), sold.DocumentId, lines, [new(PaymentMethod.Cash, price.Total, null)], "It was cold");
        await restaurant.SendAsync(new ReturnGoods(draft), restaurant.Manager, cancel).ConfigureAwait(false);
        _cash -= price.Total;
    }

    /// <summary>Mostly exact, sometimes a little short, as in real life.</summary>
    private async Task CloseAsync(CancellationToken cancel)
    {
        var late = At(23, 59).AddMinutes(51);
        if (late > clock.Now) clock.Now = late;
        var short_ = _random.Next(4) == 0 ? 10 * _random.Next(2, 40) : 0;
        await restaurant.SendAsync(new CloseDay(date, [new(restaurant.Counter, _cash - short_)]), restaurant.Cashier, cancel).ConfigureAwait(false);
    }
#pragma warning restore CA5394

    private async Task<OrderInfo?> FindAsync(Guid orderId, CancellationToken cancel) =>
        (await restaurant.AskAsync(new ListOpenOrders(), cancel).ConfigureAwait(false)).FirstOrDefault(o => o.Content.OrderId == orderId);

    private void Release(OrderInfo order)
    {
        if (Guid.TryParse(order.Content.Attributes?.GetValueOrDefault(OrderAttributes.Table), out var table)) _taken.Remove(table);
    }
}
