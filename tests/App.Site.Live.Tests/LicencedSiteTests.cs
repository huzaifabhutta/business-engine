using App.Site.Tests;
using App.Site.Tests.Secrets;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Core.Licences;
using Engine.Runtime.Licences;

namespace App.Site.Live.Tests;

/// <summary>The program that customers get asks for a licence before it sells for real.</summary>
public sealed class LicencedSiteTests : IDisposable
{
    private readonly LicenceKey _service = LicenceKey.Create();
    private readonly ComputerProtection _computer = new();

    public void Dispose() => _service.Dispose();

    [Fact]
    public async Task Testing_needs_no_licence_and_going_live_does_and_the_licence_comes_along()
    {
        await using var node = await OpenAsync();
        await LiveSite.ConfirmRatesAsync(node);
        await LiveSite.SellAsync(node);
        await LiveSite.CloseAsync(node);

        // Closing began the next day, and its rates must be confirmed too.
        await LiveSite.ConfirmRatesAsync(node);
        var live = new GoLive(new Dictionary<string, string>(), IsConnected: false);
        Assert.Equal("licence.missing", (await node.Counter.RefusalAsync(live)).Code);

        await RenewAsync(node, _computer);
        await LiveSite.GoLiveAsync(node, live);
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        await LiveSite.SellAsync(node);
        Assert.Equal("1", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM site_licence"));
    }

    [Fact]
    public async Task The_whole_folder_copied_to_another_computer_sells_nothing_there_and_the_first_one_goes_on()
    {
        await using var node = await OpenAsync();
        await LiveSite.ConfirmRatesAsync(node);
        await RenewAsync(node, _computer);
        await LiveSite.GoLiveAsync(node, new GoLive(new Dictionary<string, string>(), IsConnected: false));
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        await LiveSite.SellAsync(node);

        // Everything is the same there, except that Windows cannot read what another Windows encrypted.
        var own = node.Change;
        var key = await File.ReadAllTextAsync(Path.Combine(node.Folder, "computer-key"), TestContext.Current.CancellationToken);
        node.Change = options => own(options) with { Protection = new ComputerProtection() };
        await node.RestartAsync();
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        Assert.Equal("licence.other-computer", (await node.Counter.RefusalAsync(LiveSite.Tea(node))).Code);

        // The first one still has its own files.
        await File.WriteAllTextAsync(Path.Combine(node.Folder, "computer-key"), key, TestContext.Current.CancellationToken);
        node.Change = own;
        await node.RestartAsync();
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        await LiveSite.SellAsync(node);
    }

    private Task<TestNode> OpenAsync() => TestNode.OpenAsync(null, options => options with { LicenceKeys = [_service.PublicKey], Protection = _computer });

    private async Task RenewAsync(TestNode node, ComputerProtection computer)
    {
        using var folder = DataFolder.LookInto(node.Folder, computer);
        using var key = folder.ReadComputerKey();
        var now = DateTimeOffset.UtcNow;
        Assert.True(await node.SendInsideAsync(new ReceiveLicence(_service.Sign(new Licence(node.Business, node.Site, key.PublicKey, 1, now, now.AddDays(35))))));
    }
}
