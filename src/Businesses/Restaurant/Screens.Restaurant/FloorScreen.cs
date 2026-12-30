using App.Desk.Dialogs;
using App.Desk.Parts;
using App.Desk.Words;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Screens.Restaurant;

/// <summary>Where the guests sit.</summary>
internal sealed class FloorScreen : DeskScreen
{
    private readonly RestaurantWork _work;
    private readonly DeskWords _words;
    private readonly ListPart _tables;
    private readonly TextPart _number;

    public FloorScreen(RestaurantWork work)
    {
        (_work, _words) = (work, work.Desk.Words);
        var noTables = ApprovalForm.IsManager(work.Person) ? $"{_words["no-tables"]} {_words["no-tables-owner"]}" : _words["no-tables"];
        _tables = new ListPart(_words["tables"], row => OpenAsync((Table)row.Subject!)) { Shape = ListShape.Tiles, WhenEmpty = noTables };
        _number = new TextPart(_words["table-number"]) { Longest = 20, List = _tables, Typed = Find };
        Render();
        if (work.LastTable is { } last) _tables.Choose(r => ((Table)r.Subject!).TableId == last.TableId);
    }

    public override string Title => _words["tables"];

    public override IReadOnlyList<Part> Parts => [_tables, _number];

    public override IReadOnlyList<DeskAction> Actions => _tables.Rows.Count > 1 ? [new(_words["join-tables"], DeskKey.F7, JoinTables)] : [];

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
        _tables.Fill(plan.Areas.SelectMany(area => plan.Tables.Where(t => t.AreaId == area.AreaId && (t.IsActive || _work.Data.OrdersOf(t).Count > 0))
            .Select(table => CreateRow(area, table))));
    }

    private Row CreateRow(Area area, Table table)
    {
        var plan = _work.Data.Plan;
        var orders = _work.Data.OrdersOf(table);
        var row = new Row(table.Name) { Group = area.Name, Subject = table, Badge = _work.Drafts.FindNew(table.TableId).Count > 0 ? _words["not-sent"] : null };
        if (orders.Count == 0) return row with { Detail = $"{_words["free"]} · {_words["seats", ("count", table.Seats)]}" };

        // The other tables only point to the first one, so that nobody counts an amount twice.
        var lead = OrderTables.Of(orders[0].Content)[0];
        if (lead != table.TableId && plan.Tables.FirstOrDefault(t => t.TableId == lead) is { } first)
            return row with { IsOn = true, Detail = _words["with-table", ("name", first.Name)] };
        if (orders.Where(o => o.Invoice is not null).OrderBy(o => o.Invoice!.IssuedAt).ToArray() is [var longest, ..] waiting)
        {
            return row with
            {
                IsOn = true,
                Badge = row.Badge ?? _words["pay.to-pay"],
                Value = _words.Rupees(waiting.Sum(RestaurantWork.AmountOf)),
                Detail = $"{_words["pay.awaiting"]} · {_work.Minutes(longest)}",
            };
        }

        var who = orders.Count > 1 ? _words["order-count", ("count", orders.Count)] : _work.WaiterOf(orders[0]);
        return row with
        {
            IsOn = true,
            Value = _words.Rupees(orders.Sum(o => LineTotals.TotalOf(o.Content.Lines))),
            Detail = $"{who} · {_work.Minutes(orders[0].PlacedAt)}",
        };
    }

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
        if (orders.Length == 0) return _work.OpenOrderAsync(_work.Drafts.Create(Channels.DineIn, new() { [OrderAttributes.Table] = $"{table.TableId}" }));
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
