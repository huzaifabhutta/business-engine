using System.Net;
using System.Text.Json;
using App.Shipped;
using Engine.Contracts.Devices;
using Engine.Storage.Tests;
using Modules.Clothing.Sample;

namespace App.Site.Tests;

/// <summary>What a tablet can learn before someone signs in on it.</summary>
public sealed class SiteInfoTests
{
    [Fact]
    public async Task An_approved_device_learns_who_can_sign_in_and_which_words_to_show()
    {
        await using var node = await TestNode.OpenAsync(new ClothingModule());
        var tablet = await node.AddTabletAsync();
        tablet.Code = null;

        using var answer = await tablet.SendAsync(HttpMethod.Get, "/v1/site");
        var text = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var site = JsonDocument.Parse(text).RootElement.GetProperty("result");

        Assert.Equal(("Sample Business", "Main site", "en"), (Text(site, "businessName"), Text(site, "siteName"), Text(site, "language")));
        Assert.Equal(["Ayesha Owner", "Hamza Manager", "Sana Operator"], site.GetProperty("staff").EnumerateArray().Select(s => $"{Text(s, "name")} {Text(s, "role")}"));
        Assert.Equal("Article", Text(site.GetProperty("labels"), "Item"));
        Assert.Equal(["clothing"], site.GetProperty("modules").EnumerateArray().Select(m => m.GetString()));
        Assert.DoesNotContain("pin", text, StringComparison.OrdinalIgnoreCase);
        Assert.False(site.GetProperty("isStation").GetBoolean());
    }

    [Theory]
    [InlineData("ur", "آئٹم", "کیشیئر")]
    [InlineData("en", "Item", "Cashier")]
    [InlineData("xx", "Item", "Cashier")]
    public async Task Each_person_reads_the_words_of_the_trade_in_the_language_they_chose(string language, string dish, string cashier)
    {
        await using var node = await TestNode.OpenAsync([.. ShippedModules.All]);
        using var answer = await node.Counter.SendAsync(HttpMethod.Get, $"/v1/site?language={language}");
        var site = JsonDocument.Parse(await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement.GetProperty("result");
        Assert.True(site.GetProperty("isStation").GetBoolean());
        Assert.Equal((dish, cashier), (Text(site.GetProperty("labels"), "Item"), Text(site.GetProperty("labels"), "Operator")));
        Assert.Equal(Sample.Settings(node.Staff).TaxRules.Select(r => r.Category).Distinct(), site.GetProperty("taxCategories").EnumerateArray().Select(c => c.GetString()));
    }

    [Fact]
    public async Task A_device_that_is_not_approved_learns_nothing()
    {
        await using var node = await TestNode.OpenAsync();
        var stranger = node.AddScreen();
        Assert.Equal((HttpStatusCode.Unauthorized, "device.not-recognised"), await AskAsync(stranger));

        await stranger.SendAsync(new RequestDevice("New", stranger.Key));
        Assert.Equal("device.not-approved", (await AskAsync(stranger)).Code);

        await node.Counter.SendAsync(new ApproveDevice(stranger.Device, null));
        using var answer = await stranger.SendAsync(HttpMethod.Get, "/v1/site");
        Assert.True(answer.IsSuccessStatusCode);
        await node.Counter.SendAsync(new BlockDevice(stranger.Device, "Lost"));
        Assert.Equal("device.blocked", (await AskAsync(stranger)).Code);
    }

    private static async Task<(HttpStatusCode Status, string Code)> AskAsync(Screen screen)
    {
        using var answer = await screen.SendAsync(HttpMethod.Get, "/v1/site");
        return await Screen.RefusalAsync(answer);
    }

    private static string Text(JsonElement parent, string name) => parent.GetProperty(name).GetString()!;
}
