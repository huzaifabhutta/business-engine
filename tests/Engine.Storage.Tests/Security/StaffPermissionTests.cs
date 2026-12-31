using Engine.Contracts.Cash;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Runtime.Modules;
using Engine.Runtime.Settings;

namespace Engine.Storage.Tests.Security;

/// <summary>What an owner gives to one person or takes away.</summary>
public sealed class StaffPermissionTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [OnEachDatabase]
    public async Task What_an_owner_gives_or_takes_away_counts_from_the_next_action(DatabaseKind kind)
    {
        await using var site = await OpenAsync(kind);
        site.Role = StaffRole.Operator;
        Assert.Equal("permission.missing", await RefusedAsync(site, new ReadTaxBacklog()));
        await site.SendAsync(new OpenDrawer("Change"));

        await ChangeAsync(site, StaffRole.Operator, "orders.take", "tax.manage");

        site.Role = StaffRole.Operator;
        Assert.NotNull(await site.AskAsync(new ReadTaxBacklog()));
        Assert.Equal("permission.missing", await site.RefusalAsync(new OpenDrawer("Change")));

        // Nobody else got it.
        Assert.Equal(["orders.take", "tax.manage", "work.prepare"], (await PermissionsAsync(site, StaffRole.Operator)).Except(["everyone"]).Order());
        Assert.Contains("sales.sell", await PermissionsAsync(site, StaffRole.Manager));

        // And back to what the role says.
        await ChangeAsync(site, StaffRole.Operator, "orders.take", "sales.sell");
        site.Role = StaffRole.Operator;
        await site.SendAsync(new OpenDrawer("Change"));
    }

    [Fact]
    public async Task Nobody_can_be_given_the_settings_and_only_an_owner_gives_anything()
    {
        await using var site = await OpenAsync(DatabaseKind.Sqlite);
        var manager = site.Staff[StaffRole.Manager];
        foreach (var permission in new[] { "settings.change", "everyone", "work.prepare", "reports.all-sites", "settlements.manage", "sales.everything" })
            Assert.Equal("staff.permission-unknown", await site.RefusalAsync(new ChangePermissions(manager, [permission])));
        Assert.Equal("staff.unknown-person", await site.RefusalAsync(new ChangePermissions(Guid.NewGuid(), [])));
        Assert.DoesNotContain(await site.AskAsync(new ReadPermissions()), p => p.Name is "settings.change" or "everyone" or "work.prepare");

        site.Role = StaffRole.Manager;
        Assert.Equal("permission.missing", await site.RefusalAsync(new ChangePermissions(manager, ["items.manage"])));
        Assert.Equal("permission.missing", await RefusedAsync(site, new ReadPermissions()));
    }

    [Fact]
    public async Task An_owner_and_a_technician_always_have_what_their_role_says()
    {
        await using var site = await OpenAsync(DatabaseKind.Sqlite);
        await site.SendAsync(new SaveStaffMember(site.Staff[StaffRole.Technician], "Usman", StaffRole.Technician));
        foreach (var role in new[] { StaffRole.Owner, StaffRole.Technician })
            Assert.Equal("staff.permissions-fixed", await site.RefusalAsync(new ChangePermissions(site.Staff[role], ["orders.take"])));

        // Settings that came another way do not lock an owner out, and give a technician nothing.
        var settings = Sample.Settings(site.Staff);
        await site.SendAsync(new ApplySettings(settings with
        {
            Staff = [.. settings.Staff.Select(s => s.Role == StaffRole.Owner ? s with { Taken = ["settings.change", "sales.sell"] } : s with { Given = ["settings.change"] })],
        }));
        Assert.Contains("settings.change", await PermissionsAsync(site, StaffRole.Owner));
        Assert.Contains("sales.sell", await PermissionsAsync(site, StaffRole.Owner));
        Assert.DoesNotContain("settings.change", await PermissionsAsync(site, StaffRole.Manager));
    }

    [Fact]
    public async Task Another_role_begins_without_exceptions_and_another_name_keeps_them()
    {
        await using var site = await OpenAsync(DatabaseKind.Sqlite);
        var person = site.Staff[StaffRole.Operator];
        await ChangeAsync(site, StaffRole.Operator, "orders.take", "reports.view");

        await site.SendAsync(new SaveStaffMember(person, "Sana Tariq", StaffRole.Operator));
        Assert.Equal(["everyone", "orders.take", "reports.view", "work.prepare"], (await PermissionsAsync(site, StaffRole.Operator)).Order());

        await site.SendAsync(new SaveStaffMember(person, "Sana Tariq", StaffRole.Assistant));
        Assert.Equal(["everyone", "orders.take", "payments.collect", "work.prepare"], (await PermissionsAsync(site, StaffRole.Operator)).Order());
    }

    [Fact]
    public async Task The_records_say_who_changed_the_permissions_of_whom_and_how_they_were()
    {
        await using var site = await OpenAsync(DatabaseKind.Sqlite);
        await ChangeAsync(site, StaffRole.Operator, "orders.take", "sales.sell", "sales.return");
        var details = await site.Raw.ReadAsync<string>("SELECT details_json FROM audit_entries WHERE action = 'staff.permissions-changed'");
        Assert.Contains("\"before\":", details, StringComparison.Ordinal);
        Assert.Contains("\"given\":[\"sales.return\"]", details, StringComparison.Ordinal);
    }

    private async Task<TestSite> OpenAsync(DatabaseKind kind)
    {
        var site = await TestSite.CreateAsync(kind, server);
        await site.SetUpAsync();
        return site;
    }

    private static async Task ChangeAsync(TestSite site, StaffRole person, params string[] permissions)
    {
        site.Role = StaffRole.Owner;
        await site.SendAsync(new ChangePermissions(site.Staff[person], permissions));
    }

    private static async Task<IReadOnlyList<string>> PermissionsAsync(TestSite site, StaffRole person)
    {
        var info = await new SiteInfoReader(site.Database, ModuleHost.None).ReadAsync(site.Business, site.Site, site.Device, null, null, Cancel);
        return info.Staff.Single(s => s.UserId == site.Staff[person]).Permissions;
    }

    private static async Task<string> RefusedAsync<TResult>(TestSite site, Engine.Contracts.Queries.IQuery<TResult> query) =>
        (await Assert.ThrowsAsync<CommandRefusedException>(() => site.AskAsync(query))).Code;
}
