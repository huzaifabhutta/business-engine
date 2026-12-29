using Engine.Contracts.Cash;
using Engine.Contracts.Devices;
using Engine.Contracts.Reports;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Cash;

public sealed class DrawerTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task An_opening_without_a_sale_is_among_the_exceptions_with_its_reason_and_person(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        Assert.Equal(Today, await till.SendAsync(new OpenDrawer("کھلے پیسے")));

        var seen = Assert.Single(await ExceptionsAsync(till));
        Assert.Equal(
            (ExceptionKind.DrawerOpened, 0m, till.Site.Device, till.Site.User, "کھلے پیسے", Today),
            (seen.Kind, seen.Amount, seen.SubjectId, seen.OperatorId, seen.Reason, seen.BusinessDate));

        // It moves no money, so the drawer has nothing to count.
        Assert.Empty((await till.Site.AskAsync(new ReadOpenDay())).Holders);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Without_a_reason_or_at_a_device_without_a_drawer_nothing_opens(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        foreach (var reason in new[] { "", "  " }) Assert.Equal("cash.reason-missing", await till.RefusalAsync(new OpenDrawer(reason)));

        var (counter, tablet) = (till.Site.Device, Guid.NewGuid());
        till.Site.Device = tablet;
        await till.SendAsync(new RequestDevice("Tablet", till.Site.DeviceKey));
        till.Site.Device = counter;
        await till.SendAsync(new ApproveDevice(tablet, null));
        till.Site.Device = tablet;
        Assert.Equal("device.no-station", await till.RefusalAsync(new OpenDrawer("Change")));
        Assert.Empty(await ExceptionsAsync(till));
    }

    private static Task<IReadOnlyList<ExceptionRecord>> ExceptionsAsync(Till till) => till.ReadAsync(
        t => t.Reports.ReadExceptionsAsync(new ReportRequest(till.Site.Business, [till.Site.Site], Today, Today), CancellationToken.None));
}
