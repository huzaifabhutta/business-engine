using Engine.Contracts.Commands;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Contracts.Tax;
using Engine.Core.Amounts;
using Engine.Runtime.Items;
using Engine.Runtime.Security;
using Engine.Runtime.Settings;
using Engine.Storage.Sync;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Tables;

namespace Engine.Storage.Tests.Sync;

public sealed class SiteSettingsTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_price_from_the_cloud_is_used_from_now_on_and_old_bills_stay_as_they_were()
    {
        await using var pair = await OpenManagedAsync();
        var till = pair.Till;
        var old = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(old));
        var before = await till.SendAsync(new IssueReceipt(old.SaleId, ReceiptMedium.Paper));

        await pair.SendToCloudAsync(new SaveItem(till.Large with { Price = new Money(1_900), Name = "Very large" }));
        await pair.DownloadAsync();
        var item = Assert.Single(await till.Site.AskAsync(new FindItems("Very large")));
        Assert.Equal(1_900, item.Price);
        var after = await till.SendAsync(new IssueReceipt(old.SaleId, ReceiptMedium.Paper));
        Assert.Equal(before.Lines.Select(l => (l.Name, l.UnitPrice, l.Total)), after.Lines.Select(l => (l.Name, l.UnitPrice, l.Total)));

        // The screens hear of it, and the cloud does not get its own rows back.
        Assert.Equal(2, (await till.Site.EventsAsync()).Count(e => e.Type == "settings.received"));
        Assert.Equal(2, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM audit_entries WHERE action = 'settings.received'"));
        var waiting = (await pair.Outbox.ReadNextAsync(Cancel))!;
        Assert.DoesNotContain(waiting.Entries, e => e.Table is "items" or "site_settings" || e.Table.StartsWith("restaurant_", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_site_has_exactly_the_settings_of_the_cloud_also_after_removals_and_swapped_codes()
    {
        await using var pair = await OpenManagedAsync();
        var (hall, roof) = (new Area(Guid.NewGuid(), "Hall", 1, true), new Area(Guid.NewGuid(), "Roof", 2, true));
        await pair.SendToCloudAsync(new SaveArea(hall));
        await pair.SendToCloudAsync(new SaveArea(roof));
        await pair.DownloadAsync();
        await CheckSameAsync(pair);

        var (large, small) = (pair.Till.Large, pair.Till.Small);
        await pair.SendToCloudAsync(new SaveItem(large with { Code = "X" }));
        await pair.SendToCloudAsync(new SaveItem(small with { Code = large.Code }));
        await pair.SendToCloudAsync(new SaveItem(large with { Code = small.Code }));
        await pair.Cloud.TamperAsync("restaurant_areas", $"DELETE FROM restaurant_areas WHERE area_id = '{hall.AreaId}'");
        await pair.DownloadAsync();
        await CheckSameAsync(pair);
        Assert.Equal(1, await pair.Till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM restaurant_areas"));
        Assert.False(await pair.DownloadAsync());

        // Something got lost at the site. All settings together repair it, and the screens have nothing to read again.
        await pair.Till.Site.Raw.ExecuteAsync("UPDATE sync_state SET is_receiving = 1; DELETE FROM items; UPDATE sync_state SET is_receiving = 0");
        Assert.False(await pair.DownloadAsync(isComplete: true));
        await CheckSameAsync(pair);
    }

    [Fact]
    public async Task The_site_refuses_to_change_what_the_cloud_manages_but_goes_on_with_its_work()
    {
        await using var pair = await OpenManagedAsync();
        var till = pair.Till;
        Assert.Equal("settings.managed-in-cloud", await till.RefusalAsync(new SaveItem(till.Large with { Price = new Money(1) })));
        Assert.Equal("settings.managed-in-cloud", await till.RefusalAsync(new SaveArea(new Area(Guid.NewGuid(), "Hall", 1, true))));
        Assert.Equal("settings.managed-in-cloud", await till.RefusalAsync(new ApplySettings(Sample.Settings(till.Site.Staff))));
        Assert.Equal("settings.managed-in-cloud", await till.RefusalAsync(new SaveSiteProfile("Other", "Other", "Other", null, "en", 10)));
        Assert.True((await till.Site.AskAsync(new ReadSiteProfile())).IsManagedOnline);

        // The cloud says the same. Each place knows for itself whether it is the one where they are changed.
        Assert.True((await pair.AskCloudAsync(new ReadSiteProfile())).IsManagedOnline);

        // PINs belong to the site, and so does everything that is sold.
        await till.SendAsync(new SetPin(till.Site.Staff[StaffRole.Operator], new SecretText("73164208")));
        await MixedWork.DoAsync(till);
        await pair.SendAllAsync();
        await MixedWork.CheckReportsAsync(pair, new DateOnly(2026, 12, 28), new DateOnly(2026, 12, 28));
    }

    [Fact]
    public async Task Someone_who_is_removed_online_is_signed_out_at_the_site_and_their_name_stays_known()
    {
        await using var pair = await OpenManagedAsync();
        var site = pair.Till.Site;
        var sana = site.Staff[StaffRole.Operator];
        await site.SendAsync(new SetPin(sana, new SecretText("73164208")));
        site.Role = StaffRole.Operator;
        var code = (await site.SendAsync(new SignIn(new SecretText("73164208")))).Code!;
        site.Role = StaffRole.Owner;
        var authenticator = new Authenticator(site.Database, site.Time);
        Assert.Equal(sana, await FindUserAsync());

        await pair.SendToCloudAsync(new RemoveStaffMember(sana));
        await pair.DownloadAsync();

        Assert.Equal("staff.signed-out", (await Assert.ThrowsAsync<CommandRefusedException>(FindUserAsync)).Code);
        Assert.Contains(new StaffName(sana, "Sana"), await site.AskAsync(new ListStaffNames()));

        Task<Guid> FindUserAsync() => authenticator.FindUserAsync(site.Business, site.Site, site.Device, site.DeviceKey, code, Cancel);
    }

    [Fact]
    public async Task An_open_order_keeps_the_price_from_when_each_item_was_added()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var till = pair.Till;
        var (group, naan, size) = (new MenuGroup(Guid.NewGuid(), "Bread", 1, true), Sample.Item("N", "Naan", 40), new DishSize(Guid.NewGuid(), null, 40));
        var dish = new Dish(naan.ItemId, group.GroupId, 1, true, [size]);
        await till.SendAsync(new SaveMenuGroup(group));
        await till.SendAsync(new SaveItem(naan));
        await till.SendAsync(new SaveDish(dish));
        var line = Till.Line(naan, 3) with { VariantId = size.SizeId, UnitPrice = 40 };
        var order = new OrderDraft(
            Guid.NewGuid(), "takeaway", [line], new Fulfilment(FulfilmentMethod.Immediate, null, null, null), [],
            new Dictionary<string, string> { ["waiter"] = $"{till.Site.User}" });
        await till.SendAsync(new PlaceOrder(order));
        await pair.SendAllAsync();
        await pair.CloudSettings.ManageAsync(pair.Sender.BusinessId, Cancel);

        // The naan gets dearer, and the order does not. One more of it costs the new price, on a line of its own.
        await pair.SendToCloudAsync(new SaveDish(dish with { Sizes = [size with { Price = 55 }] }));
        await pair.DownloadAsync();
        Assert.Equal(40, Assert.Single(await till.Site.AskAsync(new ListOpenOrders())).Content.Lines[0].UnitPrice);
        var more = await Assert.ThrowsAsync<CommandRefusedException>(() => till.SendAsync(new ChangeOrder(order with { Lines = [line with { Quantity = 4 }] }, 1)));
        Assert.Equal("The price of Naan is now Rs 55. Add it again.", more.Message);
        var both = order with { Lines = [line, line with { LineId = Guid.NewGuid(), Quantity = 1, UnitPrice = 55 }] };
        Assert.Equal(2, await till.SendAsync(new ChangeOrder(both, 1)));

        // Then nobody can order it any more, but these guests still pay what they saw: 3 x 40 and 55, with 16% tax.
        await pair.SendToCloudAsync(new SaveDish(dish with { IsActive = false }));
        await pair.DownloadAsync();
        await Assert.ThrowsAsync<CommandRefusedException>(() => till.SendAsync(new PlaceOrder(order with { OrderId = Guid.NewGuid() })));
        Assert.Equal(203, (await till.SendAsync(new CompleteSale(OrderTests.Sale(both, Till.Pay(PaymentMethod.Cash, 203))))).Total);
    }

    [Fact]
    public async Task A_room_arranged_online_is_the_same_at_the_site_and_guests_at_a_removed_table_stay()
    {
        await using var pair = await OpenManagedAsync();
        var hall = new Area(Guid.NewGuid(), "Hall", 1, true);
        Table[] tables = [.. Enumerable.Range(1, 3).Select(n => new Table(Guid.NewGuid(), hall.AreaId, $"{n}", 4, true))];
        RoomPart[] parts = [new(Guid.NewGuid(), hall.AreaId, RoomPartKind.Kitchen, 826, 18, 110, 190), new(Guid.NewGuid(), hall.AreaId, RoomPartKind.Door, 16, 400, 62, 62)];
        await pair.SendToCloudAsync(new SaveArea(hall));
        await pair.SendToCloudAsync(new ArrangeArea(hall.AreaId, [tables[0] with { Place = new TablePlace(300, 300, TableShape.Round, false) }, .. tables[1..]], parts, []));
        await pair.DownloadAsync();
        await CheckSameAsync(pair);
        var plan = await pair.Till.Site.AskAsync(new ListTables());
        Assert.Equal((3, 2), (plan.Tables.Count(t => t.Place is not null), plan.Parts.Count));

        // The owner does not know yet that guests sit there, because the site is offline.
        var line = Till.Line(pair.Till.Large, 1);
        var (group, size) = (new MenuGroup(Guid.NewGuid(), "Main", 1, true), new DishSize(Guid.NewGuid(), null, 1_800));
        await pair.SendToCloudAsync(new SaveMenuGroup(group));
        await pair.SendToCloudAsync(new SaveDish(new Dish(line.ItemId, group.GroupId, 1, true, [size])));
        await pair.DownloadAsync();
        var order = new OrderDraft(
            Guid.NewGuid(), "dine-in", [line with { VariantId = size.SizeId, UnitPrice = 1_800 }], new Fulfilment(FulfilmentMethod.Immediate, null, null, null), [],
            new Dictionary<string, string> { ["waiter"] = $"{pair.Till.Site.User}", ["table"] = $"{tables[2].TableId}" });
        await pair.Till.SendAsync(new PlaceOrder(order));
        await pair.SendToCloudAsync(new ArrangeArea(hall.AreaId, tables[..2], parts[..1], [tables[2].TableId]));
        await pair.DownloadAsync();
        await CheckSameAsync(pair);
        Assert.Single((await pair.Till.Site.AskAsync(new ListTables())).Parts);
        Assert.Equal(2, await pair.Till.SendAsync(new ChangeOrder(order with { Lines = [order.Lines[0] with { Quantity = 2 }] }, 1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task What_a_site_changed_before_it_heard_of_the_move_never_wins_over_the_cloud(bool isNewSite)
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var (site, settings) = (pair.Till.Site, Sample.Settings(pair.Till.Site.Staff) with { Modules = ["restaurant"] });
        if (isNewSite) await pair.CloudSettings.ManageAsync(pair.Sender.BusinessId, Cancel);
        await pair.SendAllAsync();
        if (!isNewSite) await pair.CloudSettings.ManageAsync(pair.Sender.BusinessId, Cancel);

        await site.SendAsync(new ApplySettings(settings with { BusinessName = "Changed at the site" }));
        await site.SendAsync(new ApplySettings(settings with { BusinessName = "Changed at the site again" }));
        await pair.SendAllAsync();
        await pair.DownloadAsync();
        Assert.Equal(settings.BusinessName, await NameAsync());

        await pair.SendToCloudAsync(new ApplySettings(settings with { BusinessName = "Changed in the cloud" }));
        await pair.DownloadAsync();
        Assert.Equal("Changed in the cloud", await NameAsync());

        async Task<string> NameAsync() => (await pair.Till.ReadAsync(t => t.Settings.FindLatestAsync(Cancel)))!.BusinessName;
    }

    /// <summary>The program of the authority runs at the site, and every station has a number of its own.</summary>
    [Fact]
    public async Task Each_site_enters_its_own_numbers_for_the_tax_authority_and_keeps_them_when_new_settings_arrive()
    {
        await using var pair = await OpenManagedAsync();
        await pair.Till.SendAsync(new SaveTaxConnection(new Dictionary<string, string> { ["1"] = "100005" }, Sample.Submission.Classifications));
        await pair.SendAllAsync();
        await pair.SendToCloudAsync(new SaveStaffMember(Guid.NewGuid(), "Nadia", StaffRole.Operator));
        Assert.True(await pair.DownloadAsync());

        Assert.Equal("100005", (await pair.Till.Site.AskAsync(new ReadTaxConnection())).Stations.Single(s => s.Code == "1").Registration);
        await pair.CheckSameAsync("tax_connections");
    }

    [Fact]
    public async Task Settings_that_would_stop_the_site_are_refused_and_the_old_ones_stay()
    {
        await using var pair = await OpenManagedAsync();
        var site = pair.Till.Site;
        var good = (await pair.CloudSettings.ReadAsync(pair.Sender, 0, Cancel))!;
        var before = await pair.Outbox.ReadSettingsVersionAsync(Cancel);
        var settings = good.Rows.Last(r => r.Table == "site_settings");
        var faults = new[]
        {
            // A module that only a newer program has, no settings that can be read, and a row that breaks in the middle.
            good.Rows.Append(settings with { RowJson = settings.RowJson.Replace("restaurant", "pharmacy", StringComparison.Ordinal).Replace("\"version\": 1", "\"version\": 9", StringComparison.Ordinal) }),
            good.Rows.Append(settings with { RowJson = settings.RowJson.Replace("\"version\": 1", "\"version\": 9", StringComparison.Ordinal).Replace("Asia/Karachi", "Asia/Nowhere", StringComparison.Ordinal) }),
            good.Rows.Append(new SettingsRow("restaurant_place_groups", false, """{"business_id": null}""")),
        };
        foreach (var rows in faults)
        {
            await Assert.ThrowsAnyAsync<Exception>(() => pair.Till.SendAsync(new ReceiveSettings(new SettingsDownload(good.Version + 5, true, [.. rows]))));
            Assert.Equal(before, await pair.Outbox.ReadSettingsVersionAsync(Cancel));
            await SiteOutboxTests.SellAsync(pair.Till);
        }

        await CheckSameAsync(pair);
        Assert.Equal(3, await site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM documents"));
    }

    private static async Task CheckSameAsync(SyncPair pair)
    {
        foreach (var table in SettingsTables.All(pair.Till.Site.Modules.Structures)) await pair.CheckSameAsync(table);
    }

    private async Task<SyncPair> OpenManagedAsync()
    {
        var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        await pair.CloudSettings.ManageAsync(pair.Sender.BusinessId, Cancel);
        await pair.DownloadAsync();
        await pair.SendAllAsync();
        return pair;
    }
}
