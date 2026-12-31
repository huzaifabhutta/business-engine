using Engine.Contracts.Cash;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Returns;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Reports;

/// <summary>The figures of a day beside those of the same weekday a week before. The clock of the site is five hours ahead.</summary>
public sealed class DashboardTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task Every_figure_is_the_one_of_the_report_also_after_midnight_a_return_and_an_unpaid_invoice(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        At(till, 28, 15);
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(sale));
        At(till, 28, 21);
        await till.SendAsync(new ReturnGoods(ReturnTests.Draft(sale, [new(sale.Lines[1].LineId, 4, true)], Till.Pay(PaymentMethod.Cash, 220.40m))));
        var order = OrderTests.Draft(till);
        await till.SendAsync(new Engine.Contracts.Orders.PlaceOrder(order));
        await till.SendAsync(new IssueInvoice(OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 2_088))));

        // One in the night belongs to the evening before.
        At(till, 29, 1);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Card, 2_052))));

        var day = await till.Site.AskAsync(new ReadDashboard(null));
        Assert.Equal((Today, Today.AddDays(-7), null), (day.Date, day.ComparedWith, day.Before));
        Assert.Equal(new DashboardDay(5_410, 3, 190, -220.40m), day.Now);
        var (summary, hours) = (await RunAsync(till, "SalesSummary"), await RunAsync(till, "SalesByHour"));
        Assert.Equal(day.Now, new DashboardDay(Sum(summary, "Net"), (int)Sum(summary, "Bills"), Sum(summary, "Discount"), Sum(summary, "Returns")));
        Assert.Equal(day.Now.Net, Sum(hours, "Net"));

        // Every hour in between has its place, and the night stands at the end.
        Assert.Equal([15, 16, 17, 18, 19, 20, 21, 22, 23, 0, 1], day.Hours.Select(h => h.Hour));
        Assert.Equal([(15, 1_900m), (21, 1_610m), (1, 1_900m)], day.Hours.Where(h => h.Net != 0).Select(h => (h.Hour, h.Net)));
        Assert.All(day.Hours, h => Assert.Equal(0, h.Before));
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_open_day_is_compared_until_the_same_time_and_a_day_that_is_over_with_all_of_the_other(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        foreach (var hour in new[] { 13, 19, 23 })
        {
            At(till, 21, hour);
            await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        }

        At(till, 28, 13);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        At(till, 28, 19, 30);
        var evening = await till.Site.AskAsync(new ReadDashboard(Today));
        Assert.Equal(new DateTimeOffset(2026, 12, 28, 19, 30, 0, TimeSpan.FromHours(5)), evening.Until);
        Assert.Equal((1, 2, 3_800m), (evening.Now.Bills, evening.Before!.Bills, evening.Before.Net));

        // The chart shows the whole other day, so that everybody sees what usually still comes.
        Assert.Equal((23, 0m, 1_900m), evening.Hours.Select(h => (h.Hour, h.Net, h.Before)).Last());

        At(till, 29, 12);
        var over = await till.Site.AskAsync(new ReadDashboard(Today));
        Assert.Equal((null, 3), (over.Until, over.Before!.Bills));

        // Before anything was sold a week before, a comparison would say nothing. Before its first sale at that time, it says "nothing yet".
        Assert.Null((await till.Site.AskAsync(new ReadDashboard(new DateOnly(2026, 12, 21)))).Before);
        At(till, 28, 12);
        Assert.Equal(new DashboardDay(0, 0, 0, 0), (await till.Site.AskAsync(new ReadDashboard(Today))).Before);
    }

    [Fact]
    public async Task Without_a_date_it_is_about_the_day_that_nobody_closed_yet()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        At(till, 29, 10);
        Assert.Equal(Today, (await till.Site.AskAsync(new ReadDashboard(null))).Date);
        await till.SendAsync(new CloseDay(Today, [new(till.Site.Device, 2_204)]));
        var next = await till.Site.AskAsync(new ReadDashboard(null));
        Assert.Equal((Today.AddDays(1), 0, 0), (next.Date, next.Now.Bills, next.Hours.Count));
    }

    [Fact]
    public async Task Only_who_sees_reports_sees_it()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        foreach (var (role, isAllowed) in new[] { (StaffRole.Operator, false), (StaffRole.Manager, true), (StaffRole.Owner, true) })
        {
            till.Site.Role = role;
            if (isAllowed) await till.Site.AskAsync(new ReadDashboard(null));
            else Assert.Equal("permission.missing", (await Assert.ThrowsAsync<Engine.Contracts.Commands.CommandRefusedException>(() => till.Site.AskAsync(new ReadDashboard(null)))).Code);
        }
    }

    private static void At(Till till, int day, int hour, int minute = 0) =>
        till.Site.Time.Now = new DateTimeOffset(2026, 12, day, hour, minute, 0, TimeSpan.FromHours(5)).ToUniversalTime();

    private static Task<ReportTable> RunAsync(Till till, string name) => till.Site.AskAsync(new RunReport(name, [till.Site.Site], Today, Today));

    private static decimal Sum(ReportTable table, string column)
    {
        var place = table.Columns.Select((c, i) => (c.Name, i)).Single(c => c.Name == column).i;
        return table.Rows.Sum(r => (decimal)r[place]!);
    }
}
