using System.Net.Http.Json;
using System.Text.Json;

namespace App.Site.Tests;

public sealed class NetworkAddressTests
{
    [Theory]
    [InlineData("http://127.0.0.1:5080", true, "http://127.0.0.1:5080")]
    [InlineData("http://localhost:5080", true, "http://localhost:5080")]
    [InlineData("http://0.0.0.0:5080", false, "http://127.0.0.1:5080")]
    [InlineData("http://*:5081", false, "http://127.0.0.1:5081")]
    [InlineData("http://192.168.1.9:5080", false, "http://127.0.0.1:5080")]
    public void The_main_computer_listens_without_encryption_only_for_itself(string chosen, bool isOnlyForIt, string own)
    {
        var options = new SiteNodeOptions("folder") { Address = chosen };
        Assert.Equal((isOnlyForIt, own), (options.IsOnlyForThisComputer, options.OwnAddress));
        Assert.True(options.MayShare("192.168.1.9"));
        Assert.Equal(!chosen.Contains("192", StringComparison.Ordinal), options.MayShare("10.0.0.4"));
    }

    [Fact]
    public async Task The_pages_learn_whether_other_devices_can_connect()
    {
        await using var node = await TestNode.OpenAsync();
        using var http = new HttpClient { BaseAddress = node.Node.Address };
        var start = await http.GetFromJsonAsync<JsonElement>("/screens/start.json", TestContext.Current.CancellationToken);
        Assert.Equal(JsonValueKind.Null, start.GetProperty("networkAddress").ValueKind);
    }

    [Fact]
    public async Task A_second_start_on_the_same_address_says_what_to_do()
    {
        await using var node = await TestNode.StartAsync();
        var folder = Directory.CreateTempSubdirectory("engine-second");
        try
        {
            var options = new SiteNodeOptions(folder.FullName) { Address = node.Node.Address.ToString() };
            var problem = await Assert.ThrowsAsync<IOException>(() => SiteNode.StartAsync(options, TestContext.Current.CancellationToken));
            Assert.Contains("Another program already uses", problem.Message, StringComparison.Ordinal);
            Assert.Contains("--address", problem.Message, StringComparison.Ordinal);

            // The database is closed again. An open one has more files beside it, and Windows would not let anyone move it.
            Assert.Equal(["site.db"], folder.EnumerateFiles("site.db*").Select(f => f.Name));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
