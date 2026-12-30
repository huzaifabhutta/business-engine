using Engine.Contracts.Commands;
using Engine.Contracts.Findings;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Modules;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Findings;

public sealed class ReadFindingsTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task Every_figure_of_a_sentence_is_also_in_the_report_that_it_names(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var weeks = new SoldWeeks(till);
        await weeks.SellAsync(SoldWeeks.Middle.AddDays(-28), SoldWeeks.Middle.AddDays(-1), till.Large, 8, 13, StaffRole.Manager);
        await weeks.SellAsync(SoldWeeks.Middle.AddDays(-28), SoldWeeks.Middle.AddDays(-1), till.Small, 3, 20);
        await weeks.SellAsync(SoldWeeks.Middle, SoldWeeks.Last, till.Large, 3, 13, StaffRole.Manager);
        await weeks.SellAsync(SoldWeeks.Middle, SoldWeeks.Last, till.Small, 20, 20);
        await weeks.NoteAsync(StaffRole.Manager, ExceptionKind.Discount, 1);
        await weeks.NoteAsync(StaffRole.Operator, ExceptionKind.Discount, 40);

        var list = await AskAsync(till, 4);
        Assert.Equal(
            (SoldWeeks.Middle, SoldWeeks.Last, true, PeriodComparison.Compared, 644, 644 * 58m, 308 * 58m),
            (list.From, list.To, list.IsComplete, list.Comparison, list.Bills, list.Total, list.EarlierTotal));
        Assert.Equal(
            ["SalesRose", "ItemRose Small", "BusiestTime Sunday 20", "TimeRose", "TimeRose", "ItemFell Large", "TimeFell", "TimeFell", "Often.Discount Sana"],
            list.Findings.Select(f => f.Name.StartsWith("Time", StringComparison.Ordinal) ? f.Name : $"{f.Name} {f.Subject}".Trim()).Select(n => n.StartsWith("BusiestTime", StringComparison.Ordinal) ? "BusiestTime Sunday 20" : n));
        foreach (var finding in list.Findings)
        {
            Assert.Equal(finding.Value, await ReadAsync(finding, list.From, list.To));
            if (finding.Compared is { } compared && finding.Name != "Often.Discount") Assert.Equal(compared, await ReadAsync(finding, list.From.AddDays(-28), list.From.AddDays(-1)));
        }

        // The person sold 560 of the 644 bills, and the others had one discount with 84.
        Assert.Equal((40m, 6.7m), (list.Findings[^1].Value, list.Findings[^1].Compared));

        async Task<decimal> ReadAsync(Finding finding, DateOnly from, DateOnly to)
        {
            var report = await till.Site.AskAsync(new RunReport(finding.Report, [till.Site.Site], from, to));
            var columns = report.Columns.Select(c => c.Name).ToList();
            decimal Sum(string column, Func<IReadOnlyList<object?>, bool> isMeant) => report.Rows.Where(isMeant).Sum(r => (decimal)r[columns.IndexOf(column)]!);
            var time = finding.Subject?.Split(' ') is [var day, var hour] ? (Day: day, Hour: int.Parse(hour, null)) : default;
            bool IsThen(IReadOnlyList<object?> row) => (string)row[0]! == time.Day && int.Parse(((string)row[1]!)[..2], null) / 2 * 2 == time.Hour;
            return finding.Name switch
            {
                "SalesRose" => Sum("Total", _ => true),
                "ItemRose" or "ItemFell" => Sum("OnBills", r => (string)r[0]! == finding.Subject),
                "BusiestTime" => Sum("Total", IsThen),
                "TimeRose" or "TimeFell" => Sum("Bills", IsThen),
                _ => Sum("Count", r => (string)r[0]! == "Operator" && (string)r[1]! == "Discount"),
            };
        }
    }

    [Fact]
    public async Task Nothing_is_compared_when_sales_are_few_or_a_day_is_missing_and_the_answer_says_why()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var weeks = new SoldWeeks(till);
        Assert.Equal((PeriodComparison.TooFewSales, 0), await JudgeAsync(1));

        await weeks.SellAsync(SoldWeeks.Last.AddDays(-6), SoldWeeks.Last, till.Small, 40, 20);
        Assert.Equal((PeriodComparison.DaysDiffer, 1), await JudgeAsync(1));

        // One day of the week before is missing. Then it is there too.
        await weeks.SellAsync(SoldWeeks.Last.AddDays(-13), SoldWeeks.Last.AddDays(-8), till.Small, 15, 20);
        Assert.Equal((PeriodComparison.DaysDiffer, 1), await JudgeAsync(1));
        await weeks.SellAsync(SoldWeeks.Last.AddDays(-7), SoldWeeks.Last.AddDays(-7), till.Small, 9, 20);
        Assert.Equal((PeriodComparison.TooFewSales, 1), await JudgeAsync(1));
        await weeks.SellAsync(SoldWeeks.Last.AddDays(-7), SoldWeeks.Last.AddDays(-7), till.Small, 1, 20);
        Assert.Equal(PeriodComparison.Compared, (await JudgeAsync(1)).Comparison);
        Assert.Equal((PeriodComparison.DaysDiffer, 1), await JudgeAsync(4));

        async Task<(PeriodComparison Comparison, int Findings)> JudgeAsync(int length)
        {
            var list = await AskAsync(till, length);
            Assert.Equal(list.Comparison == PeriodComparison.Compared, list.EarlierTotal is not null);
            Assert.All(list.Findings, f => Assert.True(list.Comparison == PeriodComparison.Compared || f.Name == "BusiestTime"));
            return (list.Comparison, list.Findings.Count);
        }
    }

    [Fact]
    public async Task Only_who_may_see_reports_gets_an_answer_and_only_for_their_site_and_days_that_are_over()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var (site, today) = (till.Site.Site, SoldWeeks.Last.AddDays(1));
        Assert.Equal(SoldWeeks.Last, (await AskAsync(till, 1)).To);
        Assert.Equal(today.AddDays(-9), (await till.Site.AskAsync(new ReadFindings(site, 1, today.AddDays(-9)))).To);
        Assert.Equal("findings.day-not-over", await RefusalAsync(new ReadFindings(site, 1, today)));
        Assert.Equal("findings.weeks-invalid", await RefusalAsync(new ReadFindings(site, 2, null)));
        Assert.Equal("report.site-unknown", await RefusalAsync(new ReadFindings(Guid.NewGuid(), 1, null)));

        till.Site.Role = StaffRole.Manager;
        Assert.Equal(SoldWeeks.Last, (await AskAsync(till, 1)).To);
        Assert.Equal("permission.missing", await RefusalAsync(new ReadFindings(Guid.NewGuid(), 1, null)));
        till.Site.Role = StaffRole.Operator;
        Assert.Equal("permission.missing", await RefusalAsync(new ReadFindings(site, 1, null)));

        async Task<string> RefusalAsync(ReadFindings query) => (await Assert.ThrowsAsync<CommandRefusedException>(() => till.Site.AskAsync(query))).Code;
    }

    [Fact]
    public async Task A_module_adds_findings_that_only_those_with_its_permission_are_told()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        await site.InstallAsync(new FakeModule("fake", r =>
        {
            r.AddPermission("fake.know", "Know", StaffRole.Owner);
            r.AddFindings(new Secret());
        }));
        var till = await Till.OpenAsync(site, "fake");
        await new SoldWeeks(till).SellAsync(SoldWeeks.Last.AddDays(-6), SoldWeeks.Last, till.Small, 40, 20);
        Assert.Equal(["fake.secret 280", "BusiestTime 2320"], (await AskAsync(till, 1)).Findings.OrderBy(f => f.Value).Select(f => $"{f.Name} {f.Value:0}"));
        site.Role = StaffRole.Manager;
        Assert.Equal(["BusiestTime"], (await AskAsync(till, 1)).Findings.Select(f => f.Name));
        site.Role = StaffRole.Owner;
        await site.SwitchAsync();
        Assert.Equal(["BusiestTime"], (await AskAsync(till, 1)).Findings.Select(f => f.Name));
    }

    private static Task<FindingList> AskAsync(Till till, int weeks) => till.Site.AskAsync(new ReadFindings(till.Site.Site, weeks, null));

    private sealed class Secret : IFindingSource
    {
        public string RequiredPermission => "fake.know";

        public Task<IReadOnlyList<Finding>> FindAsync(FindingBasis basis, IReportReader reader, CancellationToken cancel) =>
            Task.FromResult<IReadOnlyList<Finding>>([new Finding("fake.secret", FindingTone.Notice, null, ColumnKind.Quantity, basis.Figures.Bills, null, "SalesSummary")]);
    }
}
