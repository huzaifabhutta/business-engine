using System.Globalization;
using App.Desk.Dialogs;
using App.Desk.Parts;
using App.Desk.Payments;
using App.Desk.Words;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;

namespace App.Desk.Receipts;

/// <summary>Finds a receipt again, to print it once more or to pay something back.</summary>
internal sealed class SalesScreen : DeskScreen
{
    private readonly Desk _desk;
    private readonly DeskWords _words;
    private readonly IReadOnlyList<StaffInfo> _staff;
    private readonly StaffInfo _person;
    private readonly TextPart _search;
    private readonly TextPart _day;
    private readonly ListPart _found;
    private readonly ListPart _lines;
    private IReadOnlyList<SaleInfo> _sales = [];
    private int _asked;

    /// <param name="desk">The app.</param>
    /// <param name="staff">Everyone who works here.</param>
    /// <param name="person">Who looks.</param>
    public SalesScreen(Desk desk, IReadOnlyList<StaffInfo> staff, StaffInfo person)
    {
        (_desk, _words, _staff, _person) = (desk, desk.Words, staff, person);
        _found = new ListPart(_words["desk.receipts"]) { Shape = ListShape.Wide, WhenEmpty = _words["bills.none"], Moved = RenderChosen };
        _search = new TextPart(_words["desk.find-receipt"]) { Longest = 60, List = _found, Typed = Render };

        // Only those who answer for the business look at earlier days.
        _day = new TextPart(_words["bills.day"]) { Hint = _words["desk.day-or-today"], IsLeftToRight = true, Longest = 10, Typed = ReadAgain };
        _day.Show(ApprovalForm.IsManager(person));
        _lines = new ListPart(_words["desk.receipt"]);
    }

    public override string Title => _words["desk.receipts"];

    public override IReadOnlyList<Part> Parts => [_search, _day, _found, _lines];

    public override IReadOnlyList<Fact> Facts
    {
        get
        {
            if (Chosen is not { } sale) return Day is null && _day.Trimmed.Length > 0 ? [new(string.Empty, _words["desk.day-example"], FactKind.Hint)] : [];
            return
            [
                new(_words["pay.total"], AmountOf(sale), FactKind.Large),
                .. sale.Payments.Count > 1 ? sale.Payments.Select(p => new Fact(_words[$"method.{p.Method}"], _words.Rupees(p.Amount))) : [],
            ];
        }
    }

    public override IReadOnlyList<DeskAction> Actions =>
    [
        new(_words["bills.receipt-again"], DeskKey.F5, () => PrintAgainAsync(Chosen!.DocumentId), () => Chosen is not null) { IsMain = true },
        new(_words["bills.return"], DeskKey.F8, OpenRefund, () => Chosen is { } sale && RefundForm.IsPossible(sale)) { IsDanger = true },
    ];

    private SaleInfo? Chosen => _found.Chosen?.Subject is Guid id ? _sales.FirstOrDefault(s => s.DocumentId == id) : null;

    private DateOnly? Day => DeskWords.ReadDay(_day.Text);

    internal override Task OpenAsync() => ReadAsync();

    internal override Task UpdateAsync(string? type) =>
        type is null || type.Split('.')[0] is "sale" or "receipt" or "order" or "day" ? ReadAsync() : Task.CompletedTask;

    private void ReadAgain()
    {
        if (_day.Trimmed.Length == 0 || Day is not null)
        {
            _desk.Run(new DeskStep(new object(), ReadAsync));
            return;
        }

        // The receipts of another day must not stand below a day that nobody finished typing.
        (_sales, _) = ([], ++_asked);
        Render();
    }

    private async Task ReadAsync()
    {
        var turn = ++_asked;
        var sales = await _desk.Client.AskAsync(new ListSales(Day), _desk.Session).ConfigureAwait(true);
        if (turn != _asked) return;
        _sales = sales;
        Render();
    }

    private void Render()
    {
        var text = _search.Trimmed;
        var found = _sales.Where(s => TextsOf(s).Any(t => t.Contains(text, StringComparison.CurrentCultureIgnoreCase))).ToArray();
        _found.WhenEmpty = _words[_sales.Count == 0 ? "bills.none" : "bills.not-found"];
        _found.Fill(found.Select(CreateRow));
        RenderChosen();
    }

    private Row CreateRow(SaleInfo sale)
    {
        var time = TimeZoneInfo.ConvertTime(sale.CompletedAt, _desk.Time.LocalTimeZone).DateTime;
        return new Row(sale.InvoiceNumber)
        {
            Subject = sale.DocumentId,
            Detail = Join(_words.NotesOf(sale.Notes), DeskWords.Time(time)),
            Middle = Join(NameOf(sale), string.Join(", ", sale.Payments.Select(p => _words[$"method.{p.Method}"]).Distinct())),
            Badge = SignOf(sale),
            Value = AmountOf(sale),
        };
    }

    private void RenderChosen()
    {
        _lines.Fill(Chosen is not { } sale ? [] : sale.Lines.Select(l => new Row(l.Name)
        {
            Subject = l.LineId,
            Group = sale.InvoiceNumber,
            Count = DeskWords.Count(l.Quantity),
            Detail = l.Returned > 0 ? _words["bills.returned", ("count", DeskWords.Count(l.Returned))] : null,
            Value = _words.Rupees(l.Total),
        }));
        Refresh();
    }

    /// <summary>The credit note of an invoice that nobody paid gave nothing back.</summary>
    private string? SignOf(SaleInfo sale)
    {
        var isReturn = sale.Kind == DocumentKind.CreditNote;
        var state = isReturn ? _sales.FirstOrDefault(s => s.DocumentId == sale.OriginalDocumentId)?.State : sale.State;
        return state switch
        {
            InvoiceState.Cancelled => _words["bills.cancelled"],
            InvoiceState.Due => _words["pay.awaiting"],
            _ => isReturn ? _words["bills.return"] : null,
        };
    }

    /// <summary>Everything that people remember about a receipt.</summary>
    private IEnumerable<string> TextsOf(SaleInfo sale) =>
    [
        sale.InvoiceNumber, _words.NotesOf(sale.Notes) ?? string.Empty, NameOf(sale) ?? string.Empty, sale.Total.ToString("0.##", CultureInfo.InvariantCulture), AmountOf(sale),
        .. sale.Lines.Select(l => l.Name),
    ];

    private string AmountOf(SaleInfo sale) => sale.Kind == DocumentKind.CreditNote ? _words.Rupees(sale.Total, "\u2212") : _words.Rupees(sale.Total);

    private string? NameOf(SaleInfo sale) => _staff.FirstOrDefault(s => s.UserId == sale.OperatorId)?.Name;

    private Task OpenRefund()
    {
        new RefundForm(_desk, _staff, _person, Chosen!, ShowAsync).Open();
        return Task.CompletedTask;
    }

    /// <summary>Without a printer it would be counted as a copy although nobody gets one.</summary>
    private async Task PrintAgainAsync(Guid documentId)
    {
        if (await ReceiptScreen.FindPrinterAsync(_desk).ConfigureAwait(true) is null) _desk.Say(_words["desk.no-printer"], isBad: true);
        else await ShowAsync(documentId, 0).ConfigureAwait(true);
    }

    /// <summary>Prints it, and comes back to the same place afterwards.</summary>
    private Task ShowAsync(Guid documentId, decimal cash) =>
        _desk.GoAsync(new ReceiptScreen(_desk, documentId, cash, null, () => _desk.GoAsync(this)) { ChangeWord = "bills.give" });

    private static string? Join(params string?[] texts) => string.Join(" · ", texts.Where(t => !string.IsNullOrEmpty(t)));
}
