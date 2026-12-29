using Engine.Runtime.Items.Presentation;
using Microsoft.Playwright;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class PictureScreenTests(Browser browser)
{
    [Fact]
    public async Task An_owner_gives_a_dish_words_and_a_picture_that_is_made_small_and_takes_them_away_again()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.GoToAsync("Menu");
        await owner.PressAsync("Mint Margarita");
        await owner.FillAsync("A few words", "Fresh mint and lime");
        await owner.Page.GetByLabel("Choose a picture").First.SetInputFilesAsync(new FilePayload { Name = "photo.png", MimeType = "image/png", Buffer = await DrawAsync(owner) });
        await Assertions.Expect(owner.Page.Locator(".picture-place canvas")).ToBeVisibleAsync();
        await owner.PictureAsync("picture-1-chosen");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Saved");

        await owner.PressAsync("Mint Margarita");
        var shown = owner.Page.Locator(".picture-place img");
        await Assertions.Expect(shown).ToHaveJSPropertyAsync("naturalWidth", 640);
        await Assertions.Expect(shown).ToHaveJSPropertyAsync("naturalHeight", 480);
        await Assertions.Expect(owner.Page.GetByLabel("A few words")).ToHaveValueAsync("Fresh mint and lime");
        var address = await shown.GetAttributeAsync("src");
        using var http = new HttpClient { BaseAddress = node.Node.Node.Address };
        using var answer = await http.GetAsync(address, TestContext.Current.CancellationToken);
        Assert.Equal("image/jpeg", answer.Content.Headers.ContentType!.MediaType);
        Assert.InRange((await answer.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).Length, 1_000, ChangePictureHandler.LargestPicture);
        Assert.Contains("immutable", answer.Headers.CacheControl!.ToString(), StringComparison.Ordinal);

        // A file that only pretends to be a picture changes nothing.
        await owner.Page.GetByLabel("Choose a picture").First.SetInputFilesAsync(new FilePayload { Name = "photo.jpg", MimeType = "image/jpeg", Buffer = "no picture"u8.ToArray() });
        await owner.SeesAsync("This picture cannot be read.");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Saved");
        await owner.PressAsync("Mint Margarita");
        await Assertions.Expect(shown).ToHaveAttributeAsync("src", address!);

        await owner.PressAsync("Remove the picture");
        await owner.FillAsync("A few words", string.Empty);
        await owner.PressExactlyAsync("Save");
        await Assertions.Expect(owner.Page.Locator("dialog")).ToHaveCountAsync(0);
        await owner.PressAsync("Mint Margarita");
        await Assertions.Expect(owner.Page.GetByLabel("A few words")).ToBeEnabledAsync();
        await Assertions.Expect(owner.Page.GetByLabel("A few words")).ToHaveValueAsync(string.Empty);
        await Assertions.Expect(shown).ToHaveCountAsync(0);
        using var gone = await http.GetAsync(address, TestContext.Current.CancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, gone.StatusCode);
    }

    /// <summary>A large and restless photo, which does not get small by itself.</summary>
    private static async Task<byte[]> DrawAsync(Tablet owner) => Convert.FromBase64String(await owner.Page.EvaluateAsync<string>(
        """
        () => {
          const canvas = document.createElement("canvas");
          [canvas.width, canvas.height] = [1600, 900];
          const paper = canvas.getContext("2d");
          const points = paper.createImageData(1600, 900);
          for (let i = 0; i < points.data.length; i++) points.data[i] = i % 4 === 3 ? 255 : Math.random() * 256;
          paper.putImageData(points, 0, 0);
          return canvas.toDataURL("image/png").split(",")[1];
        }
        """));
}
