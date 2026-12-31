using Engine.Contracts.Commands;
using Engine.Contracts.Findings;
using Engine.Contracts.Queries;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Findings;
using Engine.Storage.Tests.Modules.Restaurant;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Costs;

namespace Modules.Restaurant.Tests;

/// <summary>Costs of a half karahi for 950, a full one for 1,800 and naan for 40.</summary>
public sealed class CostTests(PostgresServer server)
{
    private const string Report = "restaurant.profit-by-dish";
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task Only_an_owner_sees_and_changes_what_a_dish_costs(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var save = new SaveCosts(diner.Karahi.ItemId, [new(diner.Half.SizeId, 400), new(diner.Full.SizeId, 760.50m)]);
        foreach (var role in new[] { StaffRole.Operator, StaffRole.Manager })
        {
            diner.Site.Role = role;
            Assert.Equal("permission.missing", await diner.Till.RefusalAsync(save));
            Assert.Equal("permission.missing", await RefusalAsync(diner, new ReadCosts()));
            Assert.Equal("permission.missing", await RefusalAsync(diner, new RunReport(Report, [diner.Site.Site], Today, Today)));
        }

        Assert.DoesNotContain(Report, (await diner.Site.AskAsync(new ListReports())).Select(r => r.Name));
        diner.Site.Role = StaffRole.Owner;
        Assert.Contains(Report, (await diner.Site.AskAsync(new ListReports())).Select(r => r.Name));
        Assert.Empty(await diner.Site.AskAsync(new ReadCosts()));
        await diner.Till.SendAsync(save);
        Assert.Equal([400m, 760.50m], await ReadAsync());

        // One changes, and the other is not known any more.
        await diner.Till.SendAsync(new SaveCosts(diner.Karahi.ItemId, [new(diner.Half.SizeId, 420)]));
        Assert.Equal([420m, 760.50m], await ReadAsync());
        await diner.Till.SendAsync(new SaveCosts(diner.Karahi.ItemId, [new(diner.Full.SizeId, null)]));
        Assert.Equal([420m], await ReadAsync());

        Assert.Equal("restaurant.price-invalid", await diner.Till.RefusalAsync(new SaveCosts(diner.Karahi.ItemId, [new(diner.Half.SizeId, -1)])));
        Assert.Equal("restaurant.size-of-other-dish", await diner.Till.RefusalAsync(new SaveCosts(diner.Karahi.ItemId, [new(diner.Plain.SizeId, 5)])));
        Assert.Equal("restaurant.size-of-other-dish", await diner.Till.RefusalAsync(new SaveCosts(diner.Karahi.ItemId, [new(Guid.NewGuid(), 5)])));
        Assert.Equal([420m], await ReadAsync());

        async Task<IEnumerable<decimal>> ReadAsync() => (await diner.Site.AskAsync(new ReadCosts())).Select(c => c.Cost!.Value).Order();
    }

    [Theory]
    [OnEachDatabase]
    public async Task The_profit_of_each_dish_is_what_was_paid_without_tax_minus_its_cost(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Owner;
        await diner.Till.SendAsync(new SaveCosts(diner.Karahi.ItemId, [new(diner.Half.SizeId, 400.25m)]));
        await diner.Till.SendAsync(new SaveCosts(diner.Naan.ItemId, [new(diner.Plain.SizeId, 50)]));
        var sale = new SaleDraft(
            Guid.NewGuid(), null, [Diner.Line(diner.Karahi, diner.Half, 2), Diner.Line(diner.Karahi, diner.Full), Diner.Line(diner.Naan, diner.Plain, 3)], 0,
            [Till.Pay(PaymentMethod.Cash, 4_431.20m)]);
        await diner.Till.SendAsync(new CompleteSale(sale));

        // Nobody typed what a full one costs. Naan costs more than it brings.
        Assert.Equal(
            ["Chicken Karahi|2|1900|800.5|42|1099.5", "Naan|3|120|150|125|-30", "Chicken Karahi|1||||"], await RunAsync(diner));

        // One naan comes back.
        ReturnLine[] naan = [new(sale.Lines[2].LineId, 1, false)];
        var back = await diner.Site.AskAsync(new PriceReturn(sale.SaleId, naan));
        await diner.Till.SendAsync(new ReturnGoods(new ReturnDraft(Guid.NewGuid(), sale.SaleId, naan, [Till.Pay(PaymentMethod.Cash, back.Total)], "Cold")));
        Assert.Equal("Naan|2|80|100|125|-20", (await RunAsync(diner))[1]);
    }

    [Theory]
    [OnEachDatabase]
    public async Task The_owner_is_told_which_dish_earns_most_and_which_earn_little(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Owner;
        var weeks = new SoldWeeks(diner.Till);

        // Each is sold for 50 before tax.
        await SellAsync(diner.Karahi, diner.Half.SizeId, 100);
        await SellAsync(diner.Karahi, diner.Full.SizeId, 60);
        await SellAsync(diner.Naan, diner.Plain.SizeId, 40);
        await SetAsync(half: 24.70m, full: null, naan: null);
        Assert.Empty(await AskAsync());

        await SetAsync(half: 24.70m, full: 25, naan: 50.01m);
        Assert.Equal(
            [
                new("restaurant.earns-most", FindingTone.Good, "Chicken Karahi", ColumnKind.Money, 2_530, null, Report),
                new("restaurant.below-cost", FindingTone.Bad, "Naan", ColumnKind.Money, -0.40m, null, Report),
                new("restaurant.earns-little", FindingTone.Bad, "Chicken Karahi", ColumnKind.Percent, 50, null, Report),
            ],
            await AskAsync());
        var rows = (await diner.Site.AskAsync(new RunReport(Report, [diner.Site.Site], SoldWeeks.Last.AddDays(-6), SoldWeeks.Last))).Rows;
        Assert.Equal([(2_530m, 49m), (1_500m, 50m), (-0.40m, 100m)], rows.Select(r => ((decimal)r[5]!, (decimal)r[4]!)));

        diner.Site.Role = StaffRole.Manager;
        Assert.Empty(await AskAsync());

        Task SellAsync(Engine.Runtime.Items.Item item, Guid size, int bills) => weeks.SellAsync(SoldWeeks.Last, SoldWeeks.Last, item, bills, 20, size: size);

        async Task SetAsync(decimal? half, decimal? full, decimal? naan)
        {
            await diner.Till.SendAsync(new SaveCosts(diner.Karahi.ItemId, [new(diner.Half.SizeId, half), new(diner.Full.SizeId, full)]));
            await diner.Till.SendAsync(new SaveCosts(diner.Naan.ItemId, [new(diner.Plain.SizeId, naan)]));
        }

        async Task<IEnumerable<Finding>> AskAsync() =>
            (await diner.Site.AskAsync(new ReadFindings(diner.Site.Site, 1, null))).Findings.Where(f => f.Report == Report);
    }

    private static async Task<string> RefusalAsync<TResult>(Diner diner, IQuery<TResult> query) =>
        (await Assert.ThrowsAsync<CommandRefusedException>(() => diner.Site.AskAsync(query))).Code;

    private static async Task<string[]> RunAsync(Diner diner) =>
        [.. (await diner.Site.AskAsync(new RunReport(Report, [diner.Site.Site], Today, Today))).Rows.Select(r => string.Join('|', r.Select(c => c is decimal d ? $"{d:0.##}" : c)))];
}
