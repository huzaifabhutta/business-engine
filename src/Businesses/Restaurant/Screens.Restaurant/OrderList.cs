using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Orders;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Screens.Restaurant;

/// <summary>Open orders, and how one without a table begins. All of them have a page, and those without a table stand beside the tables too.</summary>
internal sealed class OrderList
{
    private readonly RestaurantWork _work;
    private readonly DeskWords _words;
    private readonly bool _hasAll;

    /// <param name="work">What the screens share.</param>
    /// <param name="hasAll">Whether these are all orders on a page of their own, where a first click only chooses one.</param>
    public OrderList(RestaurantWork work, bool hasAll = false)
    {
        (_work, _words, _hasAll) = (work, work.Desk.Words, hasAll);
        List = new ListPart(_words[hasAll ? "orders" : "others"], OpenAsync)
        {
            WhenEmpty = _words["no-orders"],
            Shape = hasAll ? ListShape.Wide : ListShape.Rows,
            IsChosenFirst = hasAll,
        };
        Actions =
        [
            new(_words["new-takeaway"], DeskKey.F5, StartTakeaway) { IsMain = !hasAll },
            new(_words["new-phone"], DeskKey.F6, StartPhone) { IsMain = !hasAll },
        ];
        Render();
    }

    public ListPart List { get; }

    public IReadOnlyList<DeskAction> Actions { get; }

    /// <summary>How many the page with all orders shows.</summary>
    public static int CountOf(RestaurantWork work) => work.Drafts.AllNew.Count + work.Data.Orders.Count + work.Data.PaidAndCooking.Count;

    public void Render()
    {
        (bool IsAtTable, Row Row)[] all =
        [
            .. _work.Drafts.AllNew.Select(d => (HasTable(d.Attributes), new Row(_work.TitleOf(d.Channel, d.Attributes)) { Badge = _words["not-sent"], Subject = d })),
            .. _work.Data.Orders.Select(o => (HasTable(o.Content.Attributes), CreateRow(o))),
            .. _hasAll ? _work.Data.PaidAndCooking.Select(p => (p.TableIds.Count > 0, CreateRow(p))) : [],
        ];
        List.Fill(!_hasAll ? all.Where(o => !o.IsAtTable).Select(o => o.Row)
            : !_work.HasTables ? all.Select(o => o.Row)
            : all.OrderBy(o => o.IsAtTable).Select(o => o.Row with { Group = _words[o.IsAtTable ? "tables" : "others"] }));
    }

    /// <summary>Opens an order. One that is paid is closed, so there is only something to say about it.</summary>
    public Task OpenAsync(Row row)
    {
        if (row.Subject is OrderChanges order) return _work.OpenOrderAsync(order);
        if (row.Subject is Guid paid) new PaidOrderForm(_work).Open(paid);
        return Task.CompletedTask;
    }

    private static bool HasTable(IReadOnlyDictionary<string, string>? attributes) => FloorData.TableIdOf(attributes) is not null;

    private Row CreateRow(OrderInfo order)
    {
        var content = order.Content;
        var where = content.Fulfilment.Method == FulfilmentMethod.Delivery ? $" · {_words["delivery"]}: {content.Fulfilment.Address}" : string.Empty;
        var tone = _work.Data.StateOf([order]);
        var cooking = _work.Data.CookingOf([order], []) == RowTone.Busy ? $" · {_words["cooking"]}" : string.Empty;
        return new Row(_work.TitleOf(content.Channel, content.Attributes))
        {
            Detail = $"{(HasTable(content.Attributes) ? _work.WaiterOf(order) : _words[content.Channel])}{where}{cooking} · {_work.Minutes(order)}",
            Middle = _hasAll ? string.Join(", ", content.Lines.Select(l => $"{DeskWords.Count(l.Quantity)} {l.Name}")) : null,
            Value = _words.Rupees(RestaurantWork.AmountOf(order)),
            Badge = tone switch { RowTone.Late => _words["late"], RowTone.Ready => _words["ready"], RowTone.Due => _words["pay.awaiting"], _ => null },
            Tone = tone,
            Subject = _work.Drafts.Of(order),
        };
    }

    /// <summary>These guests have paid. What they wait for is what the kitchen knows.</summary>
    private Row CreateRow(PaidTable paid)
    {
        var tickets = _work.Data.TicketsOf(paid.OrderId);
        return new Row(PaidOrderForm.TitleOf(tickets, _words))
        {
            Detail = $"{_words[tickets[0].Guests.Channel]} · {_words[PaidOrderForm.StateOf(_work, paid)]} · {_work.Minutes(paid.PaidAt)}",
            Middle = string.Join(", ", tickets.SelectMany(t => t.Lines).Select(l => $"{DeskWords.Count(l.Quantity)} {l.Name}")),
            Badge = _words["table.paid"],
            Tone = _work.Data.StateOf([], paid),
            Subject = paid.OrderId,
        };
    }

    private Task StartTakeaway()
    {
        var name = new TextPart(_words["customer-name"]) { Longest = 60 };
        _work.Desk.Open(new DeskForm(_words["new-takeaway"], name)
        {
            Do =
            [
                new(_words["continue"], DeskKey.Enter, () => _work.OpenOrderAsync(_work.Drafts.Create(
                    Channels.Takeaway, name.Trimmed.Length > 0 ? new() { [OrderAttributes.Customer] = name.Trimmed } : []))) { IsMain = true },
            ],
        });
        return Task.CompletedTask;
    }

    private Task StartPhone()
    {
        new PhoneOrderForm(_work).Open();
        return Task.CompletedTask;
    }
}
