using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Settings;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;
using Engine.Sync;

namespace App.Cloud.Tests;

/// <summary>What most tests with a site and an online service need.</summary>
internal static class TestCloud
{
    /// <summary>An online service on the database of the pair.</summary>
    internal static CloudNodeOptions Options(SyncPair pair) => new(pair.Cloud.AppConnection) { Address = "http://127.0.0.1:0", Time = pair.Till.Site.Time, SecretKey = new SecretText(new string('A', 64)), PasswordRounds = 10 };

    /// <summary>One sale at the site.</summary>
    internal static Task SellAsync(SyncPair pair) => pair.Till.SendAsync(new CompleteSale(pair.Till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));

    /// <summary>What sends the records of the site.</summary>
    internal static SyncSender Sender(SyncPair pair, CloudConnection connection) =>
        new(
        pair.Outbox, connection, (download, _) => pair.Till.SendAsync(new ReceiveSettings(download)), NoChange, Task.Delay, () => 50, (_, problem) => throw problem);

    /// <summary>For tests where only time makes it send.</summary>
    internal static Task NoChange() => new TaskCompletionSource().Task;

    /// <summary>For businesses that change their settings at the site.</summary>
    internal static Task NoSettings(SettingsDownload download, CancellationToken cancel) => throw new InvalidOperationException("The cloud must not send settings.");
}
