using Engine.Contracts.Findings;
using Engine.Contracts.Modules;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Modules;
using Engine.Runtime.Online;
using Engine.Runtime.Queries;
using Engine.Runtime.Reports;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Findings;

/// <summary>Answers <see cref="ReadFindings"/>.</summary>
public sealed class ReadFindingsHandler : QueryHandler<ReadFindings, FindingList>
{
    private const int DaysOfWeek = 7;

    // With fewer bills than this, chance explains nearly everything.
    private const int FewestBills = 100;

    private static readonly IReadOnlyList<IFindingSource> Sources = [new SalesFindings(), new ItemFindings(), new HourFindings(), new ExceptionFindings()];

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    protected override async Task<FindingList> HandleAsync(ReadFindings query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (query.Weeks is not (1 or 4)) throw new RefusedException("findings.weeks-invalid", "Only 1 week or 4 weeks can be compared.");
        var settings = await FindSiteAsync(query.SiteId, moment, transaction, cancel).ConfigureAwait(false);
        var (to, isComplete) = await FindLastDayAsync(query, settings, moment, transaction, cancel).ConfigureAwait(false);

        var length = query.Weeks * DaysOfWeek;
        var period = new ReportRequest(moment.Context.BusinessId, [query.SiteId], to.AddDays(1 - length), to);
        var earlierPeriod = period with { From = period.From.AddDays(-length), To = period.From.AddDays(-1) };
        LimitedReportReader ReaderWith(IModuleTables tables) => new(transaction.Reports, period, tables, settings);

        var reader = ReaderWith(new NoTables());
        var figures = await FiguresCounter.CountAsync(period, reader, cancel).ConfigureAwait(false);
        var earlier = await FiguresCounter.CountAsync(earlierPeriod, reader, cancel).ConfigureAwait(false);
        var comparison = Compare(figures, earlier);
        var isCompared = comparison == PeriodComparison.Compared;
        var answer = new FindingList(period.From, to, isComplete, comparison, figures.Bills, FewestBills, figures.Total, isCompared ? earlier.Total : null, []);
        if (figures.Bills < FewestBills) return answer;

        var basis = new FindingBasis(
            period, figures, isCompared ? earlierPeriod : null, isCompared ? earlier : null,
            (await transaction.Items.ReadActiveAsync(cancel).ConfigureAwait(false)).ToDictionary(i => i.ItemId, i => i.Name),
            settings.Staff.ToDictionary(s => s.UserId, s => s.Name));
        var found = new List<Finding>();
        foreach (var source in Sources.Where(s => moment.Allows(s.RequiredPermission))) found.AddRange(await source.FindAsync(basis, reader, cancel).ConfigureAwait(false));
        foreach (var (source, structure) in moment.Modules.FindingSources.Where(s => moment.Allows(s.Source.RequiredPermission)))
            found.AddRange(await source.FindAsync(basis, ReaderWith(transaction.OpenTables(structure)), cancel).ConfigureAwait(false));
        return answer with { Findings = [.. found.OrderBy(f => f.Tone)] };
    }

    /// <summary>A shop that was closed for some days would seem to do worse in everything.</summary>
    private static PeriodComparison Compare(PeriodFigures now, PeriodFigures before)
    {
        if (now.Bills < FewestBills) return PeriodComparison.TooFewSales;
        if (now.Days != before.Days) return PeriodComparison.DaysDiffer;
        return before.Bills < FewestBills ? PeriodComparison.TooFewSales : PeriodComparison.Compared;
    }

    private static async Task<SiteSettings> FindSiteAsync(Guid siteId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (siteId == moment.Context.SiteId) return moment.Settings;
        moment.Require(EnginePermissions.ViewAllSites);
        return (await moment.ReadSitesAsync(transaction, cancel).ConfigureAwait(false)).FirstOrDefault(s => s.SiteId == siteId)?.Settings
            ?? throw new RefusedException("report.site-unknown", "This business has no such site.");
    }

    /// <summary>
    /// Finds the last day, which must be over. In the cloud, the newest days of a site may not have arrived yet. Then it is the last one
    /// that has, but at most a week ago, because nobody wants to read about an older one without knowing.
    /// </summary>
    private static async Task<(DateOnly Last, bool IsComplete)> FindLastDayAsync(
        ReadFindings query, SiteSettings settings, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var day = settings.ToBusinessDay();
        var open = query.SiteId == moment.Context.SiteId ? moment.BusinessDate : day.DateOf(moment.Time);
        if (query.To >= open) throw new RefusedException("findings.day-not-over", "The last day must be over.");
        var last = query.To ?? open.AddDays(-1);
        if (!moment.IsOnline) return (last, true);

        var arrival = (await transaction.Online.ReadArrivalsAsync(cancel).ConfigureAwait(false)).FirstOrDefault(a => a.SiteId == query.SiteId)
            ?? new SiteArrival(query.SiteId, null, false, false, null, null);
        for (var i = 0; i < (query.To is null ? DaysOfWeek : 1); i++)
        {
            // A day that nobody closed has all its sales too.
            if (arrival.Judge(last.AddDays(-i), day, true, moment.Time) is NightState.Complete or NightState.NotClosed) return (last.AddDays(-i), true);
        }

        return (last, false);
    }
}
