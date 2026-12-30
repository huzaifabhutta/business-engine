using System.Net;
using App.Site.Tests;
using App.Site.Tests.Taxes;
using Engine.Contracts.Cash;
using Engine.Contracts.Receipts;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Storage.Tests;

namespace App.Site.Live.Tests;

/// <summary>A site that has practised begins with real sales.</summary>
public sealed class GoingLiveTests
{
    [Fact]
    public async Task The_site_goes_on_at_the_same_address_with_the_same_devices_and_pins_but_without_any_test_sale()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await LiveSite.OpenAsync(service);
        var tablet = await node.AddTabletAsync();
        var practised = await LiveSite.SellAsync(node);
        await LiveSite.CloseAsync(node);
        var address = node.Node.Address;

        await LiveSite.GoLiveAsync(node);

        Assert.Equal(address, node.Node.Address);
        Assert.Equal((HttpStatusCode.Unauthorized, "staff.signed-out"), await tablet.RefusalAsync(new ReadOpenDay()));
        await tablet.SignInAsync(node.Staff[StaffRole.Operator], TestNode.OperatorPin);
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        Assert.False((await node.Counter.AskAsync(new ReadTaxConnection())).IsTest);
        Assert.Equal("0", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents"));

        var real = await LiveSite.SellAsync(node);
        Assert.Equal(practised.InvoiceNumber, real.InvoiceNumber);
        Assert.Equal("1", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents WHERE is_test_mode = 0"));
        Assert.Equal("tax.live-already", (await node.Counter.RefusalAsync(LiveSite.Command)).Code);
    }

    [Fact]
    public async Task The_first_entry_of_the_real_records_names_the_owner_and_the_test_records_stay_in_their_own_folder()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await LiveSite.OpenAsync(service);
        await LiveSite.SellAsync(node);
        await LiveSite.CloseAsync(node);
        var before = await File.ReadAllTextAsync(Path.Combine(node.Folder, "node-id"), TestContext.Current.CancellationToken);

        await LiveSite.GoLiveAsync(node);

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
        await using var node = await LiveSite.OpenAsync(service);
        Directory.CreateDirectory(Path.Combine(node.Folder, "backups"));
        await File.WriteAllTextAsync(Path.Combine(node.Folder, "backups", "site-20261201T000000Z.backup"), "practised", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(node.Folder, "printers.json"), "[]", TestContext.Current.CancellationToken);

        await LiveSite.GoLiveAsync(node);

        Assert.True(File.Exists(Path.Combine(node.Folder, "printers.json")));
        Assert.True(File.Exists(Path.Combine(node.Folder, "test", "backups", "site-20261201T000000Z.backup")));
        Assert.False(File.Exists(Path.Combine(node.Folder, "backups", "site-20261201T000000Z.backup")));
    }

    [Fact]
    public async Task A_business_that_sends_no_invoices_goes_live_too_and_its_receipts_say_that_they_are_no_tax_invoice()
    {
        await using var node = await TestNode.OpenAsync();
        var alone = new GoLive(new Dictionary<string, string>(), IsConnected: false);
        Assert.Equal("tax.rate-unconfirmed", (await node.Counter.RefusalAsync(alone)).Code);
        await LiveSite.ConfirmRatesAsync(node);
        Assert.Equal("tax.connection-incomplete", (await node.Counter.RefusalAsync(LiveSite.Command)).Code);
        await LiveSite.GoLiveAsync(node, alone);
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);

        var sale = await LiveSite.SellAsync(node);
        Assert.Equal("1", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents WHERE is_test_mode = 0"));
        var receipt = await node.Counter.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper));
        Assert.Equal((TaxStatus.NotRequired, false), (receipt.TaxResult.Status, receipt.IsTestMode));
        Assert.False((await node.Counter.AskAsync(new ReadTaxConnection())).IsConnected);
        Assert.Equal("tax.live-already", (await node.Counter.RefusalAsync(alone)).Code);
    }

    [Fact]
    public async Task It_can_connect_later_and_from_then_on_no_invoice_is_left_out()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await LiveSite.OpenAsync(service);
        await SiteWork.WaitAsync(node, (await LiveSite.SellAsync(node)).SaleId, TaxStatus.Issued);
        await LiveSite.CloseAsync(node);
        var tested = service.Received.Length;
        await LiveSite.GoLiveAsync(node, new GoLive(new Dictionary<string, string>(), IsConnected: false));
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        var codes = Sample.Submission.Classifications;

        // While something is missing, everything goes on as before. What was used for testing stays refused.
        await node.Counter.SendAsync(new SaveTaxConnection(new Dictionary<string, string>(), codes));
        var known = await node.Counter.AskAsync(new ReadTaxConnection());
        Assert.False(known.IsConnected);
        Assert.All(known.Categories, c => Assert.NotNull(c.Classification));
        Assert.Equal(TaxStatus.NotRequired, await ReadStatusAsync(node, (await LiveSite.SellAsync(node)).SaleId));
        Assert.Equal("settings.tax-registration-used", (await node.Counter.RefusalAsync(new SaveTaxConnection(Sample.Submission.Registrations, codes))).Code);
        Assert.Equal(tested, service.Received.Length);

        await node.Counter.SendAsync(new SaveTaxConnection(LiveSite.Command.Registrations, codes));
        Assert.True((await node.Counter.AskAsync(new ReadTaxConnection())).IsConnected);
        await SiteWork.WaitAsync(node, (await LiveSite.SellAsync(node)).SaleId, TaxStatus.Issued);

        // Whoever deletes the numbers again does not get rid of the authority. The invoices wait.
        await node.Counter.SendAsync(new SaveTaxConnection(new Dictionary<string, string>(), new Dictionary<string, string>()));
        Assert.Equal(TaxStatus.Pending, await ReadStatusAsync(node, (await LiveSite.SellAsync(node)).SaleId));
        Assert.True((await node.Counter.AskAsync(new ReadTaxConnection())).IsConnected);
    }

    private static async Task<TaxStatus> ReadStatusAsync(TestNode node, Guid saleId) =>
        (await node.Counter.SendAsync(new IssueReceipt(saleId, ReceiptMedium.Paper))).TaxResult.Status;

    [Fact]
    public async Task A_refused_wish_leaves_the_site_testing_and_nothing_behind()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await LiveSite.OpenAsync(service);
        await LiveSite.SellAsync(node);
        Assert.Equal("tax.live-day-open", (await node.Counter.RefusalAsync(LiveSite.Command)).Code);
        Assert.False(node.Node.LiveReady.IsCompleted);
        Assert.True((await node.Counter.AskAsync(new ReadTaxConnection())).IsTest);
        Assert.Empty(Directory.GetFiles(node.Folder, "*real*").Concat(Directory.GetFiles(node.Folder, "going-live*")));
    }
}
