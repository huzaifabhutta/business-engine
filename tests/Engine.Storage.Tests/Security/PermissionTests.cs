using Engine.Contracts.Devices;
using Engine.Contracts.Security;
using Engine.Runtime;
using Engine.Runtime.Commands;
using Engine.Runtime.Items;
using Engine.Runtime.Jobs;
using Engine.Runtime.Licences;
using Engine.Runtime.Modules;
using Engine.Runtime.Recovery;
using Engine.Runtime.Requests;
using Engine.Runtime.Security;
using Engine.Runtime.Settings;
using Engine.Runtime.Taxes;
using Engine.Storage.Tests.Documents;

namespace Engine.Storage.Tests.Security;

public sealed class PermissionTests(PostgresServer server)
{
    private static readonly SystemSecretSource Secrets = new();

    private static IReadOnlyList<ICommandHandler> Commands => EngineHandlers.CreateAll(
        new SystemIdSource(TimeProvider.System), Secrets, new PinHasher(Secrets), new NoticeList(), ModuleHost.None, TimeProvider.System);

    [Fact]
    public void Every_command_and_query_needs_a_permission_that_an_owner_has()
    {
        var needed = Commands.OfType<ISiteCommandHandler>().Select(h => (h.CommandType, h.Permission))
            .Concat(EngineHandlers.CreateQueries(ModuleHost.None).Select(h => (h.QueryType, h.Permission))).ToArray();

        Assert.True(needed.Length > 20, "Too few handlers were found.");
        Assert.All(needed, n => Assert.True(RolePermissions.Has(StaffRole.Owner, n.Permission), $"{n.Item1.Name} needs the unknown permission '{n.Permission}'."));
    }

    [Fact]
    public void Only_starting_a_site_asking_for_a_device_and_what_comes_from_the_cloud_need_nobody_from_the_site()
    {
        var open = Commands.Where(h => h is not ISiteCommandHandler).Select(h => h.CommandType);
        Assert.Equal([typeof(SetUpSite), typeof(RequestDevice), typeof(ReceiveSettings), typeof(ContinueSite), typeof(RenewAccess), typeof(RecoverRecords), typeof(ReceiveRequests), typeof(ReceiveLicence), typeof(StartTaxRequest), typeof(RecordTaxResult), typeof(RecordJobState)], open);
    }

    /// <summary>A new command or query must not reach technicians by accident, because they may see nothing of the business.</summary>
    [Fact]
    public void A_technician_can_do_only_what_the_computer_and_its_devices_need()
    {
        var allowed = Commands.OfType<ISiteCommandHandler>().Select(h => (h.CommandType, h.Permission))
            .Concat(EngineHandlers.CreateQueries(ModuleHost.None).Select(h => (h.QueryType, h.Permission)))
            .Where(n => RolePermissions.Has(StaffRole.Technician, n.Permission)).Select(n => n.Item1.Name).Order(StringComparer.Ordinal);
        Assert.Equal(["ApproveDevice", "BlockDevice", "CheckTaxService", "ListDevices", "ListReports", "ReadTaxConnection", "SaveTaxConnection", "SetPin", "SignIn", "SignOut"], allowed);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Someone_without_the_permission_is_refused_and_nothing_is_saved(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.SetUpAsync();
        site.Role = StaffRole.Manager;
        var before = await site.Raw.ReadAsync<long>("SELECT COUNT(*) FROM audit_entries");

        Assert.Equal("permission.missing", await site.RefusalAsync(new SaveItem(Sample.Item("A", "A"))));

        Assert.Equal(before, await site.Raw.ReadAsync<long>("SELECT COUNT(*) FROM audit_entries"));
        Assert.Equal(0, await site.Raw.ReadAsync<long>("SELECT COUNT(*) FROM items"));
    }

    [Fact]
    public async Task Someone_who_does_not_work_at_the_site_is_refused()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        await site.SetUpAsync();
        var settings = Sample.Settings(site.Staff);
        await site.SendAsync(new ApplySettings(settings with { Staff = [.. settings.Staff.Where(s => s.Role != StaffRole.Operator)] }));

        site.Role = StaffRole.Operator;
        Assert.Equal("staff.unknown", await site.RefusalAsync(new SignOut()));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_site_can_be_set_up_only_once(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.SetUpAsync();
        Assert.Equal("settings.exist", await site.RefusalAsync(SetUp(site)));
    }

    [Fact]
    public async Task A_site_is_only_set_up_by_its_owner_with_a_safe_key_and_pin()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        Assert.Equal("settings.missing", await site.RefusalAsync(new SignOut()));
        Assert.Equal("device.key-weak", await site.RefusalAsync(SetUp(site) with { DeviceKey = new("short") }));
        Assert.Equal("device.name-missing", await site.RefusalAsync(SetUp(site) with { DeviceName = " " }));
        Assert.Equal("settings.code-invalid", await site.RefusalAsync(SetUp(site) with { StationCode = "till-1" }));
        foreach (var pin in new[] { "123", "123456789", "12a4", "۱۲۳۴" })
            Assert.Equal("pin.invalid", await site.RefusalAsync(SetUp(site) with { OwnerPin = new(pin) }));

        site.Role = StaffRole.Manager;
        Assert.Equal("settings.owner-missing", await site.RefusalAsync(SetUp(site)));
    }

    [Fact]
    public async Task An_owner_cannot_lock_themselves_out()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server);
        await site.SetUpAsync();
        var settings = Sample.Settings(site.Staff);
        var other = new StaffMember(Guid.NewGuid(), "Zainab", StaffRole.Owner);
        Assert.Equal("settings.own-role", await site.RefusalAsync(
            new ApplySettings(settings with { Staff = [other, .. settings.Staff.Where(s => s.Role != StaffRole.Owner)] })));
    }

    private static SetUpSite SetUp(TestSite site) => new(Sample.Settings(site.Staff), TestSite.OwnerPin, "Counter", site.DeviceKey, "1");
}
