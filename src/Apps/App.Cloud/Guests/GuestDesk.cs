using System.Security.Cryptography;
using System.Text;
using App.Cloud.Requests;
using App.Screens;
using Engine.Contracts.Catalog;
using Engine.Contracts.Commands;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Runtime.Calls;
using Engine.Runtime.Catalog;
using Engine.Runtime.Modules;
using Engine.Runtime.Queries;
using Engine.Runtime.Requests;
using Engine.Runtime.Security;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;
using Engine.Storage;
using Modules.SelfOrdering;
using Modules.SelfOrdering.Spots;

namespace App.Cloud.Guests;

/// <summary>Does what a guest asks for. The code says where they are, and nothing that the phone says about itself is believed.</summary>
/// <param name="database">The database of the cloud.</param>
/// <param name="time">The clock.</param>
/// <param name="modules">The modules of the program.</param>
/// <param name="requests">Brings orders and calls to the sites.</param>
/// <param name="businesses">The kinds of business that have pages.</param>
internal sealed class GuestDesk(IEngineDatabase database, TimeProvider time, ModuleHost modules, RequestDesk requests, IReadOnlyList<BusinessPages> businesses) : IDisposable
{
    private const int ShortestSecret = 32;
    private const int LongestSecret = 100;

    /// <summary>A guest orders for the place where they are, or takes it along at once.</summary>
    private static readonly Fulfilment AtOnce = new(FulfilmentMethod.Immediate, null, null, null);

    private readonly PublicQueries _queries = new(database, time, modules);
    private readonly CatalogReader _catalog = new(database, time, modules);
    private readonly SiteInfoReader _sites = new(database, modules);
    private readonly SenderReader _senders = new(database, time);
    private readonly SystemIdSource _ids = new(time);
    private readonly GuestLimits _limits = new();

    public async Task<GuestCatalog> ReadCatalogAsync(GuestQuestion question, CancellationToken cancel)
    {
        var guest = await OpenAsync(question.Code, question.Phone, GuestAction.Look, cancel).ConfigureAwait(false);
        var site = await _sites.ReadAsync(guest.BusinessId, guest.SiteId, Guid.Empty, null, null, cancel).ConfigureAwait(false);
        var kind = businesses.FirstOrDefault(b => b.Applications.ContainsKey("guest") && site.Modules.Contains(b.Name))?.Name;
        return new GuestCatalog(site.BusinessName, guest.Spot.Name, site.Language, kind, await _catalog.ReadAsync(guest.BusinessId, guest.SiteId, cancel).ConfigureAwait(false));
    }

    public async Task<GuestState> ReadStateAsync(GuestQuestion question, CancellationToken cancel) =>
        await ReadStateAsync(await OpenAsync(question.Code, question.Phone, GuestAction.Follow, cancel).ConfigureAwait(false), cancel).ConfigureAwait(false);

    public async Task<ChoicePrice> PriceAsync(GuestBasket basket, CancellationToken cancel)
    {
        var guest = await OpenAsync(basket.Code, basket.Phone, GuestAction.Price, cancel).ConfigureAwait(false);
        return await _catalog.PriceAsync(guest.BusinessId, guest.SiteId, Check(basket.Choices), _ids, cancel).ConfigureAwait(false);
    }

    public async Task<GuestState> OrderAsync(GuestOrder order, CancellationToken cancel)
    {
        var guest = await OpenAsync(order.Code, order.Phone, GuestAction.Order, cancel).ConfigureAwait(false);
        var choices = Check(order.Choices);
        var id = CreateOrderId(guest, order.Attempt);
        var request = new RequestChoices(id, guest.Spot.Channel, AtOnce, guest.Spot.Attributes, choices) { Sender = guest.Sender };
        try
        {
            await requests.ChooseAsync(guest.BusinessId, guest.SiteId, request, cancel).ConfigureAwait(false);
        }
        catch (CommandRefusedException refusal) when (refusal.Code == "order.exists")
        {
            // The first answer got lost on the way, and the phone asked again.
        }

        return await ReadStateAsync(guest, cancel).ConfigureAwait(false);
    }

    public async Task<GuestState> WithdrawAsync(GuestWithdrawal withdrawal, CancellationToken cancel)
    {
        var guest = await OpenAsync(withdrawal.Code, withdrawal.Phone, GuestAction.Order, cancel).ConfigureAwait(false);
        await requests.WithdrawAsync(guest.BusinessId, guest.SiteId, new WithdrawRequest(withdrawal.OrderId) { Sender = guest.Sender }, cancel).ConfigureAwait(false);
        return await ReadStateAsync(guest, cancel).ConfigureAwait(false);
    }

    public async Task<GuestState> CallAsync(GuestCall call, CancellationToken cancel)
    {
        var guest = await OpenAsync(call.Code, call.Phone, GuestAction.Call, cancel).ConfigureAwait(false);

        // The word appears on the screens of the staff.
        if (!CallTopics.All.Contains(call.Topic)) throw new CommandRefusedException("request.invalid", "Nobody can be called for this.");
        await requests.CallAsync(
            guest.BusinessId, guest.SiteId, new CallStaff(Guid.NewGuid(), call.Topic, guest.Spot.Name, guest.Spot.Attributes), cancel).ConfigureAwait(false);
        return await ReadStateAsync(guest, cancel).ConfigureAwait(false);
    }

    public void Dispose() => _limits.Dispose();

    private static CatalogChoice[] Check(IReadOnlyList<CatalogChoice?> choices)
    {
        CatalogChoice[] known = [.. choices.OfType<CatalogChoice>()];
        return known.Length == choices.Count ? known : throw new CommandRefusedException("request.invalid", "A choice is empty.");
    }

    /// <summary>Finds out where the guest is. Everything goes through here.</summary>
    private async Task<Guest> OpenAsync(string code, string phone, GuestAction action, CancellationToken cancel)
    {
        if (phone.Length is < ShortestSecret or > LongestSecret) throw new CommandRefusedException("request.invalid", "The secret of the phone has a wrong length.");
        if (!SpotCode.TryRead(code, out var read)) throw UnknownCode();
        try
        {
            var spot = await _queries.AskAsync(new OpenSpot(code), read.BusinessId, read.SiteId, cancel).ConfigureAwait(false);
            var guest = new Guest(read.BusinessId, read.SiteId, spot, LongSecret.Hash(new SecretText(phone)));
            _limits.Require(action, guest.Sender, spot.SpotId);
            return guest;
        }
        catch (CommandRefusedException refusal) when (refusal.Code is "settings.missing" or "module.off" or "module.missing")
        {
            // Nobody learns from an invented code which businesses there are.
            throw UnknownCode();
        }
    }

    private async Task<GuestState> ReadStateAsync(Guest guest, CancellationToken cancel)
    {
        var view = await _senders.ReadAsync(guest.BusinessId, guest.SiteId, guest.Sender, guest.Spot.Name, cancel).ConfigureAwait(false);
        return new GuestState(
            view.IsOpen, [.. view.Requests.Select(r => new GuestRequestView(r.OrderId, r.State, r.AnswerBy, r.Reason, GuestLine.CreateAll(r.Lines)))],
            [.. view.Orders.Select(o => new GuestOrderView(o.OrderId, o.Status, o.IsPaid, GuestLine.CreateAll(o.Lines)))],
            [.. view.Calls.Where(c => c.Call.Topic != CallTopics.Paused).Select(c => new GuestCallView(c.Call.Topic, c.Call.CalledAt, c.IsEnded))],
            view.Calls.Any(c => c.Call.Topic == CallTopics.Paused && !c.IsEnded));
    }

    /// <summary>The phone does not choose the ID, because the one of somebody else would be in the way. The same attempt always gets the same one.</summary>
    private static Guid CreateOrderId(Guest guest, Guid attempt) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"{guest.BusinessId} {guest.SiteId} {guest.Sender} {attempt}")).AsSpan(0, 16));

    private static CommandRefusedException UnknownCode() => new("selfordering.code-unknown", "This code is no longer valid. Ask the staff.");

    /// <summary>A phone at a spot.</summary>
    private sealed record Guest(Guid BusinessId, Guid SiteId, Spot Spot, string Sender);
}
