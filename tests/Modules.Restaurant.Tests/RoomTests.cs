using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Modules.Restaurant;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Modules.Restaurant.Tests;

public sealed class RoomTests(PostgresServer server)
{
    private static readonly TablePlace Corner = new(60, 60, TableShape.Straight, false);
    private static readonly TablePlace Middle = new(400, 250, TableShape.Round, false);

    [Theory]
    [OnEachDatabase]
    public async Task A_room_keeps_where_everything_stands(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        var three = new Table(Guid.NewGuid(), diner.Hall.AreaId, "3", 8, true) { Place = new TablePlace(700, 200, TableShape.Straight, true) };
        RoomPart[] parts = [Part(diner, RoomPartKind.Door, 16, 300, 62, 62), Part(diner, RoomPartKind.Kitchen, 826, 18, 110, 100)];
        await diner.Till.SendAsync(Arrange(diner, [diner.One with { Place = Corner }, diner.Two with { Place = Middle }, three], parts));

        var plan = await diner.Site.AskAsync(new ListTables());
        Assert.Equal([Corner, Middle, three.Place], plan.Tables.Select(t => t.Place));
        Assert.Equal(parts.OrderBy(p => p.Y), plan.Parts);

        // Changing the seats does not move a table, and what is missing in the next drawing is taken away.
        await diner.Till.SendAsync(new SaveTable(diner.One with { Seats = 2 }));
        await diner.Till.SendAsync(Arrange(diner, [diner.One with { Seats = 2, Place = Corner }, diner.Two with { Place = Middle }], parts[..1], three.TableId));
        plan = await diner.Site.AskAsync(new ListTables());
        Assert.Equal([(true, Corner), (true, Middle), (false, three.Place)], plan.Tables.Select(t => (t.IsActive, t.Place)));
        Assert.Equal(parts[..1], plan.Parts);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Tables_from_before_get_a_free_place_that_stays_the_same(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        for (var name = 3; name <= 30; name++) await diner.Till.SendAsync(new SaveTable(diner.One with { TableId = Guid.NewGuid(), Name = $"{name}" }));
        await diner.Till.SendAsync(new SaveTable(diner.Two with { Place = Middle }));

        var plan = await diner.Site.AskAsync(new ListTables());
        Assert.All(plan.Tables, table => Assert.NotNull(table.Place));
        Assert.Null(Room.FindProblem(plan.Tables, []));
        Assert.Equal(Middle, plan.Tables.Single(t => t.Name == "2").Place);
        Assert.Equal(plan.Tables, (await diner.Site.AskAsync(new ListTables())).Tables);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_table_that_no_longer_fits_into_a_full_room_is_still_listed(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        var hall = new Table(Guid.NewGuid(), diner.Hall.AreaId, "Banquet 1", 500, true);
        for (var number = 1; number <= 5; number++) await diner.Till.SendAsync(new SaveTable(hall with { TableId = Guid.NewGuid(), Name = $"Banquet {number}" }));
        var plan = await diner.Site.AskAsync(new ListTables());
        Assert.Equal(7, plan.Tables.Count);
        Assert.Contains(plan.Tables, t => t.Place is null);
        Assert.Contains(plan.Tables, t => t.Name.StartsWith("Banquet", StringComparison.Ordinal) && t.Place is not null);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Overlapping_tables_or_tables_outside_are_refused_and_nothing_is_saved(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        await diner.Till.SendAsync(Arrange(diner, [diner.One with { Place = Corner }, diner.Two with { Place = Middle }]));
        var before = await diner.Site.AskAsync(new ListTables());

        await RefuseAsync("restaurant.room-overlap", diner.Two with { Place = Corner with { X = Corner.X + 110 } });
        await RefuseAsync("restaurant.room-overlap", diner.Two with { Place = Middle }, Part(diner, RoomPartKind.Wall, 400, 100, 10, 200));
        await RefuseAsync("restaurant.room-overlap", diner.Two with { Place = Middle }, Part(diner, RoomPartKind.Door, 40, 60, 62, 62));
        await RefuseAsync("restaurant.room-outside", diner.Two with { Place = Middle with { X = 860 } });
        await RefuseAsync("restaurant.room-outside", diner.Two with { Place = Middle with { Y = -1 } });
        await RefuseAsync("restaurant.room-outside", diner.Two with { Place = Middle }, Part(diner, RoomPartKind.Door, 930, 60, 62, 62));
        await RefuseAsync("restaurant.room-part-invalid", diner.Two with { Place = Middle }, Part(diner, RoomPartKind.Wall, 40, 500, 0, 10));
        Assert.Equal("restaurant.room-overlap", await diner.Till.RefusalAsync(new SaveTable(diner.Two with { Place = Corner })));

        async Task RefuseAsync(string code, Table two, params RoomPart[] parts)
        {
            var moved = diner.One with { Name = "First", Place = Corner with { Y = 62 } };
            Assert.Equal(code, await diner.Till.RefusalAsync(Arrange(diner, [moved, two], parts)));
            var after = await diner.Site.AskAsync(new ListTables());
            Assert.Equal(before.Tables, after.Tables);
            Assert.Equal(before.Parts, after.Parts);
        }
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_table_with_an_open_order_cannot_be_removed(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        diner.Site.Role = StaffRole.Operator;
        var order = diner.Order(diner.Two, Diner.Line(diner.Karahi, diner.KarahiDish.Sizes[0]));
        await diner.Till.SendAsync(new PlaceOrder(order));
        diner.Site.Role = StaffRole.Manager;

        Assert.Equal("restaurant.table-in-use", await diner.Till.RefusalAsync(Arrange(diner, [diner.One with { Name = "7" }], [], diner.Two.TableId)));
        Assert.Equal("restaurant.table-in-use", await diner.Till.RefusalAsync(new SaveTable(diner.Two with { IsActive = false })));
        Assert.Equal(["1", "2"], (await diner.Site.AskAsync(new ListTables())).Tables.Where(t => t.IsActive).Select(t => t.Name));

        // The guests move, and then the table can go.
        await diner.Till.SendAsync(new ChangeOrder(
            order with { Attributes = new Dictionary<string, string>(order.Attributes!) { [OrderAttributes.Table] = $"{diner.One.TableId}" } }, 1));
        await diner.Till.SendAsync(Arrange(diner, [diner.One], [], diner.Two.TableId));
        Assert.Equal(["1"], (await diner.Site.AskAsync(new ListTables())).Tables.Where(t => t.IsActive).Select(t => t.Name));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Nobody_overwrites_what_somebody_else_added_to_the_room(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        var roof = new Area(Guid.NewGuid(), "Roof", 2, true);
        await diner.Till.SendAsync(new SaveArea(roof));
        var stool = new Table(Guid.NewGuid(), roof.AreaId, "Stool", 1, true);
        await diner.Till.SendAsync(new SaveTable(stool));

        Assert.Equal("restaurant.room-changed", await diner.Till.RefusalAsync(Arrange(diner, [diner.One])));
        Assert.Equal("restaurant.room-changed", await diner.Till.RefusalAsync(Arrange(diner, [diner.One, diner.Two, stool])));
        Assert.Equal("restaurant.room-repeated", await diner.Till.RefusalAsync(Arrange(diner, [diner.One, diner.Two], [], diner.Two.TableId)));
        Assert.Equal("restaurant.name-used", await diner.Till.RefusalAsync(Arrange(diner, [diner.One, diner.Two with { Name = "stool" }])));
        Assert.Equal("restaurant.area-unknown", await diner.Till.RefusalAsync(new ArrangeArea(Guid.NewGuid(), [], [], [])));

        // Two tables can swap their names in one step.
        await diner.Till.SendAsync(Arrange(diner, [diner.One with { Name = "2" }, diner.Two with { Name = "1" }]));
        diner.Site.Role = StaffRole.Operator;
        Assert.Equal("permission.missing", await diner.Till.RefusalAsync(Arrange(diner, [diner.One, diner.Two])));
    }

    private async Task<Diner> OpenAsync(DatabaseKind kind)
    {
        var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Manager;
        return diner;
    }

    private static ArrangeArea Arrange(Diner diner, Table[] tables, RoomPart[]? parts = null, params Guid[] removed) =>
        new(diner.Hall.AreaId, tables, parts ?? [], removed);

    private static RoomPart Part(Diner diner, RoomPartKind kind, int x, int y, int width, int height) =>
        new(Guid.NewGuid(), diner.Hall.AreaId, kind, x, y, width, height);
}
