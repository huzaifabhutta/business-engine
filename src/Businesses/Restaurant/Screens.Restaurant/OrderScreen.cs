using App.Desk.Connection;
using App.Desk.Dialogs;
using App.Desk.Parts;
using App.Desk.Payments;
using App.Desk.Words;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Modules.Restaurant.Menu;

namespace Screens.Restaurant;

/// <summary>One order: the menu on one side, and what was ordered on the other.</summary>
internal sealed class OrderScreen : DeskScreen
{
    private readonly RestaurantWork _work;
    private readonly DeskWords _words;
    private readonly OrderChanges _order;
    private readonly OrderEnding _ending;
    private readonly TextPart _search;
    private readonly ListPart _groups;
    private readonly ListPart _dishes;
    private readonly ListPart _lines;
    private readonly ListPart _totals;
    private (SaleLine[] Lines, decimal Discount)? _asked;
    private BillTotals? _bill;

    // Remembered, because an order that was cancelled or joined can no longer say whether it had a table.
    private bool _hasTable;

    public OrderScreen(RestaurantWork work, OrderChanges order)
    {
        (_work, _words, _order) = (work, work.Desk.Words, order);
        _ending = new OrderEnding(work, order, TryAsync);
        var emptyMenu = work.Person.Role == StaffRole.Owner ? $"{_words["empty-menu"]} {_words["empty-menu-owner"]}" : _words["empty-menu"];
        _dishes = new ListPart(_words["menu"], row => ChooseAsync((MenuDish)row.Subject!))
        {
            Shape = ListShape.Tiles,
            Take = (row, size) => Add((MenuDish)row.Subject!, new DishChoice((DishSize)size.Subject!, [], 1, string.Empty)),
            WhenEmpty = work.Data.Dishes.Count == 0 ? emptyMenu : _words["nothing-found"],
        };
        _search = new TextPart(_words["find-dish"]) { Longest = 60, List = _dishes, Typed = () => RenderDishes() };
        _groups = new ListPart(_words["groups"]) { Shape = ListShape.Rail, Moved = OpenGroup };
        _lines = new ListPart(_words["desk.order"], _ => EditAsync()) { WhenEmpty = _words["order-empty"], IsChosenFirst = true, Moved = () => Refresh() };
        _totals = new ListPart(_words["pay"], row => PayAsync((PaymentMode)row.Subject!)) { Shape = ListShape.Totals };
        order.IsOpen = true;
        RenderMenu();
        if (work.LastGroup is { } last) _groups.Choose(r => r.Subject is Guid id && id == last);
        RenderOrder();
    }

    public override string Title => _work.TitleOf(_order.Channel, _work.Drafts.AttributesOf(_order));

    public override IReadOnlyList<Fact> Facts
    {
        get
        {
            var facts = new List<Fact>();
            var since = _work.Data.FindOrder(_order.OrderId) is { } saved ? _work.Minutes(saved.PlacedAt) : null;
            var waiter = _work.Data.NameOf(_work.Drafts.AttributesOf(_order)) is { } name ? _words["served-by", ("name", name)] : null;
            if (waiter is not null || since is not null) facts.Add(new Fact(string.Empty, string.Join(" · ", new[] { waiter, since }.OfType<string>()), FactKind.Hint));
            if (_order.Fulfilment.Address is { } address) facts.Add(new Fact(_words["address"], address));
            facts.Add(new Fact(_words["total"], _words.Rupees(LineTotals.TotalOf(_work.Drafts.LinesOf(_order).Select(l => l.Content)))));
            if (Discount is { } discount && DiscountAmount > 0) facts.Add(new Fact(discount.NameIn(_words), _words.Rupees(DiscountAmount, "\u2212")));
            return facts;
        }
    }

    public override IReadOnlyList<Part> Parts => [_search, _groups, _dishes, _lines, _totals];

    public override IReadOnlyList<DeskAction> Actions
    {
        get
        {
            var hasLines = _lines.Rows.Count > 0;
            return
            [
                new(_words["note"], DeskKey.Enter, EditAsync, () => hasLines && ReferenceEquals(Active, _lines)) { IsForRow = true },
                new(_words[_work.Data.IsKitchenTold ? "send-order" : "save-order"], DeskKey.F5, SaveAsync, () => hasLines && _order.HasChanges) { IsMain = true },
                new(_words["pay"], DeskKey.F6, () => PayAsync(null), () => !_order.IsNew && hasLines) { IsKeyOnly = true },
                new(_words["move"], DeskKey.F7, () => IfSavedAsync(ChooseTables), () => !_order.IsNew),
                new(_words["cancel-order"], DeskKey.F8, _ending.CancelAsync, () => !_order.IsNew) { IsDanger = true },
                new(_words["desk.one-more"], DeskKey.Plus, () => StepAsync(1), () => hasLines) { IsForRow = true },
                new(_words["desk.one-less"], DeskKey.Minus, () => StepAsync(-1), () => ChosenLine is { Content.Quantity: > 1 }) { IsForRow = true },
                new(_words["remove"], DeskKey.Delete, RemoveAsync, () => hasLines && ReferenceEquals(Active, _lines)) { IsForRow = true, IsDanger = true },
            ];
        }
    }

    internal override Func<Task> Back => () =>
    {
        if (_search.Text.Length == 0) return _work.GoBackAsync(_hasTable);
        _search.Text = string.Empty;
        return Task.CompletedTask;
    };

    private OrderLine? ChosenLine => _lines.Chosen?.Subject is Guid id ? _work.Drafts.LinesOf(_order).FirstOrDefault(l => l.Content.LineId == id) : null;

    internal override DeskStep? PressOther(DeskKey key) => key is DeskKey.PageUp or DeskKey.PageDown
        ? _groups.Press(key == DeskKey.PageUp ? DeskKey.Up : DeskKey.Down)
        : null;

    internal override async Task UpdateAsync(string? type)
    {
        if (_order.IsLeaving) return;
        if (type is null || type.StartsWith("restaurant.", StringComparison.Ordinal) || type is "item.saved" or "item.availability") RenderMenu();
        var saved = _work.Data.FindOrder(_order.OrderId);
        if (!_order.IsNew && saved is null) await EndAsync().ConfigureAwait(true);
        else if (saved?.Invoice is not null) await _work.PayAsync(saved).ConfigureAwait(true);
        else RenderOrder();
    }

    internal override void Close()
    {
        _order.IsOpen = false;
        _work.Drafts.Keep();
    }

    private void RenderMenu()
    {
        _groups.Fill(_work.Data.Groups.Select(g => new Row(g.Name) { SecondTitle = g.SecondName, Color = g.Color, Subject = g.GroupId }));
        RenderDishes();
    }

    private void OpenGroup()
    {
        _work.LastGroup = _groups.Chosen?.Subject as Guid?;
        if (_search.Text.Length > 0) _search.Text = string.Empty;
        else RenderDishes();
    }

    private void RenderDishes(bool isNewSearch = true)
    {
        var words = _search.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var found = words.Length > 0
            ? _work.Data.Dishes.Where(d => words.All(w => $"{d.Item.Code} {d.Name} {d.SecondName}".Contains(w, StringComparison.CurrentCultureIgnoreCase)))
                .OrderByDescending(d => d.Item.Code.Equals(_search.Trimmed, StringComparison.OrdinalIgnoreCase))
            : _work.Data.Dishes.Where(d => d.GroupId.Equals(_groups.Chosen?.Subject));
        var colors = _work.Data.Groups.ToDictionary(g => g.GroupId, g => g.Color);
        var before = _dishes.Rows.ToDictionary(r => ((MenuDish)r.Subject!).Dish.ItemId, r => r.Choices);
        _dishes.Fill(found.Select(d => new Row(d.Name)
        {
            Choices = Keep(ChoicesOf(d), before.GetValueOrDefault(d.Dish.ItemId)),
            Taken = TakenOf(d),
            SecondTitle = d.SecondName,
            Color = colors.GetValueOrDefault(d.GroupId),
            Detail = d.Item.Code,
            Value = PriceOf(d),
            Badge = SizesOf(d).Count == 0 ? _words["sold-out"] : null,
            Subject = d,
        }));
        if (words.Length > 0 && isNewSearch) _dishes.Choose(_ => true);
    }

    /// <summary>One press on a size adds it. Whoever wants more than that presses the name.</summary>
    private RowChoice[] ChoicesOf(MenuDish dish) => dish.Sizes.Count < 2 ? [] :
        [.. dish.Sizes.Select(s => new RowChoice(s.Name ?? dish.Name, _words.Rupees(s.Price), !_work.Data.IsSoldOut(dish.Dish.ItemId, s.SizeId)) { Subject = s })];

    /// <summary>The same list stays the same object, so that a window draws nothing again that did not change.</summary>
    private static IReadOnlyList<RowChoice> Keep(RowChoice[] now, IReadOnlyList<RowChoice>? before) => before is not null && now.SequenceEqual(before) ? before : now;

    private string? TakenOf(MenuDish dish) => _work.Drafts.LinesOf(_order).Where(l => l.Content.ItemId == dish.Dish.ItemId).Sum(l => l.Content.Quantity) is > 0 and var count ? DeskWords.Count(count) : null;

    /// <summary>The sizes that are not sold out.</summary>
    private IReadOnlyList<DishSize> SizesOf(MenuDish dish) => [.. dish.Sizes.Where(s => !_work.Data.IsSoldOut(dish.Dish.ItemId, s.SizeId))];

    private string PriceOf(MenuDish dish)
    {
        var lowest = _words.Rupees(dish.Sizes.Min(s => s.Price));
        return dish.Sizes.Count > 1 ? _words["from", ("price", lowest)] : lowest;
    }

    private void RenderOrder()
    {
        _hasTable = FloorData.TableIdOf(_work.Drafts.AttributesOf(_order)) is not null;
        var lines = _work.Drafts.LinesOf(_order);
        _lines.Fill(lines.Select(l => new Row(l.Content.Name)
        {
            Group = _words[l.IsNew ? "lines-new" : _work.Data.IsKitchenTold ? "lines-sent" : "lines-saved"],
            Count = DeskWords.Count(l.Content.Quantity),
            Detail = OrderDrafts.NoteOf(l.Content) is { Length: > 0 } note ? note : null,
            Value = _words.Rupees(LineTotals.TotalOf(l.Content)),
            Badge = l.IsNew && _work.Data.IsSoldOut(l.Content.ItemId, l.Content.VariantId) ? _words["sold-out"] : l.IsChanged && !l.IsNew ? _words["not-sent"] : null,
            Subject = l.Content.LineId,
        }));
        RenderDishes(isNewSearch: false);
        AskPrice([.. lines.Select(l => l.Content)]);
        RenderTotals();
        Refresh();
    }

    private DiscountChoice? Discount => _work.Discounts.GetValueOrDefault(_order.OrderId);

    private decimal DiscountAmount => Discount?.AmountOf(LineTotals.TotalOf(_work.Drafts.LinesOf(_order).Select(l => l.Content))) ?? 0;

    /// <summary>The guests want to know both totals before they say how they pay. The engine works them out, also before the order is saved.</summary>
    private void AskPrice(SaleLine[] lines)
    {
        var discount = DiscountAmount;
        if (_asked is { } last && last.Discount == discount && last.Lines.SequenceEqual(lines)) return;
        var asked = (lines, discount);
        (_asked, _bill) = (asked, null);
        if (lines.Length > 0) _work.Desk.Follow(ReadAsync());

        async Task ReadAsync()
        {
            try
            {
                var price = await _work.Desk.Client.AskAsync(new PriceSale(lines, discount) { SubjectId = _order.OrderId }, _work.Desk.Session).ConfigureAwait(true);
                if (_asked is not { } now || !ReferenceEquals(now.Lines, lines)) return;
                _bill = new BillTotals(price, _work.Data.FindOrder(_order.OrderId)?.Content.Advances ?? []);
                RenderTotals();
            }
            catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException or OperationCanceledException)
            {
                // The next change asks again, and so does the payment.
                if (_asked is { } now && ReferenceEquals(now.Lines, lines)) _asked = null;
            }
        }
    }

    private void RenderTotals()
    {
        if (_lines.Rows.Count == 0)
        {
            _totals.Fill([]);
            return;
        }

        _totals.Fill([Total(PaymentMode.Cash, "pay.cash", PaymentMethod.Cash), Total(PaymentMode.Digital, "pay.digital", PaymentMethod.Card)]);

        Row Total(PaymentMode mode, string key, PaymentMethod method) => new(_words[key])
        {
            Subject = mode,
            Key = DeskKey.F6,
            Value = _bill is null ? "–" : _words.Rupees(_bill.DueFor(method)),
            Detail = _bill is null ? null : _words["pay.tax", ("amount", _words.Rupees(_bill.For(method).Tax))],
            IsFaint = _order.IsNew || _order.HasChanges,
        };
    }

    private Task PayAsync(PaymentMode? mode) => IfSavedAsync(() => _work.PayAsync(_work.Data.FindOrder(_order.OrderId)!, mode));

    private Task ChooseAsync(MenuDish dish)
    {
        var extras = _work.Data.Extras.Where(e => e.GroupIds.Contains(dish.GroupId)).ToArray();
        var sizes = SizesOf(dish);
        if (sizes.Count == 0) _work.Desk.Say($"{dish.Name}: {_words["sold-out"]}", isBad: true);
        else if (dish.Sizes.Count == 1 && extras.Length == 0) return Add(dish, new DishChoice(sizes[0], [], 1, string.Empty));
        else new DishForm(_work.Desk, dish, sizes, extras, choice => Add(dish, choice)).Open();
        return Task.CompletedTask;
    }

    private Task Add(MenuDish dish, DishChoice choice)
    {
        var line = _work.Drafts.Add(_order, _work.Drafts.CreateLine(dish, choice.Size, choice.Extras, choice.Quantity, choice.Note));
        _search.Text = string.Empty;
        RenderOrder();
        _lines.Choose(r => line.Equals(r.Subject));
        return Task.CompletedTask;
    }

    private Task EditAsync()
    {
        // It may have been taken off a moment ago.
        if (ChosenLine is not { } line) return Task.CompletedTask;
        var count = new CountPart(_words["quantity"], line.Content.Quantity);
        var note = new TextPart(_words["note"], OrderDrafts.NoteOf(line.Content));
        var form = new DeskForm(line.Content.Name, count, note);
        form.Do =
        [
            new(_words["change"], DeskKey.Enter, () => Finish(() => _work.Drafts.Change(_order, line.Content.LineId, count.Value!.Value, note.Trimmed)), () => count.Value is not null) { IsMain = true },
            new(_words["remove"], DeskKey.F8, () => Finish(() => _work.Drafts.Remove(_order, line.Content.LineId))) { IsDanger = true },
        ];
        count.Typed = form.Update;
        _work.Desk.Open(form);
        return Task.CompletedTask;

        Task Finish(Action change)
        {
            change();
            _work.Desk.Close(form);
            RenderOrder();
            return Task.CompletedTask;
        }
    }

    private Task StepAsync(int by)
    {
        if (ChosenLine is { } line) _work.Drafts.Change(_order, line.Content.LineId, line.Content.Quantity + by, OrderDrafts.NoteOf(line.Content));
        RenderOrder();
        return Task.CompletedTask;
    }

    private Task RemoveAsync()
    {
        if (ChosenLine is { } line) _work.Drafts.Remove(_order, line.Content.LineId);
        RenderOrder();
        return Task.CompletedTask;
    }

    private Task IfSavedAsync(Func<Task> run)
    {
        if (!_order.HasChanges) return run();
        _work.Desk.Say(_words["save-first"], isBad: true);
        return Task.CompletedTask;
    }

    private Task ChooseTables()
    {
        new TablesForm(_work, _order, TryAsync).Open();
        return Task.CompletedTask;
    }

    private Task SaveAsync() => TryAsync(async () =>
    {
        try
        {
            await SendAsync(null, null).ConfigureAwait(true);
        }
        catch (SiteRefusedException refusal) when (ApprovalForm.Needs(refusal))
        {
            new ApprovalForm(_work.Desk, _work.Data.Staff, _work.Person).Ask("approval", (helper, reason) => TryAsync(() => SendAsync(helper, reason)));
        }
    });

    private async Task SendAsync(DeskPerson? helper, string? reason)
    {
        var isMerged = await _work.Drafts.SaveAsync(_order, helper, reason).ConfigureAwait(true);
        _work.Desk.Say(_words[isMerged ? "order-merged" : _work.Data.IsKitchenTold ? "order-sent" : "order-saved"]);
        RenderOrder();
    }

    /// <summary>Does something with the order, and leaves it when someone else ended it.</summary>
    private async Task TryAsync(Func<Task> run)
    {
        try
        {
            await run().ConfigureAwait(true);
        }
        catch (OrderGoneException)
        {
            await EndAsync().ConfigureAwait(true);
        }
    }

    private async Task EndAsync()
    {
        if (_order.Farewell is { } farewell) _work.Desk.Say(farewell);
        else _work.Desk.Say(_words[_order.HasChanges ? "order-gone-unsaved" : "order-gone"], isBad: true);
        _order.IsLeaving = true;
        await _work.GoBackAsync(_hasTable).ConfigureAwait(true);
        _work.Drafts.Drop(_order);
    }
}
