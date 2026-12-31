using App.Desk.Parts;
using App.Desk.Words;
using Modules.Restaurant;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Screens.Restaurant;

/// <summary>The rooms as somebody arranged them, with the state of every table, and the orders without a table beside them.</summary>
internal sealed class FloorScreen : DeskScreen
{
    /// <summary>A table must be wider than this for the name and the amount beside its number.</summary>
    private const double Wide = 150;
    private readonly RestaurantWork _work;
    private readonly DeskWords _words;
    private readonly ListPart _tables;
    private readonly TextPart _number;
    private readonly OtherOrders _others;

    public FloorScreen(RestaurantWork work)
    {
        (_work, _words) = (work, work.Desk.Words);
        var noTables = work.Person.May(RestaurantModule.ManageTables) ? $"{_words["no-tables"]} {_words["no-tables-owner"]}" : _words["no-tables"];
        _tables = new ListPart(_words["tables"], row => OpenAsync((Table)row.Subject!)) { Shape = ListShape.Plan, WhenEmpty = noTables };
        _number = new TextPart(_words["table-number"]) { Longest = 20, List = _tables, Typed = Find, IsQuiet = true };
        _others = new OtherOrders(work);
        Render();
        if (work.LastTable is { } last) _tables.Choose(r => ((Table)r.Subject!).TableId == last.TableId);
    }

    public override string Title => _words["tables"];

    public override IReadOnlyList<Part> Parts => [_tables, _number, _others.List];

    public override IReadOnlyList<DeskAction> Actions =>
        [.. _others.Actions, .. _tables.Rows.Count > 1 ? [new DeskAction(_words["join-tables"], DeskKey.F7, JoinTables)] : Array.Empty<DeskAction>()];

    internal override Func<Task>? Back => _number.Text.Length == 0 ? null : () =>
    {
        _number.Text = string.Empty;
        Activate(_tables);
        return Task.CompletedTask;
    };

    internal override Task UpdateAsync(string? type)
    {
        Render();
        return Task.CompletedTask;
    }

    private void Render()
    {
        // A table that was taken off the plan is still shown while guests sit there.
        var plan = _work.Data.Plan;
        var pages = new List<PlanPage>();
        var rows = new List<Row>();
        foreach (var area in plan.Areas)
        {
            Row[] here = [.. plan.Tables.Where(t => t.AreaId == area.AreaId && (t.IsActive || _work.Data.OrdersOf(t).Count + _work.Data.PaidAt(t).Count > 0)).Select(t => CreateRow(area, t))];
            if (here.Length == 0) continue;
            rows.AddRange(here);
            pages.Add(Draw(area, here));
        }

        _tables.Summary = Summarise(rows);
        _tables.Fill(rows, pages);
        _others.Render();
    }

    private PlanPage Draw(Area area, Row[] rows)
    {
        var tables = rows.Where(r => r.Spot is not null).Select(r => ((Table)r.Subject!, r.Tone)).ToArray();
        var joined = _work.Data.Orders.Where(o => OrderTables.Of(o.Content).Count > 1).Select(o => ((IReadOnlyCollection<Guid>)OrderTables.Of(o.Content), _work.Data.StateOf([o])))
            .Concat(_work.Data.Paid.Where(p => p.TableIds.Count > 1).Select(p => ((IReadOnlyCollection<Guid>)p.TableIds, _work.Data.StateOf([], p))));
        var worst = new[] { RowTone.Late, RowTone.Ready, RowTone.Due }.FirstOrDefault(tone => rows.Any(r => r.Tone == tone));
        return RoomPlan.Draw(area, tables, _work.Data.Plan.Parts.Where(p => p.AreaId == area.AreaId), joined, _words) with { Tone = worst, Sign = SignOf(worst) };
    }

    private string? SignOf(RowTone tone) => tone switch
    {
        RowTone.Late => _words["late"],
        RowTone.Ready => _words["ready"],
        RowTone.Due => _words["pay.to-pay"],
        _ => null,
    };

    private string Summarise(List<Row> rows)
    {
        var (taken, due) = (rows.Count(r => r.IsOn), rows.Count(r => r.Tone == RowTone.Due && !IsBesideLead(r)));
        string[] counts = [_words["tables-free", ("count", rows.Count - taken)], _words["tables-taken", ("count", taken)], .. due > 0 ? [_words["tables-due", ("count", due)]] : Array.Empty<string>()];
        return string.Join(" · ", counts);
    }

    private bool IsBesideLead(Row row) => row.Subject is Table table && _work.Data.OrdersOf(table) is [var first, ..] && OrderTables.Of(first.Content)[0] != table.TableId;

    private Row CreateRow(Area area, Table table)
    {
        var orders = _work.Data.OrdersOf(table);
        var paid = _work.Data.PaidAt(table);
        var hasNew = _work.Drafts.FindNew(table.TableId).Count > 0;

        // A table that was taken off the plan has no place there any more.
        var spot = table.IsActive ? RoomPlan.SpotOf(table) : null;
        var row = new Row(table.Name) { Group = area.Name, Subject = table, Badge = hasNew ? _words["not-sent"] : null, Tone = _work.Data.StateOf(orders, paid) };
        if (orders.Count == 0 && paid.Count > 0) return DescribePaid(row, spot, paid[0]);
        if (orders.Count == 0) return row with { Detail = $"{_words["free"]} · {_words["seats", ("count", table.Seats)]}", Spot = Write(hasNew ? _words["not-sent"] : null) };

        // The other tables only point to the first one, so that nobody counts an amount twice.
        var lead = OrderTables.Of(orders[0].Content)[0];
        if (lead != table.TableId && _work.Data.Plan.Tables.FirstOrDefault(t => t.TableId == lead) is { } first)
        {
            var with = _words["with-table", ("name", first.Name)];
            return row with { IsOn = true, Detail = with, Spot = Write(with) };
        }

        var who = orders.Count > 1 ? _words["order-count", ("count", orders.Count)] : _work.WaiterOf(orders[0]);
        var isWide = spot?.Width > Wide;
        if (orders.Where(o => o.Invoice is not null).OrderBy(o => o.Invoice!.IssuedAt).ToArray() is [var longest, ..] waiting)
        {
            var amount = _words.Rupees(waiting.Sum(RestaurantWork.AmountOf));
            var since = _work.Minutes(longest);
            return row with
            {
                IsOn = true,
                Badge = row.Badge ?? _words["pay.to-pay"],
                Value = amount,
                Detail = $"{_words["pay.awaiting"]} · {since}",
                Spot = Write(isWide ? $"{_words["pay.to-pay"]} · {since}" : $"{amount}\n{since}", who, amount),
            };
        }

        var (total, minutes) = (_words.Rupees(orders.Sum(o => LineTotals.TotalOf(o.Content.Lines))), _work.Minutes(orders[0].PlacedAt));
        return row with { IsOn = true, Value = total, Detail = $"{who} · {minutes}", Spot = Write(minutes, who, total) };

        // Food that waits matters more than how long the guests have been here.
        RowSpot? Write(string? below, string? corner = null, string? otherCorner = null) => spot is null ? null : spot with
        {
            Below = hasNew ? _words["not-sent"] : row.Tone is RowTone.Late or RowTone.Ready && corner is not null ? SignOf(row.Tone) : below,
            Corner = spot.Width > Wide ? corner : null,
            OtherCorner = spot.Width > Wide ? otherCorner : null,
        };
    }

    /// <summary>These guests have paid. What is left to know is whether their food came.</summary>
    private Row DescribePaid(Row row, RowSpot? spot, PaidTable paid)
    {
        var lead = _work.Data.Plan.Tables.FirstOrDefault(t => t.TableId == paid.TableIds[0]);
        var cooking = _work.Data.CookingOf([], [paid]) switch { RowTone.Late => _words["late"], RowTone.Ready => _words["ready"], RowTone.Busy => _words["cooking"], _ => null };
        var words = lead is not null && !lead.TableId.Equals(((Table)row.Subject!).TableId) ? _words["with-table", ("name", lead.Name)]
            : cooking is null ? _words["table.paid"] : $"{_words["table.paid"]} · {cooking}";
        var who = _work.Data.NameOf(paid.WaiterId) ?? _words["by-guest"];
        return row with
        {
            IsOn = true,
            Badge = row.Badge ?? _words["table.paid"],
            Detail = cooking is null ? $"{who} · {_work.Minutes(paid.PaidAt)}" : $"{who} · {cooking}",
            Spot = spot is null ? null : spot with { Below = row.Badge ?? words, Corner = spot.Width > Wide ? who : null },
        };
    }

    /// <summary>Guests who paid may still sit there. Whoever knows that they left frees the table, and they can also order once more.</summary>
    private void AskAboutPaid(Table table)
    {
        var form = new DeskForm(_words["table", ("name", table.Name)]);
        form.Say(new Fact(string.Empty, _words["table.paid-hint"]));
        form.Do =
        [
            new(_words["new-order"], DeskKey.F5, () =>
            {
                _work.Desk.Close(form);
                return OpenNewAsync(table);
            }),
            new(_words["table.free"], DeskKey.Enter, async () =>
            {
                await _work.Desk.Client.SendAsync(new FreeTable(table.TableId), _work.Desk.Session).ConfigureAwait(true);
                _work.Desk.Close(form);
            }) { IsMain = true },
        ];
        _work.Desk.Open(form);
    }

    private Task OpenNewAsync(Table table) => _work.OpenOrderAsync(_work.Drafts.Create(Channels.DineIn, new() { [OrderAttributes.Table] = $"{table.TableId}" }));

    /// <summary>New guests who need several tables.</summary>
    private Task JoinTables()
    {
        new TablesForm(_work, null, TryAsync).Open();
        return Task.CompletedTask;

        async Task TryAsync(Func<Task> run)
        {
            try
            {
                await run().ConfigureAwait(true);
            }
            catch (OrderGoneException)
            {
                _work.Desk.Say(_words["order-gone"], isBad: true);
            }
        }
    }

    /// <summary>The first table that begins with it. They are sorted by name, so "1" comes before "10".</summary>
    private void Find()
    {
        var text = _number.Trimmed;
        if (text.Length > 0) _tables.Choose(r => r.Title.StartsWith(text, StringComparison.CurrentCultureIgnoreCase));
    }

    private Task OpenAsync(Table table)
    {
        // What was typed belongs to no table.
        var text = _number.Trimmed;
        if (ReferenceEquals(Active, _number) && !table.Name.StartsWith(text, StringComparison.CurrentCultureIgnoreCase))
        {
            _work.Desk.Say(_words["nothing-found"], isBad: true);
            return Task.CompletedTask;
        }

        _work.LastTable = table;
        OrderChanges[] orders = [.. _work.Data.OrdersOf(table).Select(_work.Drafts.Of), .. _work.Drafts.FindNew(table.TableId)];
        if (orders.Length == 0 && _work.Data.PaidAt(table).Count > 0)
        {
            AskAboutPaid(table);
            return Task.CompletedTask;
        }

        if (orders.Length == 0) return OpenNewAsync(table);
        if (orders.Length == 1) return _work.OpenOrderAsync(orders[0]);

        var list = new ListPart(_words["tables"], row => _work.OpenOrderAsync((OrderChanges)row.Subject!));
        list.Fill(orders.Select(order => _work.Data.FindOrder(order.OrderId) is { } saved
            ? new Row(_words.Rupees(RestaurantWork.AmountOf(saved)))
            {
                Subject = order,
                Detail = $"{(saved.Invoice is null ? _work.WaiterOf(saved) : _words["pay.awaiting"])} · {_work.Minutes(saved)}",
            }
            : new Row(_words["not-sent"]) { Subject = order }));
        _work.Desk.Open(new DeskForm(_words["table", ("name", table.Name)], list));
        return Task.CompletedTask;
    }
}
