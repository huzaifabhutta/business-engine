using App.Cloud.Tests;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Core.Health;
using Engine.Runtime.Recovery;
using Engine.Runtime.Taxes;
using Engine.Storage;
using Engine.Storage.Sync;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;

namespace App.Cloud.Sync.Tests;

public sealed class SiteListTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Support_sees_version_last_sync_waiting_invoices_errors_and_warnings_of_each_site()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var sales = new[] { await SellAsync(pair), await SellAsync(pair), await SellAsync(pair) };
        await pair.Till.SendAsync(new StartTaxRequest(sales[0], "100001", "{}"));
        await pair.Till.SendAsync(new RecordTaxResult(sales[0], new TaxResult(TaxStatus.Uncertain, null, null, "tax.no-answer"), null));
        await pair.Till.Site.NoteComputerAsync(new ComputerCondition("1.4.0", 5, pair.Till.Site.Time.Now, "backup.disk-full", 7));
        await pair.SendAllAsync();
        var newcomer = (Business: Guid.NewGuid(), Site: Guid.NewGuid());
        await pair.Inbox.AllowAsync(newcomer.Business, newcomer.Site, new SecretText(new string('n', 64)), Cancel);

        var sites = await ReadAsync(pair);
        Assert.Equal(2, sites.Count);
        var site = sites[0];
        Assert.Equal((pair.Sender.BusinessId, pair.Sender.SiteId, 2L, 1L, 0), (site.BusinessId, site.SiteId, site.WaitingInvoices, site.UndecidedInvoices, site.Differences));
        Assert.Equal((pair.Till.Site.Time.Now, "1.4.0", 7L), (site.LastSyncAt!.Value, site.Computer!.ProgramVersion, site.Computer.ErrorCount));
        Assert.Equal([SiteWarnings.LowDiskSpace], site.Warnings);
        Assert.Equal((newcomer.Site, null, null, 0, false), (sites[1].SiteId, sites[1].Name, sites[1].LastSyncAt, sites[1].Warnings.Count, sites[1].NeedsHelp));

        pair.Till.Site.Time.Now += TimeSpan.FromHours(25);
        Assert.Contains(SiteWarnings.NotSynced, (await ReadAsync(pair))[0].Warnings);
        var said = await CloudNode.DescribeSitesAsync(TestCloud.Options(pair) with { Database = pair.Cloud.OwnerConnection }, Cancel);
        foreach (var part in new[]
        {
            "Sites: 2. Somebody has to look at: 1.", $"! {site.Name}", "version 1.4.0, last sync 25 hours ago, errors in 24 hours: 7", "waiting for a tax number: 2, to be decided by a manager: 1",
            "The disk is nearly full.", "Nothing arrived for more than 24 hours.", "backup.disk-full", "Never connected",
        })
        {
            Assert.Contains(part, said, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("2204", said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task After_a_replacement_the_new_computer_counts_and_differences_are_shown()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.Till.Site.NoteComputerAsync(new ComputerCondition("1.0.0", 5, pair.Till.Site.Time.Now, null, 3));
        await pair.SendAllAsync();
        pair.Till.Site.Time.Now += TimeSpan.FromDays(300);
        pair.Till.Site.MoveToNewComputer();
        await pair.Till.SendAsync(new ContinueSite(ContinueReason.Replaced, pair.Till.Site.Time.Now));
        await pair.Till.Site.NoteComputerAsync(new ComputerCondition("1.1.0", 9_000_000_000, null, null, 0));
        await pair.SendAllAsync();
        var figures = (await pair.Outbox.ReadFiguresAsync(Cancel))!;
        await pair.Inbox.CompareAsync(pair.Sender, figures with { Figures = [.. figures.Figures.Skip(1)] }, Cancel);

        var site = Assert.Single(await ReadAsync(pair));
        Assert.Equal(("1.1.0", 0L, true, 1), (site.Computer!.ProgramVersion, site.Computer.ErrorCount, site.NeedsHelp, site.Differences));
        Assert.Empty(site.Warnings);
    }

    [Fact]
    public async Task Only_the_owner_of_the_database_can_list_sites_and_does_not_have_to_be_a_superuser()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();

        // The program itself sees one business at a time.
        Assert.Empty(await new SiteList(pair.CloudDatabase).ReadAsync(Cancel));

        // On rented servers, the owner of the tables is a usual user.
        var owner = await server.CreateRentedAsync();
        await PostgresDatabase.PrepareAsync(owner, pair.Till.Site.Modules.Structures, Cancel);
        await using var cloud = new PostgresDatabase(owner, Guid.NewGuid(), pair.Till.Site.Time, new SystemIdSource(pair.Till.Site.Time));
        var inbox = new CloudInbox(cloud, pair.Till.Site.Modules.Structures, pair.Till.Site.Time);
        var (one, two) = (Guid.NewGuid(), Guid.NewGuid());
        foreach (var business in new[] { one, two }) await inbox.AllowAsync(business, business, new SecretText(new string('n', 64)), Cancel);
        Assert.Equal(new[] { one, two }.Order(), (await new SiteList(cloud).ReadAsync(Cancel)).Select(s => s.BusinessId).Order());
    }

    [Fact]
    public void Every_warning_has_words_for_support() => Assert.Equal(
        typeof(SiteWarnings).GetFields().Select(f => (string)f.GetRawConstantValue()!).Order(), SiteWords.Warnings.Keys.Order());

    private static async Task<IReadOnlyList<SiteOverview>> ReadAsync(SyncPair pair)
    {
        await using var database = new PostgresDatabase(pair.Cloud.OwnerConnection, Guid.NewGuid(), pair.Till.Site.Time, new SystemIdSource(pair.Till.Site.Time));
        return await new SiteList(database).ReadAsync(Cancel);
    }

    private static async Task<Guid> SellAsync(SyncPair pair)
    {
        var sale = pair.Till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await pair.Till.SendAsync(new CompleteSale(sale));
        return sale.SaleId;
    }
}
