using Engine.Contracts.Modules;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Runtime.Modules;
using Engine.Runtime.Queries;
using Engine.Runtime.Reports;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Answers <see cref="ReadNight"/> with the standard reports, so that it can never disagree with them.</summary>
public sealed class ReadNightHandler : QueryHandler<ReadNight, NightReport>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ViewAllSites;

    /// <inheritdoc/>
    protected override async Task<NightReport> HandleAsync(
        ReadNight query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var known = await moment.ReadSitesAsync(transaction, cancel).ConfigureAwait(false);
        var arrivals = (await transaction.Online.ReadArrivalsAsync(cancel).ConfigureAwait(false)).Where(a => known.Any(s => s.SiteId == a.SiteId)).ToDictionary(a => a.SiteId);
        var date = query.Date ?? arrivals.Values.Max(a => a.LastSale) ?? moment.BusinessDate;
        var sites = new List<SiteNight>();
        foreach (var site in known.OrderBy(s => s.Settings.SiteName, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.SiteId))
        {
            var arrival = arrivals.GetValueOrDefault(site.SiteId) ?? new SiteArrival(site.SiteId, null, false, false, null, null);
            sites.Add(await ReadAsync(site, arrival, date, moment, transaction, cancel).ConfigureAwait(false));
        }

        return new NightReport(date, sites);
    }

    private static async Task<SiteNight> ReadAsync(
        SettingsOfSite site, SiteArrival arrival, DateOnly date, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var request = new ReportRequest(moment.Context.BusinessId, [site.SiteId], date, date);
        var reader = await OneDayReader.ReadAsync(
            new LimitedReportReader(transaction.Reports, request, new NoTables(), site.Settings), request, cancel).ConfigureAwait(false);
        async Task<Figures> RunAsync(IReport report) => new(await report.RunAsync(request, reader, cancel).ConfigureAwait(false));

        var sales = await RunAsync(new SalesSummaryReport()).ConfigureAwait(false);
        var payments = await RunAsync(new PaymentsReport()).ConfigureAwait(false);
        var cash = await RunAsync(new DailyClosingReport()).ConfigureAwait(false);
        var exceptions = await RunAsync(new ExceptionsReport()).ConfigureAwait(false);
        var isCounted = cash.Count > 0 && !cash.HasGap("Counted");
        return new SiteNight(
            site.SiteId, site.Settings.SiteName,
            arrival.Judge(date, site.Settings.ToBusinessDay(), sales.Count + cash.Count > 0, moment.Time), arrival.LastHeardAt,
            reader.Sales.Sum(s => s.Visits), sales.Sum("Sales"), sales.Sum("Returns"), sales.Sum("Discount"), sales.Sum("Tax"), sales.Sum("Total"),
            payments.Select(r => new NightPayment(r.Text("PaymentMethod").Split('.')[^1], r.Amount("Total"))),
            cash.Sum("PaidOut"), cash.Count > 0 ? cash.Sum("Expected") : null, isCounted ? cash.Sum("Counted") : null, isCounted ? cash.Sum("Difference") : null,
            exceptions.Select(r => new NightNotice(r.Text("Operator"), r.Text("Exception"), (int)r.Amount("Count"), r.Amount("Amount"), r.Find("Approver"))),
            FindLastSunday(site.Settings.ToBusinessDay().DateOf(moment.Time)));
    }

    private static DateOnly FindLastSunday(DateOnly today) => today.AddDays(today.DayOfWeek == DayOfWeek.Sunday ? -7 : -(int)today.DayOfWeek);

    /// <summary>Reads the sales of the day once for all reports.</summary>
    private sealed class OneDayReader(LimitedReportReader records, IReadOnlyList<SaleRecord> sales) : IReportReader
    {
        public IReadOnlyList<SaleRecord> Sales => sales;

        public IModuleTables OwnTables => records.OwnTables;

        public static async Task<OneDayReader> ReadAsync(LimitedReportReader records, ReportRequest request, CancellationToken cancel)
        {
            var sales = new List<SaleRecord>();
            await foreach (var sale in records.ReadSalesAsync(request, cancel).ConfigureAwait(false)) sales.Add(sale);
            return new OneDayReader(records, sales);
        }

        public IAsyncEnumerable<SaleRecord> ReadSalesAsync(ReportRequest request, CancellationToken cancel) => sales.ToAsyncEnumerable();

        public Task<IReadOnlyList<PaymentRecord>> ReadPaymentsAsync(ReportRequest request, CancellationToken cancel) => records.ReadPaymentsAsync(request, cancel);

        public Task<IReadOnlyList<ClosingRecord>> ReadClosingsAsync(ReportRequest request, CancellationToken cancel) => records.ReadClosingsAsync(request, cancel);

        public Task<IReadOnlyList<StockRecord>> ReadStockAsync(ReportRequest request, CancellationToken cancel) => records.ReadStockAsync(request, cancel);

        public Task<IReadOnlyList<ExceptionRecord>> ReadExceptionsAsync(ReportRequest request, CancellationToken cancel) => records.ReadExceptionsAsync(request, cancel);
    }

    /// <summary>Finds the figures of a report by the names of its columns.</summary>
    private sealed class Figures(ReportTable table)
    {
        public int Count => table.Rows.Count;

        public decimal Sum(string column) => table.Rows.Sum(r => (decimal?)r[Find(column)] ?? 0);

        public bool HasGap(string column) => table.Rows.Any(r => r[Find(column)] is null);

        public IReadOnlyList<T> Select<T>(Func<Row, T> read) => [.. table.Rows.Select(r => read(new Row(this, r)))];

        private int Find(string column) => table.Columns.Select((c, i) => (c.Name, i)).Single(c => c.Name == column).i;

        public sealed class Row(Figures figures, IReadOnlyList<object?> values)
        {
            public string Text(string column) => (string)values[figures.Find(column)]!;

            public string? Find(string column) => (string?)values[figures.Find(column)];

            public decimal Amount(string column) => (decimal)values[figures.Find(column)]!;
        }
    }
}
