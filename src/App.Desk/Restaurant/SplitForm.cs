using App.Desk.Connection;
using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;

namespace App.Desk.Restaurant;

/// <summary>One guest pays for their own dishes. They become an order of their own, and the rest stays open.</summary>
internal sealed class SplitForm
{
    private readonly RestaurantWork _work;
    private readonly DeskWords _words;
    private readonly OrderInfo _order;
    private readonly Func<IReadOnlyList<SplitLine>, Guid, Task> _send;
    private readonly DeskForm _form;
    private readonly ListPart _lines;
    private readonly Dictionary<Guid, decimal> _chosen = [];

    // The same IDs each time, so that sending again after a lost answer splits nothing twice.
    private readonly Guid _newOrderId;
    private readonly Dictionary<Guid, Guid> _newLineIds;
    private int _asked;

    public SplitForm(RestaurantWork work, OrderInfo order, Func<IReadOnlyList<SplitLine>, Guid, Task> send)
    {
        (_work, _words, _order, _send) = (work, work.Desk.Words, order, send);
        _newOrderId = work.Desk.Client.CreateId();
        _newLineIds = order.Content.Lines.ToDictionary(l => l.LineId, _ => work.Desk.Client.CreateId());
        _lines = new ListPart(_words["desk.order"], row => StepAsync(1, (Guid)row.Subject!)) { OpensWith = DeskKey.Space };
        _form = new DeskForm(_words["pay.by-dish"], _lines)
        {
            Do =
            [
                new(_words["pay.these"], DeskKey.Enter, PayAsync, () => _chosen.Count > 0) { IsMain = true },
                new(_words["desk.one-more"], DeskKey.Plus, () => StepAsync(1, (Guid)_lines.Chosen!.Subject!)),
                new(_words["desk.one-less"], DeskKey.Minus, () => StepAsync(-1, (Guid)_lines.Chosen!.Subject!)),
            ],
        };
        Render([]);
    }

    public void Open() => _work.Desk.Open(_form);

    private async Task StepAsync(int by, Guid lineId)
    {
        var whole = _order.Content.Lines.Single(l => l.LineId == lineId).Quantity;
        var quantity = Math.Clamp(_chosen.GetValueOrDefault(lineId) + by, 0, whole);
        if (quantity > 0) _chosen[lineId] = quantity;
        else _chosen.Remove(lineId);
        Render([]);

        var turn = ++_asked;
        if (_chosen.Count == 0) return;
        var price = await _work.Desk.Client.AskAsync(new PriceSale(ChosenLines(), 0), _work.Desk.Session).ConfigureAwait(true);
        if (turn == _asked) Render([new(_words["pay.cash"], _words.Rupees(price.Cash.Total)), new(_words["pay.digital"], _words.Rupees(price.Digital.Total))]);
    }

    private SaleLine[] ChosenLines() => [.. _order.Content.Lines.Where(l => _chosen.ContainsKey(l.LineId)).Select(l => l with { Quantity = _chosen[l.LineId] })];

    private void Render(IReadOnlyList<Fact> totals)
    {
        _lines.Fill(_order.Content.Lines.Select(l => new Row(l.Name)
        {
            Count = DeskWords.Count(_chosen.GetValueOrDefault(l.LineId)),
            Detail = _words["pay.of", ("count", DeskWords.Count(l.Quantity))],
            IsOn = _chosen.ContainsKey(l.LineId),
            Subject = l.LineId,
        }));
        _form.Say(
        [
            new(string.Empty, _words["pay.by-dish-hint"], FactKind.Hint),
            .. totals.Count > 0 ? totals : _chosen.Count > 0 ? [] : [new Fact(string.Empty, _words["pay.choose-dishes"])],
        ]);
        _form.Update();
    }

    private async Task PayAsync()
    {
        // All of it needs no order of its own.
        if (_order.Content.Lines.All(l => _chosen.GetValueOrDefault(l.LineId) == l.Quantity))
        {
            _work.Desk.Close(_form);
            return;
        }

        try
        {
            await _send([.. _chosen.Select(c => new SplitLine(c.Key, c.Value, _newLineIds[c.Key]))], _newOrderId).ConfigureAwait(true);
        }
        catch (SiteRefusedException refusal) when (refusal.Code != "order.split-inexact")
        {
            _work.Desk.Close(_form);
            throw;
        }
    }
}
