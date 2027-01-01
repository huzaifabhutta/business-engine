using System.Text.Json;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>Letters look the same on every tablet, because the fonts come with the program.</summary>
[Trait("Speed", "Slow")]
public sealed class FontTests(Browser browser)
{
    [Fact]
    public async Task English_digits_and_urdu_are_drawn_with_the_fonts_of_the_program()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        Assert.StartsWith("Archivo", await DrawnWithAsync(tablet, ".table-name"), StringComparison.Ordinal);
        await tablet.PressExactlyAsync("اردو");
        await Assertions.Expect(tablet.Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        Assert.StartsWith("Archivo", await DrawnWithAsync(tablet, ".table-name"), StringComparison.Ordinal);
        Assert.StartsWith("Noto Nastaliq Urdu", await DrawnWithAsync(tablet, "header nav a span"), StringComparison.Ordinal);
    }

    // Chrome itself says which fonts it used. A font of the device would not count as one of the page.
    private static async Task<string> DrawnWithAsync(Tablet tablet, string selector)
    {
        await tablet.Page.EvaluateAsync("() => document.fonts.ready.then(() => null)");
        var chrome = await tablet.Page.Context.NewCDPSessionAsync(tablet.Page);
        await chrome.SendAsync("DOM.enable");
        await chrome.SendAsync("CSS.enable");
        var fonts = await AskAsync();
        var font = Assert.Single(fonts.EnumerateArray());
        Assert.True(font.GetProperty("isCustomFont").GetBoolean(), font.GetRawText());
        return font.GetProperty("familyName").GetString()!;

        // The page may draw itself again between finding a part of it and asking about that part.
        async Task<JsonElement> AskAsync()
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    var root = (await chrome.SendAsync("DOM.getDocument"))!.Value.GetProperty("root").GetProperty("nodeId").GetInt32();
                    var node = (await chrome.SendAsync("DOM.querySelector", new() { ["nodeId"] = root, ["selector"] = selector }))!.Value.GetProperty("nodeId").GetInt32();
                    var used = (await chrome.SendAsync("CSS.getPlatformFontsForNode", new() { ["nodeId"] = node }))!.Value.GetProperty("fonts");

                    // Without any font, no letter of it is drawn at this moment.
                    if (used.GetArrayLength() > 0 || attempt == 5) return used;
                }
                catch (PlaywrightException problem) when (attempt < 5 && problem.Message.Contains("Could not find node", StringComparison.Ordinal))
                {
                    // It is asked again.
                }

                await Task.Delay(100);
            }
        }
    }
}
