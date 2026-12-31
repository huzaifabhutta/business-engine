using Engine.Contracts.Security;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Modules.Restaurant;
using Modules.Restaurant.Tables;

namespace Modules.Restaurant.Tests;

public sealed class TableTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task Tables_are_listed_in_the_order_a_person_expects(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Manager;
        foreach (var name in new[] { "10", "Window", " 9 " }) await diner.Till.SendAsync(new SaveTable(diner.One with { TableId = Guid.NewGuid(), Name = name }));
        await diner.Till.SendAsync(new SaveArea(new Area(Guid.NewGuid(), "Roof", 0, true)));

        diner.Site.Role = StaffRole.Operator;
        var plan = await diner.Site.AskAsync(new ListTables());
        Assert.Equal(["Roof", "Hall"], plan.Areas.Select(a => a.Name));
        Assert.Equal(["1", "2", "9", "10", "Window"], plan.Tables.Select(t => t.Name));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Two_tables_never_have_the_same_name_and_an_area_with_tables_stays(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Manager;
        var copy = diner.One with { TableId = Guid.NewGuid() };

        Assert.Equal("restaurant.name-used", await diner.Till.RefusalAsync(new SaveTable(copy)));
        Assert.Equal("restaurant.name-used", await diner.Till.RefusalAsync(new SaveArea(diner.Hall with { AreaId = Guid.NewGuid(), Name = "HALL" })));
        Assert.Equal("restaurant.area-in-use", await diner.Till.RefusalAsync(new SaveArea(diner.Hall with { IsActive = false })));
        Assert.Equal("restaurant.name-invalid", await diner.Till.RefusalAsync(new SaveTable(copy with { Name = " " })));
        Assert.Equal("restaurant.seats-invalid", await diner.Till.RefusalAsync(new SaveTable(copy with { Name = "3", Seats = 0 })));
        Assert.Equal("restaurant.area-unknown", await diner.Till.RefusalAsync(new SaveTable(copy with { Name = "3", AreaId = Guid.NewGuid() })));

        // A name is free again when its table is gone.
        await diner.Till.SendAsync(new SaveTable(diner.One with { IsActive = false }));
        await diner.Till.SendAsync(new SaveTable(copy));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Only_those_who_may_can_change_tables(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        Assert.Equal("permission.missing", await diner.Till.RefusalAsync(new SaveTable(diner.One)));
        Assert.Equal("permission.missing", await diner.Till.RefusalAsync(new SaveArea(diner.Hall)));
    }
}
