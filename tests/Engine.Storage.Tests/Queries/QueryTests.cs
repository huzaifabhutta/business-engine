using System.Data.Common;
using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Items;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Queries;

public sealed class QueryTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [OnEachDatabase]
    public async Task Queries_check_the_device_and_the_person_like_commands(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.Role = StaffRole.Operator;
        Assert.Equal("permission.missing", await RefusalAsync(till));

        till.Site.Role = StaffRole.Owner;
        till.Site.Device = Guid.NewGuid();
        Assert.Equal("device.not-approved", await RefusalAsync(till));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Nothing_can_be_written_while_reading_and_the_next_command_still_can(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await using (var reading = await till.Site.Database.BeginReadAsync(till.Site.Business, till.Site.Site, Cancel))
        {
            var refusal = await Assert.ThrowsAnyAsync<DbException>(() => reading.Items.SaveAsync(Sample.Item("X", "X"), Cancel));
            Assert.Contains("read", refusal.Message, StringComparison.OrdinalIgnoreCase);
        }

        await till.SendAsync(new SaveItem(Sample.Item("X", "X")));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_query_and_a_sale_do_not_wait_for_each_other_and_a_query_sees_one_moment(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await SellAsync(till);
        var request = new ReportRequest(till.Site.Business, [till.Site.Site], Today, Today);

        await using var reading = await till.Site.Database.BeginReadAsync(till.Site.Business, till.Site.Site, Cancel);
        Assert.Equal(1, await reading.SaleRecords.ReadSalesAsync(request, Cancel).CountAsync(Cancel));
        await SellAsync(till).WaitAsync(TimeSpan.FromSeconds(5), Cancel);
        Assert.Equal(1, await reading.SaleRecords.ReadSalesAsync(request, Cancel).CountAsync(Cancel));

        await using var writing = await till.Site.Database.BeginAsync(till.Site.Business, till.Site.Site, Cancel);
        Assert.Equal(2, (await till.Site.AskAsync(new ListDevices()).WaitAsync(TimeSpan.FromSeconds(5), Cancel)).Count + 1);
    }

    [Fact]
    public async Task Unknown_reports_and_reversed_dates_are_refused()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        Assert.Equal("report.unknown", await RefusalAsync(till, "Nothing"));
        Assert.Equal("report.dates-invalid", await RefusalAsync(till, "Tax", Today.AddDays(1)));
    }

    private static Task<CompletedSale> SellAsync(Till till) => till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));

    private static async Task<string> RefusalAsync(Till till, string report = "Tax", DateOnly? from = null) =>
        (await Assert.ThrowsAsync<CommandRefusedException>(
            () => till.Site.AskAsync(new RunReport(report, [till.Site.Site], from ?? Today, Today)))).Code;
}
