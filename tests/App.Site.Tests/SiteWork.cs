using Engine.Contracts.Tax;
using Engine.Storage;
using Engine.Storage.Backups;

namespace App.Site.Tests;

/// <summary>What tests of several programs do with a site.</summary>
internal static class SiteWork
{
    /// <summary>What opens the backups that they make.</summary>
    public static readonly RecoveryKey Key = RecoveryKey.Create(new SystemSecretSource());

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>Waits until a sale has this result.</summary>
    public static async Task<TaxResult> WaitAsync(TestNode node, Guid sale, TaxStatus status, string? reason = null)
    {
        for (var i = 0; ; i++)
        {
            var result = await node.Counter.AskAsync(new ReadTaxResult(sale));
            if (result.Status == status && (reason is null || result.Message == reason)) return result;
            Assert.True(i < 500, $"It is still {result}.");
            await Task.Delay(20, Cancel);
        }
    }

    /// <summary>Makes a backup now, as the program does at night.</summary>
    public static async Task<string> BackUpAsync(TestNode node)
    {
        await File.WriteAllTextAsync(Path.Combine(node.Folder, "recovery-key"), Key.Text.Reveal(), Cancel);
        var maker = new BackupMaker(
            $"Data Source={Path.Combine(node.Folder, "site.db")}", Path.Combine(node.Folder, "test.copy"), new BackupFolder(Path.Combine(node.Folder, "backups")),
            Key, new SystemSecretSource(), _ => null);
        return (await maker.MakeAsync(DateTimeOffset.UtcNow, Cancel)).File;
    }
}
