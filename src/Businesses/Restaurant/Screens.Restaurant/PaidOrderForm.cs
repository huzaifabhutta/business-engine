using App.Desk.Parts;
using App.Desk.Words;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Tables;

namespace Screens.Restaurant;

/// <summary>What is left to do for guests who paid before their food came.</summary>
/// <param name="work">What the screens share.</param>
internal sealed class PaidOrderForm(RestaurantWork work)
{
    private readonly DeskWords _words = work.Desk.Words;

    /// <summary>What such an order is called. Its tickets still know who it is for.</summary>
    public static string TitleOf(IReadOnlyList<KitchenTicket> tickets, DeskWords words)
    {
        var guests = tickets[0].Guests;
        return guests.Table is { } table ? words["table", ("name", table)] : guests.Customer ?? words[guests.Channel];
    }

    /// <summary>The word for how far the kitchen is with it.</summary>
    public static string StateOf(RestaurantWork work, PaidTable paid) =>
        work.Data.CookingOf([], [paid]) switch { RowTone.Late => "late", RowTone.Ready => "ready", _ => "cooking" };

    /// <summary>Opens a paid order.</summary>
    /// <param name="orderId">The order.</param>
    public void Open(Guid orderId)
    {
        if (work.Data.Paid.FirstOrDefault(p => p.OrderId == orderId) is not { } paid) return;
        if (work.Data.Plan.Tables.FirstOrDefault(t => paid.TableIds.Contains(t.TableId)) is { } table) Open(table);
        else OpenAway(paid);
    }

    /// <summary>Guests who paid may still sit there. Whoever knows that they left frees the table, and they can also order once more.</summary>
    /// <param name="table">Their table.</param>
    public void Open(Table table)
    {
        var form = new DeskForm(_words["table", ("name", table.Name)]);
        form.Say(new Fact(string.Empty, _words["table.paid-hint"]));
        form.Do =
        [
            new(_words["new-order"], DeskKey.F5, () =>
            {
                work.Desk.Close(form);
                return work.OpenNewAsync(table);
            }),
            new(_words["table.free"], DeskKey.Enter, async () =>
            {
                await work.Desk.Client.SendAsync(new FreeTable(table.TableId), work.Desk.Session).ConfigureAwait(true);
                work.Desk.Close(form);
            }) { IsMain = true },
        ];
        work.Desk.Open(form);
    }

    /// <summary>Somebody waits at the counter. Once everything is ready, it is handed over.</summary>
    private void OpenAway(PaidTable paid)
    {
        var tickets = work.Data.TicketsOf(paid.OrderId);
        if (tickets.Count == 0) return;
        var form = new DeskForm(TitleOf(tickets, _words));
        form.Say(new Fact(_words["table.paid"], _words[StateOf(work, paid)]));
        form.Do =
        [
            new(_words["waiter.mark-served"], DeskKey.Enter, async () =>
            {
                long[] numbers = [.. work.Data.TicketsOf(paid.OrderId).Select(t => t.Number)];
                await work.Desk.Client.SendAsync(new ServeTickets(numbers, true), work.Desk.Session).ConfigureAwait(true);
                work.Desk.Close(form);
            }, () => work.Data.TicketsOf(paid.OrderId).All(t => t.DoneAt is not null)) { IsMain = true },
        ];
        work.Desk.Open(form);
    }
}
