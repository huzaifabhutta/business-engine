using App.Desk;
using App.Desk.Connection;
using App.Desk.Dialogs;
using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Orders;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Screens.Restaurant;

/// <summary>An order goes to another table, into another order, or nowhere.</summary>
/// <param name="work">What the screens share.</param>
/// <param name="order">The order.</param>
/// <param name="tryAsync">Does something and leaves the order when someone else ended it.</param>
internal sealed class OrderEnding(RestaurantWork work, OrderChanges order, Func<Func<Task>, Task> tryAsync)
{
    private Desk Desk => work.Desk;

    private DeskWords Words => work.Desk.Words;

    public Task MoveOrJoinAsync()
    {
        var list = new ListPart(Words["move"], row => row.Subject is Table table ? tryAsync(() => MoveAsync(table)) : ConfirmJoin((OrderInfo)row.Subject!, row.Title)) { Shape = ListShape.Tiles };
        list.Fill(
        [
            .. work.Data.Plan.Tables.Where(t => t.IsActive && work.Data.OrdersOf(t).Count == 0).Select(t => new Row(t.Name) { Group = Words["move-to"], Subject = t }),
            .. work.Data.Orders.Where(o => o.Content.OrderId != order.OrderId).Select(o => new Row(work.TitleOf(o.Content.Channel, o.Content.Attributes))
            {
                Group = Words["join-with"], Value = Words.Rupees(LineTotals.TotalOf(o.Content.Lines)), Subject = o,
            }),
        ]);
        var form = new DeskForm(Words["move"], list);
        form.Say(new Fact(string.Empty, Words["move-explain"], FactKind.Hint));
        Desk.Open(form);
        return Task.CompletedTask;
    }

    public Task CancelAsync()
    {
        var reason = new TextPart(Words["cancel-why"]);
        var form = new DeskForm(Words["cancel-order"], reason);
        form.Do = [new(Words["cancel-order"], DeskKey.Enter, () => tryAsync(TryCancelAsync), () => reason.Trimmed.Length > 0) { IsMain = true, IsDanger = true }];
        reason.Typed = form.Update;
        Desk.Open(form);
        return Task.CompletedTask;

        async Task TryCancelAsync()
        {
            try
            {
                await EndAsync(null, reason.Trimmed).ConfigureAwait(true);
            }
            catch (SiteRefusedException refusal) when (ApprovalForm.Needs(refusal))
            {
                Desk.Close(form);
                new ApprovalForm(Desk, work.Data.Staff, work.Person).Ask("approval", EndAsync, reason.Trimmed);
            }
        }
    }

    private async Task MoveAsync(Table table)
    {
        order.Attributes[OrderAttributes.Table] = $"{table.TableId}";
        try
        {
            await work.Drafts.SaveAsync(order).ConfigureAwait(true);
        }
        catch
        {
            order.Attributes.Remove(OrderAttributes.Table);
            throw;
        }

        work.LastTable = table;
        Desk.Say(Words["moved", ("name", Words["table", ("name", table.Name)])]);
        await work.OpenOrderAsync(order).ConfigureAwait(true);
    }

    private Task ConfirmJoin(OrderInfo other, string name)
    {
        var form = new DeskForm(Words["join-with"]) { Do = [new(Words["join"], DeskKey.Enter, () => tryAsync(() => JoinAsync(other, name))) { IsMain = true }] };
        form.Say(
        [
            new(string.Empty, Words["join-sure", ("name", name)]),
            .. work.Drafts.LinesOf(order).Select(l => new Fact($"{DeskWords.Count(l.Content.Quantity)} ×", l.Content.Name)),
        ]);
        Desk.Open(form);
        return Task.CompletedTask;
    }

    private async Task JoinAsync(OrderInfo other, string name)
    {
        var from = work.Data.FindOrder(order.OrderId) ?? throw new OrderGoneException();
        var into = work.Data.FindOrder(other.Content.OrderId) ?? other;
        await LeaveAsync(Words["joined", ("name", name)], () => Desk.Client.SendAsync(new JoinOrders(into.Content.OrderId, into.Version, from.Content.OrderId, from.Version), Desk.Session)).ConfigureAwait(true);
        await work.OpenOrderAsync(work.Drafts.Of(work.Data.FindOrder(into.Content.OrderId) ?? into)).ConfigureAwait(true);
        work.Drafts.Drop(order);
    }

    private async Task EndAsync(DeskPerson? helper, string reason)
    {
        var hasTable = FloorData.TableIdOf(work.Drafts.AttributesOf(order)) is not null;
        await LeaveAsync(Words["order-cancelled"], () => Desk.Client.SendAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Cancelled, null, reason), Desk.Session, helper)).ConfigureAwait(true);
        await work.GoBackAsync(hasTable).ConfigureAwait(true);
        work.Drafts.Drop(order);
    }

    /// <summary>The end of the order is no surprise while this runs.</summary>
    private async Task LeaveAsync(string farewell, Func<Task> send)
    {
        order.IsLeaving = true;
        try
        {
            await send().ConfigureAwait(true);
        }
        catch (Exception problem)
        {
            order.IsLeaving = false;
            if (problem is NoConnectionException) order.Farewell = farewell;
            throw;
        }

        Desk.Say(farewell);
        await work.Data.ReadOrdersAsync().ConfigureAwait(true);
    }
}
