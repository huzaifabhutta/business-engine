using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Runtime.Documents;
using Engine.Runtime.Reports;
using static Engine.Runtime.Tests.Example;

namespace Engine.Runtime.Tests.Reports;

public sealed class SalesReportsTests
{
    private static readonly IReport[] Reports = [new SalesSummaryReport(), new SalesByItemReport(), new PaymentsReport(), new TaxReport(), new SalesByHourReport()];

    [Fact]
    public void Five_reports_agree_exactly_over_random_sales_and_returns() => RandomCases.Run(1_000, random =>
    {
        var documents = RandomSales.Create(random, 100);
        var tables = Reports.Select(r => Run(r, documents)).ToArray();
        var expected = documents.Sum(d => d.Kind == DocumentKind.Sale ? d.Total.Amount : -d.Total.Amount);

        Assert.All(tables, t => Assert.Equal(expected, Sum(t, "Total")));
        Assert.Single(tables.Where(t => Has(t, "Net")).Select(t => Sum(t, "Net")).Distinct());
        Assert.Single(tables.Where(t => Has(t, "Tax")).Select(t => Sum(t, "Tax")).Distinct());
        Assert.Equal(expected, Sum(tables[0], "Sales") + Sum(tables[0], "Returns"));
        Assert.Equal(expected, Sum(tables[2], "Received") + Sum(tables[2], "GivenBack"));
        Assert.Equal(Sum(tables[0], "Discount"), Sum(tables[1], "Discount"));
    });

    [Fact]
    public void Every_value_fits_its_column()
    {
        var documents = RandomSales.Create(new Random(1), 50);
        foreach (var table in Reports.Select(r => Run(r, documents)))
        {
            Assert.NotEmpty(table.Rows);
            Assert.All(table.Rows, row =>
            {
                Assert.Equal(table.Columns.Count, row.Count);
                Assert.All(table.Columns.Zip(row), pair => Assert.IsType(TypeOf(pair.First.Kind), pair.Second));
            });
        }
    }

    [Fact]
    public void A_sale_after_midnight_is_reported_on_the_evening_before()
    {
        var sale = Sale();
        Assert.Equal(28, sale.CompletedAt.Day);

        var row = Assert.Single(Run(new SalesSummaryReport(), [sale]).Rows);
        Assert.Equal(new DateOnly(2026, 12, 27), row[0]);
    }

    [Fact]
    public void Hours_follow_the_business_day_so_one_in_the_morning_comes_after_the_evening()
    {
        // The example is sold at one in the night after Sunday, the 27th.
        FinishedDocument At(int day, int hour, int minute = 0) => Sale() with
        {
            CompletedAt = new DateTimeOffset(2026, 12, day, hour, minute, 0, TimeSpan.FromHours(5)),
            BusinessDate = new DateOnly(2026, 12, day),
        };
        var back = Document([Line(1, 100, 100, 16)], [Paid(116)], DocumentKind.CreditNote) with { CompletedAt = At(27, 23).CompletedAt };
        var rows = Run(new SalesByHourReport(), [Sale(), At(27, 23), At(27, 13), At(20, 23, 59), back, At(21, 9)]).Rows;
        Assert.Equal(
            [("Monday", "09:00", 1m, 232m), ("Sunday", "13:00", 1m, 232m), ("Sunday", "23:00", 2m, 348m), ("Sunday", "01:00", 1m, 232m)],
            rows.Select(r => ((string)r[0]!, (string)r[1]!, (decimal)r[2]!, (decimal)r[4]!)));
    }

    [Fact]
    public void A_renamed_item_stays_one_row_with_its_latest_name()
    {
        var renamed = Document([Line() with { Name = "New name" }], [Paid(232)]);
        var row = Assert.Single(Run(new SalesByItemReport(), [Sale(), renamed]).Rows);
        Assert.Equal(("New name", 2m, 4m, 464m), ((string)row[0]!, (decimal)row[1]!, (decimal)row[2]!, (decimal)row[6]!));
    }

    [Fact]
    public void No_sales_give_an_empty_table() => Assert.All(Reports, r => Assert.Empty(Run(r, []).Rows));

    private static ReportTable Run(IReport report, IReadOnlyList<FinishedDocument> documents)
    {
        var request = new ReportRequest(Guid.Empty, [Site], new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
        var task = report.RunAsync(request, new ListReader(documents), CancellationToken.None);
        Assert.True(task.IsCompletedSuccessfully);
        return task.Result;
    }

    private static Type TypeOf(ColumnKind kind) => kind switch
    {
        ColumnKind.Text => typeof(string),
        ColumnKind.Date => typeof(DateOnly),
        _ => typeof(decimal),
    };

    private static bool Has(ReportTable table, string column) => table.Columns.Any(c => c.Name == column);

    private static decimal Sum(ReportTable table, string column)
    {
        var index = table.Columns.ToList().FindIndex(c => c.Name == column);
        return table.Rows.Sum(r => (decimal)r[index]!);
    }
}
