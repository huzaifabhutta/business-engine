using Engine.Contracts.Devices;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Security;

public sealed class DeviceTests(PostgresServer server)
{
    private static readonly SecretText Key = new(new string('t', 40));

    [Theory]
    [OnEachDatabase]
    public async Task A_new_device_can_do_nothing_until_a_manager_approves_it(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var (counter, tablet) = (till.Site.Device, Guid.NewGuid());
        till.Site.Role = StaffRole.Operator;

        till.Site.Device = tablet;
        Assert.Equal("device.not-approved", await till.RefusalAsync(new SignOut()));
        Assert.Equal(DeviceState.Waiting, await till.SendAsync(new RequestDevice("Tablet", Key)));
        Assert.Equal("device.not-approved", await till.RefusalAsync(new SignOut()));
        Assert.Equal("device.not-approved", await till.RefusalAsync(new ApproveDevice(tablet, null)));

        till.Site.Device = counter;
        Assert.Equal("permission.missing", await till.RefusalAsync(new ApproveDevice(tablet, null)));
        till.Site.Role = StaffRole.Manager;
        Assert.Equal(
            [new("Counter", DeviceState.Approved), new("Tablet", DeviceState.Waiting)],
            (await till.Site.AskAsync(new ListDevices())).Select(d => new KeyValuePair<string, DeviceState>(d.Name, d.State)));
        await till.SendAsync(new ApproveDevice(tablet, null));

        till.Site.Device = tablet;
        till.Site.Role = StaffRole.Operator;
        Assert.True(await till.SendAsync(new SignOut()));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_blocked_device_is_refused_at_once(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var (counter, tablet) = (till.Site.Device, await AddAsync(till, "2"));
        till.Site.Device = tablet;
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(sale));

        till.Site.Device = counter;
        Assert.Equal("device.reason-missing", await till.RefusalAsync(new BlockDevice(tablet, " ")));
        await till.SendAsync(new BlockDevice(tablet, "Lost"));

        till.Site.Device = tablet;
        Assert.Equal("device.blocked", await till.RefusalAsync(new CompleteSale(sale with { SaleId = Guid.NewGuid() })));
        Assert.Equal(DeviceState.Blocked, await till.SendAsync(new RequestDevice("Tablet", Key)));
        Assert.Equal("device.blocked", await till.RefusalAsync(new SignOut()));

        till.Site.Device = counter;
        await till.SendAsync(new ApproveDevice(tablet, "2"));
        till.Site.Device = tablet;
        Assert.True(await till.SendAsync(new SignOut()));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_device_without_a_station_code_takes_orders_and_sells_nothing_without_one(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.Device = await AddAsync(till, null);

        await till.SendAsync(new PlaceOrder(OrderTests.Draft(till)));

        Assert.Equal("payment.order-missing", await till.RefusalAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204)))));
        Assert.Equal("payment.order-missing", await till.RefusalAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Card, 2_052)))));
        Assert.Equal("device.no-station", await till.RefusalAsync(
            new PlaceOrder(OrderTests.Draft(till) with { Advances = [Till.Pay(PaymentMethod.Cash, 500)] })));
    }

    [Fact]
    public async Task Each_station_has_a_code_of_its_own_and_keeps_it()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var second = await AddAsync(till, "2");
        Assert.Equal("device.station-fixed", await till.RefusalAsync(new ApproveDevice(second, "3")));
        Assert.Equal("device.station-fixed", await till.RefusalAsync(new ApproveDevice(second, null)));

        var third = await AddAsync(till, null);
        Assert.Equal("device.station-used", await till.RefusalAsync(new ApproveDevice(third, "2")));
        Assert.Equal("settings.code-invalid", await till.RefusalAsync(new ApproveDevice(third, "no 3")));
        Assert.Equal("device.unknown", await till.RefusalAsync(new ApproveDevice(Guid.NewGuid(), "4")));
        Assert.Equal("device.unknown", await till.RefusalAsync(new BlockDevice(Guid.NewGuid(), "Lost")));
        Assert.Equal("device.own", await till.RefusalAsync(new BlockDevice(till.Site.Device, "Lost")));
    }

    [Fact]
    public async Task Nobody_can_take_over_a_known_device_with_another_key()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        Assert.Equal("device.exists", await till.RefusalAsync(new RequestDevice("Counter", Key)));
        Assert.Equal(DeviceState.Approved, await till.SendAsync(new RequestDevice("Counter", till.Site.DeviceKey)));
    }

    /// <summary>Asks for a new device and approves it as the owner on the counter.</summary>
    private static async Task<Guid> AddAsync(Till till, string? stationCode)
    {
        var (counter, added) = (till.Site.Device, Guid.NewGuid());
        till.Site.Device = added;
        await till.SendAsync(new RequestDevice("Tablet", Key));
        till.Site.Device = counter;
        await till.SendAsync(new ApproveDevice(added, stationCode));
        return added;
    }
}
