using Engine.Contracts.Findings;
using Engine.Contracts.Reports;
using Engine.Runtime.Findings;
using Engine.Runtime.Tests.Reports;

namespace Engine.Runtime.Tests.Findings;

public sealed class FindingSourcesTests
{
    private static readonly PeriodFigures Empty = new(28, 1_000, 100_000, [], [], []);

    [Fact]
    public async Task Only_the_three_largest_changes_each_way_are_named_and_nothing_that_is_no_longer_for_sale()
    {
        var ids = Enumerable.Range(0, 10).Select(_ => Guid.NewGuid()).ToArray();
        ItemFigures[] Items(params int[] bills) => [.. bills.Select((b, i) => new ItemFigures(ids[i], null, $"Item {i}", b, b, b))];
        var found = await FindAsync(
            new ItemFindings(), Empty with { Items = Items(200, 210, 220, 230, 100, 90, 80, 70, 0, 300) }, Empty with { Items = Items(100, 100, 100, 100, 200, 200, 200, 200, 200, 100) },
            ids[..9]);
        Assert.Equal(["Item 3 230 100", "Item 2 220 100", "Item 1 210 100", "Item 7 70 200", "Item 6 80 200", "Item 5 90 200"], found.Select(f => $"{f.Subject} {f.Value:0} {f.Compared:0}"));
        Assert.Equal([.. Enumerable.Repeat(FindingTone.Good, 3), .. Enumerable.Repeat(FindingTone.Bad, 3)], found.Select(f => f.Tone));
    }

    [Fact]
    public async Task Without_an_earlier_period_only_what_needs_no_comparison_is_said()
    {
        var figures = Empty with { Hours = [new(DayOfWeek.Friday, 20, 50, 5_000), new(DayOfWeek.Friday, 21, 60, 6_000), new(DayOfWeek.Monday, 13, 90, 9_000)] };
        Assert.Empty(await FindAsync(new SalesFindings(), figures, null));
        Assert.Empty(await FindAsync(new ItemFindings(), figures, null));
        Assert.Equal(new Finding("BusiestTime", FindingTone.Good, "Friday 20", ColumnKind.Money, 11_000, null, "SalesByHour"), Assert.Single(await FindAsync(new HourFindings(), figures, null)));
    }

    [Theory]
    [InlineData(100, 60_000, true)]
    [InlineData(100, 61_000, false)]
    [InlineData(195, 60_000, false)] // As many customers as on other days, who only bought less.
    public async Task A_weekday_is_quiet_when_it_brings_at_most_six_tenths_of_the_others(int bills, int total, bool isQuiet)
    {
        var figures = Empty with { Hours = [new(DayOfWeek.Monday, 20, bills, total), new(DayOfWeek.Tuesday, 20, 200, 90_000), new(DayOfWeek.Friday, 20, 200, 110_000)] };
        var quiet = (await FindAsync(new HourFindings(), figures, null)).SingleOrDefault(f => f.Name == "QuietDay");
        Assert.Equal(isQuiet ? new Finding("QuietDay", FindingTone.Notice, "Monday", ColumnKind.Money, total, 100_000, "SalesByHour") : null, quiet);
    }

    private static Task<IReadOnlyList<Finding>> FindAsync(IFindingSource source, PeriodFigures now, PeriodFigures? before, params Guid[] items)
    {
        var period = new ReportRequest(Guid.Empty, [Example.Site], new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 27));
        var basis = new FindingBasis(period, now, before is null ? null : period, before, items.ToDictionary(i => i, _ => ""), new Dictionary<Guid, string>());
        return source.FindAsync(basis, new ListReader([]), CancellationToken.None);
    }
}
