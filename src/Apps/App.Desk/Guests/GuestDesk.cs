using App.Desk.Connection;
using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Calls;
using Engine.Contracts.Catalog;
using Engine.Contracts.Commands;
using Engine.Contracts.Orders;

namespace App.Desk.Guests;

/// <summary>What guests want who order on their own phone: orders that somebody has to look at, and calls.</summary>
internal sealed class GuestDesk
{
    private readonly Desk _desk;
    private readonly Func<IReadOnlyDictionary<string, string>?, string?> _placeOf;
    private readonly Newest<(IReadOnlyList<RequestInfo> Requests, IReadOnlyList<CustomerCall> Calls)> _news;
    private readonly ListPart _list;
    private DeskForm? _listForm;

    /// <param name="desk">The app.</param>
    /// <param name="placeOf">What the staff call the place that an order comes from, or null if it has none.</param>
    /// <param name="cancel">Ends when the person signs out.</param>
    public GuestDesk(Desk desk, Func<IReadOnlyDictionary<string, string>?, string?> placeOf, CancellationToken cancel)
    {
        (_desk, _placeOf) = (desk, placeOf);
        _news = new(
            async () => (await desk.Client.AskAsync(new ListRequests(), cancel).ConfigureAwait(true), await desk.Client.AskAsync(new ListCalls(), cancel).ConfigureAwait(true)),
            answer => Use(answer.Requests, answer.Calls));
        _list = new ListPart(Words["guests.title"], row => Open(row.Subject!)) { WhenEmpty = Words["guests.none"] };
    }

    /// <summary>How many wait, as the line above every screen says it, or null if nobody does.</summary>
    public string? Summary { get; private set; }

    private DeskWords Words => _desk.Words;

    public Task ReadAsync() => _news.ReadAsync();

    /// <summary>Shows who waits. If it is only one, there is nothing to choose.</summary>
    public Task OpenAsync()
    {
        if (_list.Rows is [{ Subject: { } only }]) return Open(only);

        // It begins at the top, wherever somebody was the last time.
        _list.Choose(_ => true);
        _desk.Open(_listForm = new DeskForm(Words["guests.title"], _list));
        return Task.CompletedTask;
    }

    private void Use(IReadOnlyList<RequestInfo> requests, IReadOnlyList<CustomerCall> calls)
    {
        // An answered one only waits for the cloud, and not for the staff.
        RequestInfo[] open = [.. requests.Where(r => r.IsAccepted is null)];
        _list.Fill([.. calls.Select(CreateRow), .. open.Select(CreateRow)]);
        string[] parts =
        [
            .. open.Length > 0 ? [Words["guests.orders", ("count", open.Length)]] : Array.Empty<string>(),
            .. calls.Count > 0 ? [Words["guests.calls", ("count", calls.Count)]] : Array.Empty<string>(),
        ];
        Summary = parts.Length > 0 ? string.Join(" · ", parts) : null;
    }

    private Row CreateRow(CustomerCall call) => new(call.Place) { Badge = TopicOf(call), Detail = Minutes(call.CalledAt), Subject = new Waiting(call.CallId, Call: call) };

    private Row CreateRow(RequestInfo request) => new(PlaceOf(request))
    {
        Detail = $"{string.Join(", ", request.Content.Lines.Select(l => $"{DeskWords.Count(l.Quantity)} × {l.Name}"))} · {Minutes(request.RequestedAt)}",
        Value = Words.Rupees(LineTotals.TotalOf(request.Content.Lines)),
        Subject = new Waiting(request.Content.OrderId, Request: request),
    };

    private Task Open(object subject)
    {
        // A second step, because the list can change just before somebody presses Enter.
        var waiting = (Waiting)subject;
        if (waiting.Call is { } call) Open(call);
        if (waiting.Request is { } request) Open(request);
        return Task.CompletedTask;
    }

    private void Open(CustomerCall call)
    {
        var form = new DeskForm(call.Place);
        var facts = new List<Fact> { new(string.Empty, TopicOf(call), FactKind.Large), new(string.Empty, Minutes(call.CalledAt), FactKind.Hint) };
        if (Words.Find($"call.{call.Topic}-explain") is { } explanation) facts.Add(new(string.Empty, explanation, FactKind.Hint));
        form.Say([.. facts]);
        form.Do = [new(Words.Find($"guests.end-{call.Topic}") ?? Words["guests.going"], DeskKey.Enter, () => AnswerAsync(new EndCall(call.CallId), form)) { IsMain = true }];
        _desk.Open(form);
    }

    private void Open(RequestInfo request)
    {
        var id = request.Content.OrderId;
        var lines = new ListPart(Words["desk.order"]);
        lines.Fill(request.Content.Lines.Select(l => new Row(l.Name)
        {
            Count = DeskWords.Count(l.Quantity),
            Detail = l.Attributes?.GetValueOrDefault(ChoiceAttributes.Note),
            Value = Words.Rupees(LineTotals.TotalOf(l)),
            Subject = l,
        }));
        var form = new DeskForm(PlaceOf(request), lines);
        form.Say(new(Words["total"], Words.Rupees(LineTotals.TotalOf(request.Content.Lines))), new(string.Empty, Minutes(request.RequestedAt), FactKind.Hint));
        form.Do =
        [
            new(Words["guests.accept"], DeskKey.Enter, () => AnswerAsync(new AnswerRequest(id, true, null), form)) { IsMain = true },
            new(Words["guests.refuse"], DeskKey.F8, () => Refuse(id, form)) { IsDanger = true },
        ];
        _desk.Open(form);
    }

    private Task Refuse(Guid orderId, DeskForm order)
    {
        var reason = new TextPart(Words["guests.why"]) { Hint = Words["guests.why-example"] };
        var form = new DeskForm(Words["guests.refuse"], reason);
        form.Do = [new(Words["guests.refuse"], DeskKey.Enter, () => AnswerAsync(new AnswerRequest(orderId, false, reason.Trimmed), form, order), () => reason.Trimmed.Length > 0) { IsMain = true, IsDanger = true }];
        reason.Typed = form.Update;
        _desk.Open(form);
        return Task.CompletedTask;
    }

    private async Task AnswerAsync(ICommand<bool> answer, params DeskForm[] forms)
    {
        try
        {
            await _desk.Client.SendAsync(answer, _desk.Session).ConfigureAwait(true);
        }
        catch (SiteRefusedException)
        {
            // Somebody else was quicker, or the guest took it back. Without a connection, the question stays, and so does the reason.
            await LeaveAsync(forms).ConfigureAwait(true);
            throw;
        }

        await LeaveAsync(forms).ConfigureAwait(true);
    }

    private async Task LeaveAsync(DeskForm[] forms)
    {
        foreach (var form in forms) _desk.Close(form);
        await _desk.ReadGuestsAsync().ConfigureAwait(true);
        if (Summary is null && _listForm is { } list) _desk.Close(list);
    }

    private string TopicOf(CustomerCall call) => Words.Find($"call.{call.Topic}") ?? call.Topic;

    private string PlaceOf(RequestInfo request) => _placeOf(request.Content.Attributes) ?? Words["guests.elsewhere"];

    private string Minutes(DateTimeOffset since) => Words["minutes", ("count", Math.Max(0, (int)(_desk.Time.GetUtcNow() - since).TotalMinutes))];

    /// <summary>One who waits. It stays the same one when its details are read again.</summary>
    private sealed record Waiting(Guid Id, CustomerCall? Call = null, RequestInfo? Request = null)
    {
        public bool Equals(Waiting? other) => other?.Id == Id;

        public override int GetHashCode() => Id.GetHashCode();
    }
}
