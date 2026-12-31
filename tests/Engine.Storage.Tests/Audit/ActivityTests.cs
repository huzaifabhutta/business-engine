using System.Diagnostics;
using Engine.Contracts.Activity;
using Engine.Contracts.Cash;
using Engine.Contracts.Commands;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Modules.Restaurant;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Costs;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Orders;

namespace Engine.Storage.Tests.Audit;

/// <summary>What an owner finds in the activity log.</summary>
public sealed class ActivityTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task It_says_who_removed_an_item_gave_a_discount_and_changed_a_price_with_the_values(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var (karahi, naan) = (Diner.Line(diner.Karahi, diner.Half, 2), Diner.Line(diner.Naan, diner.Plain, 4));
        var order = diner.Order(diner.One, karahi, naan);
        await diner.Till.SendAsync(new PlaceOrder(order));
        order = order with { Lines = [karahi with { Quantity = 1 }] };
        await diner.Till.SendAsync(new ChangeOrder(order, 1));
        diner.Site.Role = StaffRole.Manager;
        var sale = new SaleDraft(Guid.NewGuid(), order.OrderId, order.Lines, 200, [Till.Pay(PaymentMethod.Cash, 870)]);
        await diner.Till.SendAsync(new CompleteSale(sale));
        diner.Site.Role = StaffRole.Owner;
        await diner.Till.SendAsync(new SaveDish(diner.KarahiDish with { Sizes = [diner.Half with { Price = 990 }, diner.Full] }));

        var removed = Assert.Single(await FindAsync(diner.Site, "order.reduced"));
        Assert.Equal((diner.Site.Staff[StaffRole.Operator], "Sana", $"{diner.One.TableId}"), (removed.UserId, removed.Person, removed.OrderAttributes![OrderAttributes.Table]));
        Assert.Equal(
            [new ActivityFact("quantity", "Chicken Karahi", "2", "1"), new ActivityFact("quantity", "Naan", "4", null)], removed.Facts);

        var given = Assert.Single(await FindAsync(diner.Site, "discount.given"));
        Assert.Equal((diner.Site.Staff[StaffRole.Manager], $"{diner.One.TableId}"), (given.UserId, given.OrderAttributes![OrderAttributes.Table]));
        Assert.Matches("^[A-Z0-9-]+$", given.Subject);
        Assert.Contains(new ActivityFact("amount", null, null, "200.00"), given.Facts);

        var changed = (await FindAsync(diner.Site, "restaurant.save-dish"))[0];
        Assert.Equal((diner.Site.Staff[StaffRole.Owner], "Chicken Karahi"), (changed.UserId, changed.Subject));
        Assert.Equal([new ActivityFact("price", "Half", "950", "990")], changed.Facts);
    }

    [Fact]
    public async Task What_items_cost_is_only_shown_to_people_who_may_see_costs()
    {
        await using var diner = await Diner.OpenAsync(DatabaseKind.Sqlite, server);
        diner.Site.Role = StaffRole.Owner;
        await diner.Till.SendAsync(new SaveCosts(diner.Karahi.ItemId, [new(diner.Half.SizeId, 400)]));
        await diner.Till.SendAsync(new SaveCosts(diner.Karahi.ItemId, [new(diner.Half.SizeId, 420)]));
        var saved = await FindAsync(diner.Site, "restaurant.save-costs");
        Assert.Equal([new ActivityFact("cost", "Half", "400", "420")], saved[0].Facts);
        Assert.Equal([new ActivityFact("cost", "Half", null, "400")], saved[1].Facts);

        diner.Site.Role = StaffRole.Manager;
        Assert.Empty(await FindAsync(diner.Site, "restaurant.save-costs"));
        var all = await diner.Site.AskAsync(new SearchActivity(Today, Today));
        Assert.NotEmpty(all.Entries);
        Assert.DoesNotContain(all.Entries, e => e.Facts.Any(f => f.Name == "cost"));

        diner.Site.Role = StaffRole.Operator;
        Assert.Equal("permission.missing", await RefusalAsync(diner.Site, new SearchActivity(Today, Today)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Page_after_page_every_entry_comes_once_and_the_newest_first(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.Role = StaffRole.Operator;
        for (var i = 1; i <= 120; i++)
        {
            // Several entries at the same moment must not get lost between two pages.
            if (i % 7 == 0) till.Site.Time.Now += TimeSpan.FromMinutes(1);
            await till.SendAsync(new OpenDrawer($"Number {i}"));
        }

        var reasons = new List<string>();
        var search = new SearchActivity(Today, Today) { UserId = till.Site.User };
        for (string? next = string.Empty; next is not null;)
        {
            var page = await AskAsManagerAsync(till.Site, search with { After = next.Length == 0 ? null : next });
            Assert.InRange(page.Entries.Count, 1, 50);
            reasons.AddRange(page.Entries.Select(e => e.Facts.Single(f => f.Name == "reason").Now!));
            next = page.Next;
        }

        Assert.Equal(Enumerable.Range(1, 120).Reverse().Select(i => $"Number {i}"), reasons);
        Assert.Empty((await AskAsManagerAsync(till.Site, search with { UserId = Guid.NewGuid() })).Entries);
        Assert.Empty((await AskAsManagerAsync(till.Site, search with { From = Today.AddDays(-9), To = Today.AddDays(-1) })).Entries);
        Assert.Empty((await AskAsManagerAsync(till.Site, search with { From = Today.AddDays(1), To = Today.AddDays(9) })).Entries);

        till.Site.Role = StaffRole.Manager;
        Assert.Equal("activity.period-invalid", await RefusalAsync(till.Site, search with { To = Today.AddDays(-1) }));
        Assert.Equal("activity.place-unknown", await RefusalAsync(till.Site, search with { After = "1_2_3" }));
    }

    [Fact]
    public async Task Changes_of_the_staff_name_the_person_and_say_what_is_different()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        till.Site.Role = StaffRole.Owner;
        var person = till.Site.Staff[StaffRole.Operator];
        await till.SendAsync(new SaveStaffMember(person, "Kiran", StaffRole.Manager));
        await till.SendAsync(new RemoveStaffMember(person));

        var saved = Assert.Single(await FindAsync(till.Site, "staff.saved"));
        Assert.Equal("Kiran", saved.Subject);
        Assert.Equal([new ActivityFact("name", null, "Sana", "Kiran"), new ActivityFact("role", null, "Operator", "Manager")], saved.Facts);
        Assert.Equal("Kiran", Assert.Single(await FindAsync(till.Site, "staff.removed")).Subject);
    }

    [Theory]
    [OnEachDatabase]
    [Trait("Speed", "Slow")]
    public async Task Every_page_is_there_quickly_after_six_years(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.Role = StaffRole.Owner;
        await till.SendAsync(new OpenDrawer("The only one"));
        await FillAsync(till.Site, days: 2_190, perDay: 700);

        var first = Today.AddDays(-2_190);
        var slowest = 0.0;
        await MeasureAsync(new SearchActivity(Today, Today));
        await MeasureAsync(new SearchActivity(first, Today));
        await MeasureAsync(new SearchActivity(first.AddDays(1_000), first.AddDays(1_000)));
        await MeasureAsync(new SearchActivity(first, Today) { UserId = till.Site.Staff[StaffRole.Manager] });

        // The worst case: everything has to be looked at to find a single one.
        var rare = await MeasureAsync(new SearchActivity(first, Today) { Actions = ["drawer.opened"] });
        Assert.Single(rare.Entries);
        var page = await MeasureAsync(new SearchActivity(first.AddDays(5), first.AddDays(9)));
        for (var i = 0; i < 3; i++) page = await MeasureAsync(new SearchActivity(first.AddDays(5), first.AddDays(9)) { After = page.Next });
        Assert.Equal(50, page.Entries.Count);
        TestContext.Current.SendDiagnosticMessage($"{kind}: slowest page {slowest:0.00} s");
        Assert.True(slowest < 2, $"The slowest page took {slowest:0.00} s.");

        async Task<ActivityPage> MeasureAsync(SearchActivity search)
        {
            // Other test programs use the same disk. They can only make a search slower, so the fastest of three says what it needs itself.
            var (found, fastest) = ((ActivityPage?)null, double.MaxValue);
            for (var i = 0; i < 3; i++)
            {
                var watch = Stopwatch.StartNew();
                found = await till.Site.AskAsync(search);
                fastest = Math.Min(fastest, watch.Elapsed.TotalSeconds);
            }

            slowest = Math.Max(slowest, fastest);
            return found!;
        }
    }

    private static async Task<IReadOnlyList<ActivityInfo>> FindAsync(TestSite site, string action) =>
        (await site.AskAsync(new SearchActivity(Today, Today) { Actions = [action] })).Entries;

    private static async Task<ActivityPage> AskAsManagerAsync(TestSite site, SearchActivity search)
    {
        var role = site.Role;
        site.Role = StaffRole.Manager;
        var page = await site.AskAsync(search);
        site.Role = role;
        return page;
    }

    private static async Task<string> RefusalAsync(TestSite site, SearchActivity search) =>
        (await Assert.ThrowsAnyAsync<Exception>(() => site.AskAsync(search))) switch
        {
            CommandRefusedException refused => refused.Code,
            Core.Refusals.RefusedException refused => refused.Code,
            var other => other.Message,
        };

    /// <summary>Puts old entries of another computer of the site straight into the database.</summary>
    private static async Task FillAsync(TestSite site, int days, int perDay)
    {
        var isSqlite = site.Raw.Kind == DatabaseKind.Sqlite;
        string Id(Guid id) => isSqlite ? $"'{site.Raw.Id(id)}'" : $"'{site.Raw.Id(id)}'::uuid";
        var at = isSqlite
            ? $"strftime('%Y-%m-%dT%H:%M:%S.0000000Z', '2026-12-27', '-' || (s.i / {perDay}) || ' days', '+' || (s.i % {perDay} * 100) || ' seconds')"
            : $"to_char(TIMESTAMP '2026-12-27' - make_interval(days => s.i / {perDay}) + make_interval(secs => s.i % {perDay} * 100), 'YYYY-MM-DD\"T\"HH24:MI:SS\".0000000Z\"')";
        await using var connection = await site.Raw.OpenAsync(asOwner: true);
        await using var command = connection.CreateCommand();
        command.CommandTimeout = 120;
        command.CommandText =
            $$"""
            WITH RECURSIVE s(i) AS (SELECT 0 UNION ALL SELECT i + 1 FROM s WHERE i + 1 < {{days * perDay}})
            INSERT INTO audit_entries (business_id, site_id, node_id, sequence, written_at, user_id, device_id, command_id, action, subject_id, details_json, previous_fingerprint)
            SELECT {{Id(site.Business)}}, {{Id(site.Site)}}, {{Id(Guid.NewGuid())}}, s.i + 1, {{at}}, {{Id(site.Staff[StaffRole.Operator])}}, {{Id(site.Device)}}, {{Id(Guid.NewGuid())}},
              'sale.completed', {{Id(Guid.NewGuid())}}, '{"invoiceNumber":"LHR-1-000001","discount":"0.00","net":"600.00","tax":"96.00","total":"696.00"}', '' FROM s
            """;
        await command.ExecuteNonQueryAsync();
    }
}
