using System.Net;
using App.Site.Tests;
using App.Site.Tests.Taxes;
using Engine.Contracts.Cash;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Contracts.Tax;

namespace App.Site.Live.Tests;

/// <summary>A site that has practised begins with real sales.</summary>
public sealed class GoingLiveTests
{
    internal static readonly GoLive Command = new(new Dictionary<string, string> { ["1"] = "700001", ["2"] = "700002" });

    [Fact]
    public async Task The_site_goes_on_at_the_same_address_with_the_same_devices_and_pins_but_without_any_test_sale()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await OpenAsync(service);
        var tablet = await node.AddTabletAsync();
        var practised = await SellAsync(node);
        await CloseAsync(node);
        var address = node.Node.Address;

        await GoLiveAsync(node);

        Assert.Equal(address, node.Node.Address);
        Assert.Equal((HttpStatusCode.Unauthorized, "staff.signed-out"), await tablet.RefusalAsync(new ReadOpenDay()));
        await tablet.SignInAsync(node.Staff[StaffRole.Operator], TestNode.OperatorPin);
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        Assert.False((await node.Counter.AskAsync(new ReadTaxConnection())).IsTest);
        Assert.Equal("0", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents"));

        var real = await SellAsync(node);
        Assert.Equal(practised.InvoiceNumber, real.InvoiceNumber);
        Assert.Equal("1", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents WHERE is_test_mode = 0"));
        Assert.Equal("tax.live-already", (await node.Counter.RefusalAsync(Command)).Code);
    }

    [Fact]
    public async Task The_first_entry_of_the_real_records_names_the_owner_and_the_test_records_stay_in_their_own_folder()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await OpenAsync(service);
        await SellAsync(node);
        await CloseAsync(node);
        var before = await File.ReadAllTextAsync(Path.Combine(node.Folder, "node-id"), TestContext.Current.CancellationToken);

        await GoLiveAsync(node);

        Assert.Equal($"site.continued {node.Staff[StaffRole.Owner]}".ToUpperInvariant(), (await node.ReadTextAsync("SELECT action || ' ' || user_id FROM audit_entries ORDER BY sequence LIMIT 1"))!.ToUpperInvariant());
        Assert.Equal(before, await File.ReadAllTextAsync(Path.Combine(node.Folder, "test", "node-id"), TestContext.Current.CancellationToken));
        Assert.NotEqual(before, await File.ReadAllTextAsync(Path.Combine(node.Folder, "node-id"), TestContext.Current.CancellationToken));
        Assert.Equal("1 went live", await node.ReadTextAsync(
            "SELECT (SELECT COUNT(*) FROM documents WHERE is_test_mode = 1) || CASE WHEN EXISTS (SELECT 1 FROM audit_entries WHERE action = 'tax.went-live') THEN ' went live' ELSE '' END", "test/site.db"));
        Assert.Empty(Directory.GetFiles(node.Folder, "*real*").Concat(Directory.GetFiles(node.Folder, "going-live*")));
    }

    [Fact]
    public async Task Printers_and_the_door_for_tablets_stay_and_backups_of_the_time_of_testing_do_not_count_as_real_ones()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await OpenAsync(service);
        Directory.CreateDirectory(Path.Combine(node.Folder, "backups"));
        await File.WriteAllTextAsync(Path.Combine(node.Folder, "backups", "site-20261201T000000Z.backup"), "practised", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(node.Folder, "printers.json"), "[]", TestContext.Current.CancellationToken);

        await GoLiveAsync(node);

        Assert.True(File.Exists(Path.Combine(node.Folder, "printers.json")));
        Assert.True(File.Exists(Path.Combine(node.Folder, "test", "backups", "site-20261201T000000Z.backup")));
        Assert.False(File.Exists(Path.Combine(node.Folder, "backups", "site-20261201T000000Z.backup")));
    }

    [Fact]
    public async Task A_refused_wish_leaves_the_site_testing_and_nothing_behind()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await OpenAsync(service);
        await SellAsync(node);
        Assert.Equal("tax.live-day-open", (await node.Counter.RefusalAsync(Command)).Code);
        Assert.False(node.Node.LiveReady.IsCompleted);
        Assert.True((await node.Counter.AskAsync(new ReadTaxConnection())).IsTest);
        Assert.Empty(Directory.GetFiles(node.Folder, "*real*").Concat(Directory.GetFiles(node.Folder, "going-live*")));
    }

    internal static async Task GoLiveAsync(TestNode node)
    {
        var before = node.Node;
        await node.Counter.SendAsync(Command);
        for (var i = 0; ReferenceEquals(before, node.Node) && i < 500; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
        Assert.NotSame(before, node.Node);
    }

    /// <summary>A site that could go live.</summary>
    internal static async Task<TestNode> OpenAsync(PunjabSimulator service)
    {
        var node = await TestNode.OpenAsync(service.Address);
        var today = (await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate;
        await node.Counter.SendAsync(new ChangeTaxRates(today, [new("standard", "Cash", 16), new("standard", "Digital", 8)], IsConfirmed: true));
        return node;
    }

    internal static Task<CompletedSale> SellAsync(TestNode node) => node.Counter.SendAsync(new CompleteSale(new SaleDraft(
        Guid.NewGuid(), null, [new SaleLine(Guid.NewGuid(), node.Tea.ItemId, null, null, "Tea", 1, 100, 0, "standard")], 0, [new Payment(PaymentMethod.Cash, 116, null)])));

    internal static async Task CloseAsync(TestNode node, decimal cash = 116)
    {
        var open = await node.Counter.AskAsync(new ReadOpenDay());
        await node.Counter.SendAsync(new CloseDay(open.BusinessDate, [.. open.Holders.Select(h => new CashCount(h.HolderId, cash))]));
    }
}
