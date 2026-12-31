using App.Desk;
using App.Desk.Connection;
using App.Desk.Dialogs;
using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;

namespace Screens.Restaurant;

/// <summary>An order is cancelled.</summary>
/// <param name="work">What the screens share.</param>
/// <param name="order">The order.</param>
/// <param name="tryAsync">Does something and leaves the order when someone else ended it.</param>
internal sealed class OrderEnding(RestaurantWork work, OrderChanges order, Func<Func<Task>, Task> tryAsync)
{
    private Desk Desk => work.Desk;

    private DeskWords Words => work.Desk.Words;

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
                new ApprovalForm(Desk, work.Data.Staff, work.Person).Ask("approval", EnginePermissions.CancelStarted, EndAsync, reason.Trimmed);
            }
        }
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
