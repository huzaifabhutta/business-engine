using System.Globalization;
using System.Text.Json;
using App.Desk;
using App.Desk.Connection;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Json;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Orders;

namespace Screens.Restaurant;

/// <summary>All orders with changes that are not saved yet. They are kept on this computer after each change, so a power cut loses nothing.</summary>
internal sealed class OrderDrafts
{
    private const string StoreName = "drafts";
    private const int Tries = 6;
    private static readonly Fulfilment AtOnce = new(FulfilmentMethod.Immediate, null, null, null);
    private readonly Desk _desk;
    private readonly FloorData _data;
    private readonly StaffInfo _person;
    private readonly Dictionary<Guid, OrderChanges> _all;

    public OrderDrafts(Desk desk, FloorData data, StaffInfo person)
    {
        (_desk, _data, _person) = (desk, data, person);
        _all = Read(desk.Store).ToDictionary(d => d.OrderId);
    }

    /// <summary>New orders that nobody else can see yet.</summary>
    /// <param name="tableId">Of this table, or null for those without a table.</param>
    public IReadOnlyList<OrderChanges> FindNew(Guid? tableId) => [.. AllNew.Where(d => tableId is { } id ? OrderTables.Of(d.Attributes).Contains(id) : OrderTables.Of(d.Attributes).Count == 0)];

    /// <summary>New orders that nobody else can see yet, with and without a table.</summary>
    public IReadOnlyList<OrderChanges> AllNew => [.. _all.Values.Where(d => d.IsNew && d.HasChanges)];

    public OrderChanges Create(string channel, Dictionary<string, string> attributes, Fulfilment? fulfilment = null)
    {
        var order = new OrderChanges(_desk.Client.CreateId(), true, channel, fulfilment ?? AtOnce) { Attributes = attributes };
        _all[order.OrderId] = order;
        return order;
    }

    /// <summary>The changes of an order that is open at the site.</summary>
    public OrderChanges Of(OrderInfo order)
    {
        if (!_all.TryGetValue(order.Content.OrderId, out var changes))
            _all[order.Content.OrderId] = changes = new OrderChanges(order.Content.OrderId, false, order.Content.Channel, order.Content.Fulfilment);
        return changes;
    }

    public void Drop(OrderChanges order)
    {
        _all.Remove(order.OrderId);
        Keep();
    }

    public void Keep()
    {
        foreach (var done in _all.Values.Where(d => !d.HasChanges && !d.IsOpen).ToArray()) _all.Remove(done.OrderId);
        _desk.Store.Write(StoreName, JsonSerializer.Serialize(_all.Values.Where(d => d.HasChanges), EngineJson.Options));
    }

    public IReadOnlyDictionary<string, string> AttributesOf(OrderChanges order)
    {
        var all = new Dictionary<string, string>(_data.FindOrder(order.OrderId)?.Content.Attributes ?? new Dictionary<string, string>());
        foreach (var (name, value) in order.Attributes) all[name] = value;
        return all;
    }

    public IReadOnlyList<OrderLine> LinesOf(OrderChanges order)
    {
        var saved = _data.FindOrder(order.OrderId)?.Content.Lines ?? [];
        var known = saved.Select(l => l.LineId).ToHashSet();

        // A line is in both when it was saved, but the answer got lost. What the person sees and changes is the added one.
        return
        [
            .. saved.Where(l => order.Edited.GetValueOrDefault(l.LineId) is not { IsRemoved: true }).Select(l => Find(l.LineId) is { } added
                ? new OrderLine(added, false, true)
                : new OrderLine(Apply(l, order.Edited.GetValueOrDefault(l.LineId)), false, order.Edited.ContainsKey(l.LineId))),
            .. order.Added.Where(l => !known.Contains(l.LineId)).Select(l => new OrderLine(l, true, true)),
        ];

        SaleLine? Find(Guid lineId) => order.Added.FirstOrDefault(l => l.LineId == lineId);
    }

    public SaleLine CreateLine(MenuDish dish, DishSize size, IReadOnlyList<Extra> extras, decimal quantity, string note)
    {
        var attributes = new Dictionary<string, string>();
        if (extras.Count > 0) attributes[LineAttributes.Extras] = string.Join(',', extras.Select(e => e.ExtraId));
        if (note.Length > 0) attributes[LineAttributes.Note] = note;
        var name = string.Join(", ", new[] { dish.Name, size.Name }.Concat(extras.Select(e => e.Name)).Where(part => !string.IsNullOrEmpty(part)));
        return new SaleLine(_desk.Client.CreateId(), dish.Item.ItemId, size.SizeId, null, name, quantity, size.Price + extras.Sum(e => e.Price), 0, dish.Item.TaxCategory)
        {
            Attributes = attributes.Count > 0 ? attributes : null,
        };
    }

    /// <summary>Adds a line. The same dish with the same wishes becomes one line with more of it.</summary>
    /// <returns>The line that has it now.</returns>
    public Guid Add(OrderChanges order, SaleLine line)
    {
        var index = order.Added.FindIndex(l => l.VariantId == line.VariantId && l.UnitPrice == line.UnitPrice && l.Name == line.Name
            && ExtrasOf(l) == ExtrasOf(line) && NoteOf(l) == NoteOf(line));
        if (index < 0) order.Added.Add(line);
        else order.Added[index] = order.Added[index] with { Quantity = order.Added[index].Quantity + line.Quantity };
        Keep();
        return index < 0 ? line.LineId : order.Added[index].LineId;
    }

    /// <summary>Changes a line. What is the same as before is no change.</summary>
    public void Change(OrderChanges order, Guid lineId, decimal quantity, string note)
    {
        if (order.Added.FindIndex(l => l.LineId == lineId) is >= 0 and var index)
        {
            order.Added[index] = Apply(order.Added[index], new LineChange(quantity, note));
        }
        else if (_data.FindOrder(order.OrderId)?.Content.Lines.FirstOrDefault(l => l.LineId == lineId) is { } saved)
        {
            var change = new LineChange(quantity == saved.Quantity ? null : quantity, note == NoteOf(saved) ? null : note);
            if (change is { Quantity: null, Note: null }) order.Edited.Remove(lineId);
            else order.Edited[lineId] = change;
        }

        Keep();
    }

    public void Remove(OrderChanges order, Guid lineId)
    {
        if (order.Added.RemoveAll(l => l.LineId == lineId) == 0) order.Edited[lineId] = new LineChange(null, null, IsRemoved: true);
        Keep();
    }

    /// <summary>Saves the changes.</summary>
    /// <param name="order">The order.</param>
    /// <param name="helper">Who approves it, if not the person who is signed in.</param>
    /// <param name="reason">Why something is taken off that was already started.</param>
    /// <returns>Whether someone else had changed the order in the meantime.</returns>
    public async Task<bool> SaveAsync(OrderChanges order, DeskPerson? helper = null, string? reason = null)
    {
        var isMerged = false;
        for (var attempt = 1; ; attempt++)
        {
            var saved = _data.FindOrder(order.OrderId);
            if (saved is null && !order.IsNew) throw new OrderGoneException();
            var sent = new OrderChanges(order.OrderId, order.IsNew, order.Channel, order.Fulfilment)
            {
                Attributes = new(order.Attributes),
                Added = [.. order.Added],
                Edited = new(order.Edited),
            };
            try
            {
                await SendAsync(ContentOf(order, saved), saved?.Version, helper, reason).ConfigureAwait(true);

                // The list comes first, so that a saved order is never missing from it. If it does not come, saving again is safe.
                await _data.ReadOrdersAsync().ConfigureAwait(true);
                ForgetSent(order, sent);
                Keep();
                return isMerged;
            }
            catch (SiteRefusedException refusal) when (attempt < Tries && refusal.Code is "order.changed-meanwhile" or "order.exists" or "order.finished")
            {
                await _data.ReadOrdersAsync().ConfigureAwait(true);
                if (_data.FindOrder(order.OrderId) is null) throw new OrderGoneException();
                isMerged |= refusal.Code == "order.changed-meanwhile";
            }
        }
    }

    public static string NoteOf(SaleLine line) => line.Attributes?.GetValueOrDefault(LineAttributes.Note) ?? string.Empty;

    private static string ExtrasOf(SaleLine line) => line.Attributes?.GetValueOrDefault(LineAttributes.Extras) ?? string.Empty;

    private Task SendAsync(OrderDraft content, int? basedOn, DeskPerson? helper, string? reason) => basedOn is { } version
        ? _desk.Client.SendAsync(new ChangeOrder(content, version) { Reason = reason }, _desk.Session, helper)
        : _desk.Client.SendAsync(new PlaceOrder(content), _desk.Session, helper);

    private OrderDraft ContentOf(OrderChanges order, OrderInfo? saved)
    {
        var attributes = new Dictionary<string, string>(AttributesOf(order));
        if (saved is null) attributes[OrderAttributes.Waiter] = _person.UserId.ToString("D", CultureInfo.InvariantCulture);
        SaleLine[] lines = [.. LinesOf(order).Select(l => l.Content)];
        return saved is null
            ? new OrderDraft(order.OrderId, order.Channel, lines, order.Fulfilment, [], attributes)
            : saved.Content with { Lines = lines, Attributes = attributes };
    }

    /// <summary>Nobody must be kept from working by what an older or newer app wrote. It is put aside, not deleted.</summary>
    private static OrderChanges[] Read(IDeskStore store)
    {
        if (store.Read(StoreName) is not { } text) return [];
        try
        {
            return JsonSerializer.Deserialize<OrderChanges[]>(text, EngineJson.Options) ?? [];
        }
        catch (JsonException)
        {
            store.Write($"{StoreName}-unreadable", text);
            return [];
        }
    }

    private static SaleLine Apply(SaleLine line, LineChange? change)
    {
        if (change is null) return line;
        if (change.Quantity is { } quantity) line = line with { Quantity = quantity };
        if (change.Note is not { } note) return line;
        var attributes = new Dictionary<string, string>(line.Attributes ?? new Dictionary<string, string>());
        if (note.Length > 0) attributes[LineAttributes.Note] = note;
        else attributes.Remove(LineAttributes.Note);
        return line with { Attributes = attributes.Count > 0 ? attributes : null };
    }

    /// <summary>People go on working while an order is being saved. Only what was sent is saved, and the rest is still a change.</summary>
    private static void ForgetSent(OrderChanges order, OrderChanges sent)
    {
        order.IsNew = false;
        foreach (var (id, change) in sent.Edited) if (order.Edited.GetValueOrDefault(id) == change) order.Edited.Remove(id);
        foreach (var (name, value) in sent.Attributes) if (order.Attributes.GetValueOrDefault(name) == value) order.Attributes.Remove(name);
        foreach (var line in sent.Added)
        {
            var now = order.Added.FirstOrDefault(l => l.LineId == line.LineId);
            if (now is null) order.Edited[line.LineId] = new LineChange(null, null, IsRemoved: true);
            else if (!ReferenceEquals(now, line)) order.Edited[line.LineId] = new LineChange(now.Quantity, NoteOf(now));
            order.Added.RemoveAll(l => l.LineId == line.LineId);
        }
    }
}
