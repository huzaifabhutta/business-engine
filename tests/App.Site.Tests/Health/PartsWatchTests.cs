using System.Net;
using System.Net.Http.Json;
using App.Site.Health;
using App.Site.Printing;
using App.Site.Sharing;
using App.Site.Tests.Taxes;
using Engine.Contracts.Health;
using Engine.Core.Health;
using Engine.Core.Licences;
using Engine.Runtime.Licences;

namespace App.Site.Tests.Health;

/// <summary>What the main computer says about its seven parts.</summary>
public sealed class PartsWatchTests
{
    [Fact]
    public async Task A_new_site_tells_what_works_and_what_nobody_has_switched_on()
    {
        await using var node = await TestNode.OpenAsync();
        var parts = await ReadAsync(node);
        Assert.Equal(Enum.GetValues<SitePart>(), parts.Select(p => p.Part));
        Assert.Equal(["running", "off", "none", "not-connected", "off", "tonight", "not-used"], parts.Select(p => p.Code));
        Assert.Equal([PartLevel.Good, PartLevel.Off, PartLevel.Off, PartLevel.Off, PartLevel.Off, PartLevel.Good, PartLevel.Off], parts.Select(p => p.Level));
        Assert.True(parts[0].At <= DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Without_a_network_and_with_a_printer_that_is_off_both_are_named()
    {
        await using var node = await TestNode.OpenAsync(null, options => options with { ReadNetworks = () => [] });
        await node.Counter.SendAsync(new ShareOverNetwork(true));
        await node.Counter.SendAsync(new SavePrinters([new("Till", "127.0.0.1:1", "80mm")], [], []));
        await node.Counter.SendAsync(new PrintTestPage("Till"));
        var parts = await WaitAsync(node, p => p[2].Level == PartLevel.Problem);
        Assert.Equal(new PartState(SitePart.Sharing, PartLevel.Problem, "no-network"), parts[1]);
        Assert.Equal(new PartState(SitePart.Printers, PartLevel.Problem, "Off") { Name = "Till", Count = 1 }, parts[2]);
    }

    [Fact]
    public async Task The_program_of_the_tax_authority_is_asked_and_gets_no_invoice()
    {
        await using var authority = await PunjabSimulator.StartAsync();
        await using var node = await TestNode.OpenAsync(authority.Address);
        Assert.Equal(new PartState(SitePart.Tax, PartLevel.Good, "test") { Name = "PRA" }, (await ReadAsync(node))[3]);
        authority.IsWorking = false;
        Assert.Equal(new PartState(SitePart.Tax, PartLevel.Warning, "service-off") { Name = "PRA" }, (await ReadAsync(node))[3]);
        Assert.Empty(authority.Received);

        await TaxSendingTests.SellAsync(node);
        Assert.Equal(new PartState(SitePart.Tax, PartLevel.Problem, "service-off-waiting") { Name = "PRA", Count = 1 }, (await ReadAsync(node))[3]);
        authority.IsWorking = true;
        await WaitAsync(node, p => p[3].Code == "test");
        Assert.Single(authority.Received);
    }

    [Fact]
    public async Task After_three_days_without_internet_and_without_a_night_switched_on_both_are_said()
    {
        await using var node = await TestNode.OpenAsync();
        await File.WriteAllTextAsync(Path.Combine(node.Folder, "cloud-key"), new string('c', 40), TestContext.Current.CancellationToken);
        node.Change = options => options with { Cloud = new Uri("https://127.0.0.1:1") };
        await node.RestartAsync();
        Assert.Equal(["testing", "tonight"], (await ReadAsync(node))[4..6].Select(p => p.Code));

        // An owner goes live. The log of the database may still be open, so the program is stopped meanwhile.
        await node.RestartAsync(() => node.DamageAsync("INSERT INTO site_settings (business_id, site_id, version, settings_json, applied_at) "
            + "SELECT business_id, site_id, version + 1, REPLACE(settings_json, '\"Test\"', '\"Live\"'), applied_at FROM site_settings"));
        Assert.Equal(["beginning", "tonight"], (await ReadAsync(node))[4..6].Select(p => p.Code));

        node.Change = options => options with { Cloud = new Uri("https://127.0.0.1:1"), Time = new LaterClock() };
        await node.RestartAsync();
        Assert.Equal([(PartLevel.Warning, "never"), (PartLevel.Warning, "none")], (await ReadAsync(node))[4..6].Select(p => (p.Level, p.Code)));
    }

    [Fact]
    public async Task The_licence_is_shown_with_its_end_and_with_the_reason_when_it_is_not_renewed()
    {
        using var service = LicenceKey.Create();
        await using var node = await TestNode.OpenAsync(null, options => options with { LicenceKeys = [service.PublicKey] });
        await File.WriteAllTextAsync(Path.Combine(node.Folder, "cloud-key"), new string('c', 40), TestContext.Current.CancellationToken);
        var own = node.Change;
        node.Change = options => own(options) with { Cloud = new Uri("https://127.0.0.1:1") };
        await node.RestartAsync();
        var parts = await WaitAsync(node, p => p[6].Name is not null);
        Assert.Equal(new PartState(SitePart.Licence, PartLevel.Off, "testing") { Name = "cloud.unreachable" }, parts[6]);

        await node.RestartAsync(() => node.DamageAsync("INSERT INTO site_settings (business_id, site_id, version, settings_json, applied_at) "
            + "SELECT business_id, site_id, version + 1, REPLACE(settings_json, '\"Test\"', '\"Live\"'), applied_at FROM site_settings"));
        Assert.Equal((PartLevel.Problem, "missing"), await LookAsync());
        Assert.Equal([SiteWarnings.LicenceMissing], (await node.Counter.AskAsync(new ReadHealth())).Warnings);

        // A licence of today, and the end comes nearer.
        using var folder = DataFolder.LookInto(node.Folder, null);
        var (begin, number) = (DateTimeOffset.UtcNow, 0);
        foreach (var (days, level, code, warnings) in new[]
        {
            (20, PartLevel.Good, "valid", Array.Empty<string>()), (6, PartLevel.Warning, "ending", [SiteWarnings.LicenceEnding]), (-1, PartLevel.Problem, "ended", [SiteWarnings.LicenceEnded]),
        })
        {
            var licence = new Licence(node.Business, node.Site, folder.FindComputerKey([service.PublicKey])!, ++number, begin.AddDays(-30), begin.AddDays(days));
            await node.SendInsideAsync(new ReceiveLicence(service.Sign(licence)));
            Assert.Equal((level, code), await LookAsync());
            var health = await node.Counter.AskAsync(new ReadHealth());
            Assert.Equal(warnings, health.Warnings);
            Assert.Equal(licence.ValidUntil, health.LicensedUntil);
        }

        async Task<(PartLevel, string)> LookAsync() => (await ReadAsync(node))[6] is var part ? (part.Level, part.Code) : default;
    }

    [Fact]
    public async Task Nobody_reads_it_from_another_device_or_through_another_name()
    {
        await using var node = await TestNode.OpenAsync(null, options => options with { ReadNetworks = () => ["[::1]"] });
        await node.Counter.SendAsync(new ShareOverNetwork(true));
        for (var i = 0; node.Node.AddressForOthers is null && i < 400; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
        using var tablet = await Screen.ConnectAsync(node.Node.AddressForOthers!, node.Business, node.Site);
        using var answer = await tablet.Http.GetAsync(PartsWatch.Address, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);

        using var http = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(node.Node.Address, PartsWatch.Address)) { Headers = { Host = "evil.example" } };
        using var other = await http.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
    }

    private static async Task<PartState[]> ReadAsync(TestNode node)
    {
        using var http = new HttpClient { BaseAddress = node.Node.Address };
        return (await http.GetFromJsonAsync<PartState[]>(PartsWatch.Address, TestContext.Current.CancellationToken))!;
    }

    private static async Task<IReadOnlyList<PartState>> WaitAsync(TestNode node, Func<IReadOnlyList<PartState>, bool> isRight)
    {
        var parts = await ReadAsync(node);
        for (var i = 0; !isRight(parts) && i < 200; i++)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
            parts = await ReadAsync(node);
        }

        Assert.True(isRight(parts), string.Join('\n', parts));
        return parts;
    }

    private sealed class LaterClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow().AddDays(3);
    }
}
