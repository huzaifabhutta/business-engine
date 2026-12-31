using App.Desk.Connection;
using App.Desk.Parts;
using App.Desk.Words;
using App.Site.Printing;
using Engine.Contracts.Cash;
using Engine.Contracts.Security;

namespace App.Desk.Closing;

/// <summary>
/// The cash of the day. The expected amount never reaches this screen before the counted one was sent, so nobody can count towards it.
/// </summary>
internal sealed class CashScreen : DeskScreen
{
    private readonly Desk _desk;
    private readonly CashCounts _counts;
    private readonly Func<DateOnly, Task>? _openReports;
    private readonly DeskWords _words;
    private readonly ListPart _drawers;
    private readonly ListPart _held;
    private readonly ListPart _due;
    private readonly ListPart _moves;
    private readonly IReadOnlyList<StaffInfo> _staff;
    private OpenDay? _day;
    private DayClosing? _result;
    private IReadOnlyDictionary<Guid, string> _names = new Dictionary<Guid, string>();
    private bool _hasDrawer;
    private int _asked;
    private int _answered;

    /// <param name="desk">The app.</param>
    /// <param name="staff">Everyone who works here.</param>
    /// <param name="counts">What was counted already.</param>
    /// <param name="openReports">Shows the reports of a day, or null if this person may not see them.</param>
    /// <param name="pay">Goes to where the money for an order is taken.</param>
    public CashScreen(Desk desk, IReadOnlyList<StaffInfo> staff, CashCounts counts, Func<DateOnly, Task>? openReports, Func<Guid, Task>? pay)
    {
        _staff = staff;
        (_desk, _counts, _openReports, _words) = (desk, counts, openReports, desk.Words);
        _drawers = new ListPart(_words["column.CashHolder"], row => CountAsync((Guid)row.Subject!, row.Title));

        _held = new ListPart(_words["cash.held"], row => ReceiveAsync((HeldAmount)row.Subject!));
        _moves = new ListPart(_words["cash.moves"]) { Shape = ListShape.Wide, WhenEmpty = _words["cash.no-moves"] };

        // Once the day is closed, they belong to the next one.
        _due = new ListPart(_words["cash.due"], row => _result is null && pay is not null && ((DueInvoice)row.Subject!).OrderId is { } orderId ? pay(orderId) : Task.CompletedTask);
    }

    public override string Title => _result is { } closed ? _words["cash.closed", ("date", DeskWords.Day(closed.BusinessDate))]
        : _day is null ? _words["cash"] : _words["cash.day", ("date", DeskWords.Day(_day.BusinessDate))];

    public override IReadOnlyList<Fact> Facts
    {
        get
        {
            if (_result is { } closed) return [.. closed.Holders.SelectMany(ShowResult), .. DueHint];
            if (_day is null) return [];
            var date = ("date", (object)DeskWords.Day(_day.BusinessDate));
            var facts = new List<Fact>();
            if (_day.IsEarlier) facts.Add(new Fact(string.Empty, _words["cash.earlier", date], FactKind.Warning));
            facts.Add(_day.CanClose ? new(string.Empty, _words["cash.close-hint"], FactKind.Hint) : new(string.Empty, _words["cash.not-started", date], FactKind.Warning));
            if (_day is { CanClose: true, IsEarlier: false } && Own is { HasOpeningFloat: false }) facts.Add(new Fact(string.Empty, _words["cash.no-float"], FactKind.Warning));
            if (_day.OpenOrders > 0) facts.Add(new Fact(string.Empty, _words["cash.open-orders", ("count", _day.OpenOrders)], FactKind.Warning));
            facts.AddRange(DueHint);
            return facts;
        }
    }

    public override IReadOnlyList<Part> Parts => _result is not null ? [_due] : _day is not null ? [.. _day.CanClose ? [_drawers] : Array.Empty<Part>(), .. _held.Rows.Count > 0 ? [_held] : Array.Empty<Part>(), _due, _moves] : [];

    public override IReadOnlyList<DeskAction> Actions
    {
        get
        {
            if (_result is { } closed)
            {
                return
                [
                    .. _openReports is null ? Array.Empty<DeskAction>() : [new(_words["cash.to-reports"], DeskKey.Enter, () => _openReports(closed.BusinessDate)) { IsMain = true }],
                    new(_words["cash.next-day"], DeskKey.F5, NextDayAsync) { IsMain = _openReports is null },
                ];
            }

            if (_day is null) return [];
            var needsOpening = !_day.IsEarlier && Own is not { HasOpeningFloat: true };
            return
            [
                .. _day.IsEarlier ? Array.Empty<DeskAction>() :
                [
                    // They would belong to today, and this page would not show them.
                    new(_words["cash.OpeningFloat"], DeskKey.F5, () => MoveAsync(CashMoveKind.OpeningFloat), () => needsOpening) { IsMain = needsOpening },
                    new(_words["cash.PaidIn"], DeskKey.F6, () => MoveAsync(CashMoveKind.PaidIn)),
                    new(_words["cash.PaidOut"], DeskKey.F7, () => MoveAsync(CashMoveKind.PaidOut)),
                ],
                .. _day.CanClose
                    ? [new(_words["cash.close"], DeskKey.F8, ConfirmAsync, () => Holders.All(h => _counts.Find(_day.BusinessDate, h.HolderId) is not null)) { IsMain = !needsOpening }]
                    : Array.Empty<DeskAction>(),
                .. _hasDrawer ? [new(_words["cash.open-drawer"], DeskKey.Plus, OpenDrawerAsync)] : Array.Empty<DeskAction>(),
            ];
        }
    }

    private Fact[] DueHint => _due.Rows.Count > 0 ? [new(string.Empty, _words["cash.due-hint"], FactKind.Hint)] : [];

    /// <summary>The drawer of this computer, or null while it had no cash on this day.</summary>
    private CashHolder? Own => _day?.Holders.FirstOrDefault(h => h.HolderId == Me);

    private Guid Me => _desk.Client.Identity.DeviceId;

    private IReadOnlyList<CashHolder> Holders => _day!.Holders.Count > 0 ? _day.Holders : [new CashHolder(Me, _words["cash.this-drawer"], false)];

    internal override Task OpenAsync() => ReadAsync();

    internal override Task UpdateAsync(string? type) =>
        type is null || type.Split('.')[0] is "sale" or "cash" or "order" or "day" ? ReadAsync() : Task.CompletedTask;

    private async Task ReadAsync()
    {
        // Several can be under way. An old answer must not take the place of a newer one, but until that one is here, it is the best there is.
        var turn = ++_asked;
        var day = await _desk.Client.AskAsync(new ReadOpenDay(), _desk.Session).ConfigureAwait(true);
        var printers = await _desk.Client.AskAsync(new ReadPrinters(), _desk.Session).ConfigureAwait(true);
        if (turn < _answered) return;
        _answered = turn;
        (_day, _hasDrawer) = (day, printers.Stations.Any(s => s.DeviceId == Me && s.HasDrawer));
        Render();
    }

    private void Render()
    {
        var date = _day!.BusinessDate;
        _drawers.Fill(Holders.Select(h => new Row(h.Name)
        {
            Subject = h.HolderId,
            IsOn = _counts.Find(date, h.HolderId) is not null,
            Detail = _counts.Find(date, h.HolderId) is { } counted ? _words["cash.counted", ("amount", _words.Rupees(counted))] : _words["cash.not-counted"],
        }));
        _moves.Fill(_day.Moves.Select(m => new Row(m.Reason is { } reason ? $"{_words[$"cash.{m.Kind}"]}: {reason}" : _words[m.IsAccountPayment ? "cash.AccountPayment" : $"cash.{m.Kind}"])
        {
            Subject = m,
            Detail = Holders.FirstOrDefault(h => h.HolderId == m.HolderId)?.Name,
            Middle = string.Join(" · ", new[] { DeskWords.Time(TimeZoneInfo.ConvertTime(m.MovedAt, _desk.Time.LocalTimeZone).DateTime), NameOf(m.OperatorId) }.OfType<string>()),
            Value = m.Kind == CashMoveKind.PaidOut ? _words.Rupees(m.Amount, "\u2212") : _words.Rupees(m.Amount),
        }));
        _held.Fill(_day.Held.Select(p => new Row(p.Name)
        {
            Subject = p,
            IsOn = p.OfferedAt is not null,
            Detail = p.OfferedAt is { } at ? _words["cash.offered", ("time", TimeOf(at))] : _words["cash.not-offered"],
            Value = _words.Rupees(p.Amount),
        }));
        ShowDue(_day.DueInvoices);
        Refresh();
    }

    private string? NameOf(Guid userId) => _staff.FirstOrDefault(s => s.UserId == userId)?.Name;

    /// <summary>Nobody has paid them, so no drawer counts them.</summary>
    private void ShowDue(IReadOnlyList<DueInvoice> invoices) => _due.Fill(invoices.Select(i => new Row(
        _words.NotesOf(i.Notes) ?? i.InvoiceNumber)
    {
        Subject = i,
        Value = _words.Rupees(i.Amount),
        Detail = string.Join(" · ", new[] { i.InvoiceNumber, DeskWords.DayAndTime(TimeZoneInfo.ConvertTime(i.IssuedAt, _desk.Time.LocalTimeZone).DateTime), NameOf(i.OperatorId) }.OfType<string>()),
    }));

    private Task MoveAsync(CashMoveKind kind)
    {
        var amount = new TextPart(_words["cash.amount"]) { IsLeftToRight = true, HasPad = true, Longest = 15 };
        var reason = new TextPart(_words["devices.reason"]);
        var needsReason = kind != CashMoveKind.OpeningFloat;
        Part[] parts = needsReason ? [amount, reason] : [amount];
        var form = new DeskForm(_words[$"cash.{kind}"], parts);
        form.Do = [new(_words["save"], DeskKey.Enter, SaveAsync, () => Amounts.Read(amount.Text) > 0 && (!needsReason || reason.Trimmed.Length > 0)) { IsMain = true }];
        amount.Typed = reason.Typed = Show;
        Show();
        _desk.Open(form);
        return Task.CompletedTask;

        void Show()
        {
            form.Say(new(amount.Label, Amounts.Read(amount.Text) is { } typed ? _words.Rupees(typed) : "–", FactKind.Figure), new(string.Empty, _words[$"cash.{kind}-hint"], FactKind.Hint));
            form.Update();
        }

        async Task SaveAsync()
        {
            await _desk.Client.SendAsync(new MoveCash(Me, kind, Amounts.Read(amount.Text)!.Value, needsReason ? reason.Trimmed : null), _desk.Session).ConfigureAwait(true);
            _desk.Close(form);
            _desk.Say(_words["saved"]);
            await ReadAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Unlike a drawer, the person knows the amount already. So the counter sees it too, and enters what is really there.</summary>
    private Task ReceiveAsync(HeldAmount person)
    {
        if (person.Amount <= 0) return Task.CompletedTask;
        var amount = new TextPart(_words["cash.received-amount"]) { IsLeftToRight = true, HasPad = true, Longest = 15 };
        var form = new DeskForm(_words["cash.receive-from", ("name", person.Name)], amount);
        form.Do = [new(_words["cash.receive"], DeskKey.Enter, SaveAsync, () => Amounts.Read(amount.Text) > 0) { IsMain = true }];
        form.Say(new(_words["cash.held-amount"], _words.Rupees(person.Amount), FactKind.Figure), new(string.Empty, _words["cash.receive-hint"], FactKind.Hint));
        amount.Typed = form.Update;
        _desk.Open(form);
        return Task.CompletedTask;

        async Task SaveAsync()
        {
            var received = Amounts.Read(amount.Text)!.Value;
            try
            {
                var rest = await _desk.Client.SendAsync(new ReceiveCash(person.UserId, person.Amount, received), _desk.Session).ConfigureAwait(true);
                _desk.Close(form);
                _desk.Say(rest == 0
                    ? _words["cash.received-all", ("amount", _words.Rupees(received)), ("name", person.Name)]
                    : _words["cash.received-part", ("amount", _words.Rupees(received)), ("rest", _words.Rupees(rest)), ("name", person.Name)]);
            }
            catch (SiteRefusedException refusal) when (refusal.Code == "cash.held-changed")
            {
                _desk.Close(form);
                await ReadAsync().ConfigureAwait(true);
                throw;
            }

            await ReadAsync().ConfigureAwait(true);
        }
    }

    private string TimeOf(DateTimeOffset time) => DeskWords.DayAndTime(TimeZoneInfo.ConvertTime(time, _desk.Time.LocalTimeZone).DateTime);

    private Task OpenDrawerAsync()
    {
        var reason = new TextPart(_words["devices.reason"]);
        var form = new DeskForm(_words["cash.open-drawer"], reason);
        form.Say(new Fact(string.Empty, _words["cash.open-drawer-hint"], FactKind.Hint));
        form.Do = [new(_words["cash.open-drawer"], DeskKey.Enter, SendAsync, () => reason.Trimmed.Length > 0) { IsMain = true }];
        reason.Typed = form.Update;
        _desk.Open(form);
        return Task.CompletedTask;

        async Task SendAsync()
        {
            await _desk.Client.SendAsync(new OpenDrawer(reason.Trimmed), _desk.Session).ConfigureAwait(true);
            _desk.Close(form);
        }
    }

    private Task CountAsync(Guid holder, string name)
    {
        var date = _day!.BusinessDate;
        return _desk.GoAsync(new CountScreen(
            _desk, name, _counts.Find(date, holder), _counts.PiecesOf(date, holder), counted => _counts.Remember(date, holder, counted), () => _desk.GoAsync(this)));
    }

    private Task ConfirmAsync()
    {
        var (date, holders) = (_day!.BusinessDate, Holders);
        var form = new DeskForm(_words["cash.close"]);
        form.Say(
        [
            new Fact(string.Empty, _words["cash.close-sure", ("date", DeskWords.Day(date))]),
            .. _day.Held.Count == 0 ? Array.Empty<Fact>()
                : [new(string.Empty, _words["cash.still-held", ("names", string.Join(", ", _day.Held.Select(p => $"{p.Name} {_words.Rupees(p.Amount)}")))], FactKind.Warning)],
        ]);
        form.Do = [new(_words["cash.close"], DeskKey.Enter, CloseAsync) { IsMain = true }];
        _desk.Open(form);
        return Task.CompletedTask;

        async Task CloseAsync()
        {
            CashCount[] all = [.. holders.Select(h => new CashCount(h.HolderId, _counts.Find(date, h.HolderId)!.Value))];
            try
            {
                _result = await _desk.Client.SendAsync(new CloseDay(date, all), _desk.Session).ConfigureAwait(true);
            }
            catch (SiteRefusedException)
            {
                _desk.Close(form);
                await ReadAsync().ConfigureAwait(true);
                throw;
            }

            _names = holders.ToDictionary(h => h.HolderId, h => h.Name);
            _counts.Forget();
            ShowDue(_result.DueInvoices);
            _desk.Close(form);
            Refresh();
        }
    }

    private Task NextDayAsync()
    {
        _result = null;
        return ReadAsync();
    }

    private IEnumerable<Fact> ShowResult(HolderClosing holder)
    {
        var difference = holder.Difference;
        yield return new Fact(
            _names.GetValueOrDefault(holder.HolderId) ?? string.Empty,
            difference == 0 ? _words["cash.exact"] : _words[difference < 0 ? "cash.missing" : "cash.too-much", ("amount", _words.Rupees(decimal.Abs(difference)))],
            FactKind.Large);
        yield return new Fact(string.Empty, _words["cash.expected", ("amount", _words.Rupees(holder.Expected))]);
        yield return new Fact(string.Empty, _words["cash.counted", ("amount", _words.Rupees(holder.Counted))]);
    }
}
