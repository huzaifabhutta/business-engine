using Engine.Contracts.Settings;
using Engine.Runtime.Receipts;
using Microsoft.Playwright;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class ReceiptLookScreenTests(Browser browser)
{
    private const string HasInk = "c => c.getContext('2d').getImageData(0, 0, c.width, c.height).data.some((v, i) => i % 4 < 3 && v < 128)";

    [Fact]
    public async Task An_owner_sees_the_receipt_before_saving_and_the_next_one_looks_like_that()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.OpenSetupAsync("Business profile");
        var paper = owner.Page.Locator(".paper");
        await Assertions.Expect(paper).ToHaveJSPropertyAsync("width", 576);
        var plain = await HeightAsync(paper);

        await owner.Page.GetByLabel("Closing line").FillAsync("Thank you for your visit.");
        await GrowsAsync(paper, plain);
        var withLine = await HeightAsync(paper);
        await owner.Page.GetByLabel("Select image").SetInputFilesAsync(new FilePayload { Name = "logo.png", MimeType = "image/png", Buffer = await DrawAsync(owner) });
        await GrowsAsync(paper, withLine);
        Assert.Null((await node.Node.Counter.AskAsync(new ReadReceiptDesign())).Logo);
        await owner.Page.Locator(".receipt-look").ScrollIntoViewIfNeededAsync();
        await owner.PictureAsync("receipt-look-preview");
        await owner.Page.SetViewportSizeAsync(390, 844);
        await owner.PictureAsync("receipt-look-preview-390");
        await owner.Page.SetViewportSizeAsync(1280, 800);

        await owner.Page.Locator(".receipt-look").GetByText("Save", new() { Exact = true }).ClickAsync();
        await owner.SeesAsync("Saved. The changes appear on new receipts.");
        var saved = await node.Node.Counter.AskAsync(new ReadReceiptDesign());
        Assert.Equal("Thank you for your visit.", saved.ClosingLine);
        Assert.InRange(Convert.FromBase64String(saved.Logo!).Length, 100, ReceiptDesignRules.LargestLogo);

        await Readable.CheckBothAsync(owner, "receipt look", "receipt-look");

        await CashScreenTests.PayInCashAsync(counter, "4", naan: 1);
        await counter.GoToAsync("Orders");
        await counter.PressAsync("LHR-2-000001");
        await counter.PressExactlyAsync("Reprint receipt");
        var receipt = PayScreenTests.Receipt(counter);
        await Assertions.Expect(receipt.Locator(".receipt-closing")).ToHaveTextAsync("Thank you for your visit.");
        Assert.True(await receipt.Locator("canvas").EvaluateAsync<bool>(HasInk));
        await counter.PictureAsync("receipt-look-given-out");
    }

    [Fact]
    public async Task A_file_that_is_no_picture_changes_nothing_and_a_logo_can_be_removed()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.OpenSetupAsync("Business profile");
        var file = owner.Page.GetByLabel("Select image");
        await file.SetInputFilesAsync(new FilePayload { Name = "logo.png", MimeType = "image/png", Buffer = "no picture"u8.ToArray() });
        await owner.SeesAsync("This image cannot be opened.");
        await Assertions.Expect(owner.Page.GetByText("Remove image")).ToHaveCountAsync(0);

        await file.SetInputFilesAsync(new FilePayload { Name = "logo.png", MimeType = "image/png", Buffer = await DrawAsync(owner) });
        await owner.PressAsync("Remove image");
        await owner.Page.Locator(".receipt-look").GetByText("Save", new() { Exact = true }).ClickAsync();
        await owner.SeesAsync("Saved. The changes appear on new receipts.");
        Assert.Null((await node.Node.Counter.AskAsync(new ReadReceiptDesign())).Logo);
    }

    private static Task<int> HeightAsync(ILocator paper) => paper.EvaluateAsync<int>("c => c.height");

    private static async Task GrowsAsync(ILocator paper, int before)
    {
        for (var i = 0; i < 200 && await HeightAsync(paper) <= before; i++) await Task.Delay(25, TestContext.Current.CancellationToken);
        Assert.True(await HeightAsync(paper) > before, "The preview is the same as before.");
    }

    /// <summary>A large logo in colours with fine noise, which does not get small by itself.</summary>
    private static async Task<byte[]> DrawAsync(Tablet owner) => Convert.FromBase64String(await owner.Page.EvaluateAsync<string>(
        """
        () => {
          const canvas = document.createElement("canvas");
          [canvas.width, canvas.height] = [1600, 800];
          const paper = canvas.getContext("2d");
          const dots = paper.createImageData(1600, 800);
          for (let i = 0; i < dots.data.length; i += 4) dots.data.set([Math.random() * 120, 20, Math.random() * 90, 255], i);
          paper.putImageData(dots, 0, 0);
          paper.fillStyle = "#fff";
          paper.font = "bold 420px sans-serif";
          paper.fillText("LKH", 260, 560);
          return canvas.toDataURL("image/png").split(",")[1];
        }
        """));
}
