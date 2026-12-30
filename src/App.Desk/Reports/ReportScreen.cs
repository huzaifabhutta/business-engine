using System.Globalization;
using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Cash;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;

namespace App.Desk.Reports;

/// <summary>Any report of the engine or of a module, for a day or a period. New reports appear here without a change to this screen.</summary>
internal sealed class ReportScreen : DeskScreen
{
    private const int DaysOfWeek = 7;
    private const string FirstReport = "SalesSummary";
    private static readonly string[] Periods = ["today", "yesterday", "week", "month"];
    private readonly Desk _desk;
    private readonly DeskWords _words;
    private readonly IReadOnlyList<string> _hidden;
    private ReportCells _cells;
    private readonly ListPart _reports;
    private readonly ListPart _periods;
    private readonly TextPart _first;
    private readonly TextPart _last;
    private readonly TablePart _table;
    private DateOnly _today;
    private int _asked;
    private bool _isEmpty;
    private string? _shown;
    private bool _isFilling;

    /// <param name="desk">The app.</param>
    /// <param name="hidden">Reports that say nothing in this kind of business.</param>
    /// <param name="day">The day to begin with, or null for today.</param>
    public ReportScreen(Desk desk, IReadOnlyList<string> hidden, DateOnly? day)
    {
        (_desk, _words, _hidden) = (desk, desk.Words, hidden);
        _cells = new ReportCells(desk.Words, []);
        _reports = new ListPart(_words["reports"]) { Moved = Read };
        _periods = new ListPart(_words["column.BusinessDate"]) { Shape = ListShape.Tabs, Moved = ChoosePeriod };
        _periods.Fill([.. Periods.Select(p => new Row(_words[$"reports.{p}"]) { Subject = p }), new Row(_words["desk.other-days"])]);
        _first = new TextPart(_words["reports.from"]) { IsLeftToRight = true, Longest = 10, Typed = TypeDay };
        _last = new TextPart(_words["reports.to"]) { IsLeftToRight = true, Longest = 10, Typed = TypeDay };
        _table = new TablePart(_words["reports"]);
        if (day is { } given) Fill(given, given);
    }

    public override string Title => _shown ?? _words["reports"];

    public override IReadOnlyList<Fact> Facts => Days is null && _first.Text.Length > 0 ? [new(string.Empty, _words["desk.day-example"], FactKind.Hint)]
        : _isEmpty ? [new(string.Empty, _words["reports.empty"])] : [];

    public override IReadOnlyList<Part> Parts => [_reports, _periods, _first, _last, _table];

    internal override async Task OpenAsync()
    {
        var reports = await _desk.Client.AskAsync(new ListReports(), _desk.Session).ConfigureAwait(true);
        _today = (await _desk.Client.AskAsync(new ReadOpenDay(), _desk.Session).ConfigureAwait(true)).BusinessDate;
        _cells = new ReportCells(_words, await _desk.Client.AskAsync(new ListStaffNames(), _desk.Session).ConfigureAwait(true));
        _reports.Fill(reports.Where(r => !_hidden.Contains(r.Name)).Select(r => new Row(TitleOf(r.Name)) { Subject = r.Name }));
        _reports.Choose(r => r.Subject is FirstReport);
        if (_first.Text.Length == 0) Fill(_today, _today);
        MarkPeriod();
        await ReadAsync().ConfigureAwait(true);
    }

    internal override Task UpdateAsync(string? type)
    {
        if (type is not null && type.Split('.')[0] is not ("sale" or "day" or "cash")) return Task.CompletedTask;

        // There was no connection when it opened.
        return _reports.Rows.Count == 0 ? OpenAsync() : ReadAsync();
    }

    /// <summary>The first and the last day, or null while someone is typing one.</summary>
    private (DateOnly First, DateOnly Last)? Days => ReadDay(_first.Text) is { } first && ReadDay(_last.Text) is { } last ? (first, last) : null;

    private string TitleOf(string name) => _words.Find($"report.{name}") ?? name;

    private void Read() => _desk.Run(new DeskStep(new object(), ReadAsync));

    private void Fill(DateOnly first, DateOnly last)
    {
        _isFilling = true;
        (_first.Text, _last.Text) = (DeskWords.Day(first), DeskWords.Day(last));
        _isFilling = false;
    }

    private (DateOnly First, DateOnly Last) DaysOf(string period) => period switch
    {
        "yesterday" => (_today.AddDays(-1), _today.AddDays(-1)),
        "week" => (_today.AddDays(1 - DaysOfWeek), _today),
        "month" => (new DateOnly(_today.Year, _today.Month, 1), _today),
        _ => (_today, _today),
    };

    private void ChoosePeriod()
    {
        if (_isFilling || _periods.Chosen?.Subject is not string period) return;
        var (first, last) = DaysOf(period);
        Fill(first, last);
        Read();
    }

    private void TypeDay()
    {
        if (_isFilling) return;
        MarkPeriod();
        if (Days is null) Clear();
        else Read();
    }

    /// <summary>Shows which period the two days are.</summary>
    private void MarkPeriod()
    {
        _isFilling = true;
        _periods.Choose(r => r.Subject is null);
        _periods.Choose(r => r.Subject is string period && DaysOf(period) == Days);
        _isFilling = false;
    }

    private async Task ReadAsync()
    {
        if (_reports.Chosen?.Subject is not string name || Days is not var (first, last)) return;
        var turn = ++_asked;
        try
        {
            var table = await _desk.Client.AskAsync(new RunReport(name, [_desk.Client.Identity.SiteId], first, last), _desk.Session).ConfigureAwait(true);
            if (turn != _asked) return;
            var (columns, rows, totals) = _cells.Write(table);
            (_isEmpty, _shown) = (rows.Count == 0, TitleOf(name));
            _table.Fill(columns, rows, totals);
            Refresh();
        }
        catch when (turn == _asked)
        {
            _shown = TitleOf(name);
            Clear();
            throw;
        }
    }

    /// <summary>The numbers of other days must not stand below these.</summary>
    private void Clear()
    {
        _asked++;
        _isEmpty = false;
        _table.Fill([], [], []);
        Refresh();
    }

    private static DateOnly? ReadDay(string text) =>
        DateOnly.TryParseExact(text.Trim(), ["d-M-yyyy", "d/M/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
}
