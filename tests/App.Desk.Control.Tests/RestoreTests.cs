using System.Globalization;
using App.Desk.Parts;
using App.Desk.Start;
using App.Desk.Tests;
using App.Shipped;
using App.Site;
using App.Site.Tests;
using Engine.Contracts.Sales;
using Engine.Storage;
using Engine.Storage.Backups;
using Engine.Storage.Tests;
using Modules.Restaurant;

namespace App.Desk.Control.Tests;

/// <summary>Somebody at the main computer brings records back, without any command that has to be typed.</summary>
public sealed class RestoreTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("restore-");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public async Task An_owner_goes_back_to_a_backup_and_sees_before_what_gets_lost()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await SellAsync(node);
        var newest = await SiteWork.BackUpAsync(node);
        for (var i = 1; i < 4; i++) File.Copy(newest, Path.Combine(Path.GetDirectoryName(newest)!, $"backup-2026010{i}T230000Z.engine"));
        for (var i = 0; i < 2; i++) await SellAsync(node);
        await using var manager = await OpenBackupPageAsync(node);
        await manager.SeesAsync("If records are lost");
        await manager.ChooseAsync("Restore records");
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("== Which records should come back? ==");
        Assert.Equal(3, (await manager.RowsAsync("Backups on this computer")).Length);

        // Nothing is sent online here, so nobody is asked to wait for a licence key.
        await manager.DoesNotSeeAsync("It has the newest records.");
        await manager.ClickActionAsync("Show all 4");
        Assert.Equal(4, (await manager.RowsAsync("Backups on this computer")).Length);
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("== Restore the records up to ");
        await manager.SeesAsync("Invoices from after that, not in this backup 2");
        await manager.SeesAsync("The present records are kept in a folder for support.");
        await manager.PressInVainAsync(DeskKey.Enter);

        // A manager alone cannot do it.
        await manager.TypeAsync(Cashier.StaffPin);
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("! This is not the PIN of an owner.");
        Assert.Equal(3, await CountAsync(node));
        await manager.TypeAsync(Cashier.OwnerPin);
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("The records are restored. Sign in again.");
        await manager.SignInAsync("Hamza", Cashier.StaffPin);
        Assert.Equal(1, await CountAsync(node));
        Assert.Single(Directory.GetDirectories(node.Folder, "before-*"));
    }

    [Fact]
    public async Task Whoever_changes_their_mind_leaves_everything_as_it_was()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await SellAsync(node);
        await SiteWork.BackUpAsync(node);
        await using var manager = await OpenBackupPageAsync(node);
        await manager.ClickAsync("Backup", "Restore records", "Restore");
        await manager.SeesAsync("== Which records should come back? ==");
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("It has all invoices of this computer.");
        await manager.PressAsync(DeskKey.Escape);
        await manager.SeesAsync("== Which records should come back? ==");

        // The dialog for a file was closed without one.
        await manager.PressAsync(DeskKey.F4);
        Assert.Null(await manager.LookAsync(d => d.Dialog));
        await manager.PressAsync(DeskKey.Escape);
        await manager.SeesAsync("== Backup ==");
        Assert.Equal(1, await CountAsync(node));
    }

    [Fact]
    public async Task The_recovery_key_is_shown_to_whoever_knows_the_PIN_of_an_owner()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await SiteWork.BackUpAsync(node);
        var key = SiteWork.Key.Text.Reveal();
        await using var manager = await OpenBackupPageAsync(node);
        await manager.ClickAsync("Backup", "Recovery key", "Show");
        await manager.TypeAsync(Cashier.StaffPin);
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("! This is not the PIN of an owner.");
        Assert.DoesNotContain(key, await manager.ReadAsync(), StringComparison.Ordinal);
        await manager.TypeAsync(Cashier.OwnerPin);
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync(key);
        await manager.PressAsync(DeskKey.Enter);
        await manager.DoesNotSeeAsync(key);
    }

    [Fact]
    public async Task Damaged_records_are_replaced_by_a_backup_from_the_page_that_says_so()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await SellAsync(node);
        await SiteWork.BackUpAsync(node);
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await node.RestartAsync(() => DamagedFile.MakeAsync(Path.Combine(node.Folder, "site.db")), new RestaurantModule());
        await cashier.SeesAsync("Selling has stopped.");
        Assert.DoesNotContain("--restore", await cashier.ReadAsync(), StringComparison.Ordinal);
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== The records are damaged ==");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Invoices from after that are not in it.");
        await cashier.TypeAsync(Cashier.OwnerPin);
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("The records are restored. Sign in again.");

        // The backup knows this computer only if it was approved before. This one becomes the first counter.
        await cashier.SignInAsync("Sana", Cashier.StaffPin);
        Assert.Equal(1, await CountAsync(node));
    }

    [Fact]
    public async Task A_new_computer_takes_a_backup_from_a_file_with_the_key_on_the_paper()
    {
        await using var old = await Cashier.OpenRestaurantAsync();
        await SellAsync(old);
        var file = Path.Combine(_folder.FullName, "from the drive.engine");
        File.Copy(await SiteWork.BackUpAsync(old), file);

        await using var node = await TestNode.StartAsync([.. ShippedModules.All]);
        await using var owner = await Cashier.StartAsync(node.Node.Address, change: o => o with { ChooseFile = () => file });
        await owner.SeesAsync("Business profile, step 1 of 4");
        await owner.PressAsync(DeskKey.F3);
        await owner.SeesAsync("There is no backup on this computer.");
        await owner.PressAsync(DeskKey.F4);
        await owner.SeesAsync("This backup was made on another computer. Enter its recovery key.");
        await owner.TypeAsync(RecoveryKey.Create(new SystemSecretSource()).Text.Reveal());
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("! This recovery key does not open the backup.");
        await owner.ReplaceAsync(SiteWork.Key.Text.Reveal().ToLowerInvariant());
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("== Restore the records up to ");
        await owner.DoesNotSeeAsync("The present records are kept");
        await owner.TypeAsync(Cashier.OwnerPin);
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("The records are restored. Sign in again.");
        await owner.SignInAsync("Ayesha", Cashier.OwnerPin);
        Assert.Equal("1", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents"));
    }

    [Theory]
    [InlineData("not a backup", "! This file is not a backup.")]
    [InlineData(null, "! The file could not be read.")]
    public async Task A_file_that_is_no_backup_is_explained(string? content, string words)
    {
        var file = Path.Combine(_folder.FullName, "other.engine");
        if (content is not null) await File.WriteAllTextAsync(file, content, Cancel);
        await using var node = await TestNode.StartAsync([.. ShippedModules.All]);
        await using var owner = await Cashier.StartAsync(node.Node.Address, change: o => o with { ChooseFile = () => file });
        await owner.SeesAsync("Business profile, step 1 of 4");
        await owner.PressAsync(DeskKey.F3);
        await owner.SeesAsync("There is no backup on this computer.");
        await owner.PressAsync(DeskKey.F4);
        await owner.SeesAsync(words);
        Assert.Null(await owner.LookAsync(d => d.Dialog));
        await owner.PressAsync(DeskKey.Escape);
        await owner.SeesAsync("Business profile, step 1 of 4");
    }

    [Fact]
    public async Task A_backup_is_restored_only_once_when_the_answer_gets_lost()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await SellAsync(node);
        await SiteWork.BackUpAsync(node);
        var line = new BadLine { Only = "/screens/backups/restore" };
        await using var manager = await OpenBackupPageAsync(node, line);
        await manager.ClickAsync("Backup", "Restore records", "Restore");
        await manager.SeesAsync("== Which records should come back? ==");
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("== Restore the records up to ");
        line.Lost = 1;
        await manager.TypeAsync(Cashier.OwnerPin);
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("Select your account");
        Assert.Equal(1, line.Count("/screens/backups/restore"));
        Assert.Single(Directory.GetDirectories(node.Folder, "before-*"));
    }

    private static async Task SellAsync(TestNode node) => await node.Counter.SendAsync(new CompleteSale(new SaleDraft(
        Guid.NewGuid(), null, [new SaleLine(Guid.NewGuid(), node.Tea.ItemId, null, null, node.Tea.Name, 1, node.Tea.Price.Amount, 0, node.Tea.TaxCategory)], 0, [new Payment(PaymentMethod.Cash, 116, null)])));

    private static async Task<int> CountAsync(TestNode node) => int.Parse((await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents"))!, CultureInfo.InvariantCulture);

    /// <summary>A manager at the main computer, in the control panel.</summary>
    private async Task<Cashier> OpenBackupPageAsync(TestNode node, BadLine? line = null)
    {
        var site = new OwnSite(new SiteNodeOptions(_folder.FullName) { Address = node.Node.Address.ToString() }, new FakeService());
        var manager = await Cashier.SignInAsync(node, "Hamza", line: line, change: options => options with { Prepare = site.StartAsync, Control = site, HoldsSite = () => site.IsInside });
        await manager.PressAsync(DeskKey.F10);
        await manager.SeesAsync("== Control panel ==");
        await manager.PressAsync(DeskKey.ControlB);
        await manager.SeesAsync("== Backup ==");
        await manager.SeesAsync("Recovery key");
        return manager;
    }
}
