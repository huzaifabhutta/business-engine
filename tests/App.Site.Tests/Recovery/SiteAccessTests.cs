using System.Diagnostics;
using App.Site.Recovery;
using Engine.Contracts.Security;

namespace App.Site.Tests.Recovery;

public sealed class SiteAccessTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_program_prints_a_pin_and_a_link_that_let_the_owner_sell_again()
    {
        await using var node = await TestNode.OpenAsync();
        await node.Node.DisposeAsync();
        using var program = Process.Start(new ProcessStartInfo(
            DotnetProgram.Path, [Path.Combine(AppContext.BaseDirectory, "App.Site.dll"), "--renew-access", "1", "--data", node.Folder, "--address", "http://127.0.0.1:5987"])
        { RedirectStandardOutput = true, RedirectStandardError = true })!;
        var said = await program.StandardOutput.ReadToEndAsync(Cancel);
        await program.WaitForExitAsync(Cancel);
        Assert.Equal((0, string.Empty), (program.ExitCode, await program.StandardError.ReadToEndAsync(Cancel)));
        var pin = said.Split(" is ")[1].Split('.')[0];
        var link = said.TrimEnd().Split('\n')[^1];
        Assert.StartsWith("http://127.0.0.1:5987/#/connect/", link, StringComparison.Ordinal);

        await node.RestartOnNewAddressAsync();
        using var counter = new Screen(node.Node.Address, node.Business, node.Site) { Device = Guid.Parse(link.Split('/')[^2]), Key = new SecretText(link.Split('/')[^1]) };
        await counter.SignInAsync(node.Staff[StaffRole.Owner], new SecretText(pin));
        Assert.Equal("LHR-1-000001", (await counter.SendAsync(ApiAnswerTests.Sell(node, 1))).InvoiceNumber);
    }

    [Fact]
    public async Task Nothing_changes_without_records_a_site_or_that_counter()
    {
        await using var node = await TestNode.OpenAsync();
        await Assert.ThrowsAsync<IOException>(() => SiteAccess.RunAsync(node.Options(), "1", Cancel));
        await node.Node.DisposeAsync();
        Assert.Contains("no such counter", (await Assert.ThrowsAsync<IOException>(() => SiteAccess.RunAsync(node.Options(), "7", Cancel))).Message, StringComparison.Ordinal);

        await using var fresh = await TestNode.StartAsync();
        await fresh.Node.DisposeAsync();
        Assert.Contains("No site", (await Assert.ThrowsAsync<IOException>(() => SiteAccess.RunAsync(fresh.Options(), "1", Cancel))).Message, StringComparison.Ordinal);
        File.Delete(Path.Combine(fresh.Folder, "site.db"));
        Assert.Contains("no records", (await Assert.ThrowsAsync<IOException>(() => SiteAccess.RunAsync(fresh.Options(), "1", Cancel))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_replacement_needs_to_know_where_the_cloud_is()
    {
        Assert.Null(SiteNodeOptions.Read(["--replace"]));
        Assert.True(SiteNodeOptions.Read(["--replace", "--cloud", "https://cloud.example"])!.IsReplacement);
    }

    [Fact]
    public void The_person_at_the_new_computer_hears_what_to_do()
    {
        var said = RecoveryWords.Describe(new ReplacedSite(DateTimeOffset.UtcNow, new NewAccess("1", "Ayesha", new SecretText("73164208"), new SecretText("http://127.0.0.1:5080/#/connect/a/b"))));
        Assert.Contains("The new PIN of Ayesha is 73164208.", said, StringComparison.Ordinal);
        Assert.Contains("Do not switch the old one on for selling", said, StringComparison.Ordinal);
        Assert.EndsWith("/#/connect/a/b", said, StringComparison.Ordinal);
    }
}
