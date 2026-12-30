using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Orders;
using Modules.Restaurant.Orders;

namespace Screens.Restaurant;

/// <summary>The orders without a table, and how a new one begins. They have a page of their own, and stand beside the tables too.</summary>
internal sealed class OtherOrders
{
    private readonly RestaurantWork _work;
    private readonly DeskWords _words;

    /// <param name="work">What the screens share.</param>
    /// <param name="isWide">Whether the list has a page of its own, where a first click only chooses an order.</param>
    public OtherOrders(RestaurantWork work, bool isWide = false)
    {
        (_work, _words) = (work, work.Desk.Words);
        List = new ListPart(_words["others"], row => work.OpenOrderAsync((OrderChanges)row.Subject!))
        {
            WhenEmpty = _words["no-orders"],
            Shape = isWide ? ListShape.Wide : ListShape.Rows,
            IsChosenFirst = isWide,
        };
        Actions =
        [
            new(_words["new-takeaway"], DeskKey.F5, StartTakeaway) { IsMain = !isWide },
            new(_words["new-phone"], DeskKey.F6, StartPhone) { IsMain = !isWide },
        ];
        Render();
    }

    public ListPart List { get; }

    public IReadOnlyList<DeskAction> Actions { get; }

    public void Render() => List.Fill(
    [
        .. _work.Drafts.FindNew(null).Select(d => new Row(_work.TitleOf(d.Channel, d.Attributes)) { Badge = _words["not-sent"], Subject = d }),
        .. _work.Data.Orders.Where(o => FloorData.TableIdOf(o.Content.Attributes) is null).Select(CreateRow),
    ]);

    private Row CreateRow(OrderInfo order)
    {
        var content = order.Content;
        var where = content.Fulfilment.Method == FulfilmentMethod.Delivery ? $" · {_words["delivery"]}: {content.Fulfilment.Address}" : string.Empty;
        var tone = _work.Data.StateOf([order]);
        return new Row(_work.TitleOf(content.Channel, content.Attributes))
        {
            Detail = $"{_words[content.Channel]}{where} · {_work.Minutes(order)}",
            Middle = List.Shape == ListShape.Wide ? string.Join(", ", content.Lines.Select(l => $"{DeskWords.Count(l.Quantity)} {l.Name}")) : null,
            Value = _words.Rupees(RestaurantWork.AmountOf(order)),
            Badge = tone switch { RowTone.Late => _words["late"], RowTone.Ready => _words["ready"], RowTone.Due => _words["pay.awaiting"], _ => null },
            Tone = tone,
            Subject = _work.Drafts.Of(order),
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
