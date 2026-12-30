using App.Site.Tests;
using Engine.Contracts.Devices;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Items;
using Microsoft.Playwright;
using Modules.Clothing.Sample;

namespace App.Screens.Tests;

/// <summary>The shared way of selling, with a kind of business that brings no page of its own for it.</summary>
[Trait("Speed", "Slow")]
public sealed class SaleScreenTests(Browser browser)
{
    [Fact]
    public async Task An_item_with_size_and_colour_is_sold_with_cash_and_a_receipt()
    {
        await using var node = await OpenAsync();
        await using var counter = await AddCounterAsync(node);
        await Item(counter, "Kurta").ClickAsync();
        await counter.SeesAsync("Size and colour");
        await counter.ChooseAsync("M, Blue");
        await counter.PictureAsync("sale-1-choose");
        await counter.PressAsync("Add ·");
        await Item(counter, "Tea").ClickAsync();
        await Item(counter, "Tea").ClickAsync();
        await Assertions.Expect(counter.Lines).ToHaveCountAsync(2);
        await Assertions.Expect(counter.Page.Locator(".basket .total")).ToContainTextAsync("Rs 2,150");
        await Readable.CheckAsync(counter, "the shared sale");
        await counter.PictureAsync("sale-2-basket");

        await counter.PressExactlyAsync("Pay");
        await counter.Page.Locator(".pay-totals button").First.ClickAsync();
        await counter.PictureAsync("sale-3-pay");
        await counter.PressAsync("Charge Rs");
        await Assertions.Expect(counter.Page.Locator(".page-receipt")).ToContainTextAsync("Kurta, M, Blue");
        await counter.PictureAsync("sale-4-receipt");
        await counter.PressExactlyAsync("Done");
        await counter.SeesAsync("No items added.");
    }

    [Fact]
    public async Task A_scanned_code_adds_the_item_and_an_unknown_one_says_so()
    {
        await using var node = await OpenAsync();
        await using var counter = await AddCounterAsync(node);
        var search = counter.Page.GetByRole(AriaRole.Searchbox);
        await Assertions.Expect(Item(counter, "Tea")).ToBeVisibleAsync();
        await search.FillAsync(node.Tea.Code);
        await search.PressAsync("Enter");
        await Assertions.Expect(counter.Lines).ToHaveCountAsync(1);
        await Assertions.Expect(search).ToHaveValueAsync("");
        await search.FillAsync("999999");
        await search.PressAsync("Enter");
        await Assertions.Expect(counter.Page.Locator("#messages")).ToContainTextAsync("No results.");
        await Assertions.Expect(counter.Lines).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task A_basket_stays_after_the_page_was_loaded_again_and_follows_a_new_price_before_payment()
    {
        await using var node = await OpenAsync();
        await using var counter = await AddCounterAsync(node);
        await Item(counter, "Tea").ClickAsync();
        await counter.Page.ReloadAsync();
        await Assertions.Expect(counter.Lines).ToHaveCountAsync(1);

        // The price changes while the bill is being opened.
        await node.Counter.SendAsync(new SaveItem(node.Tea with { Price = new(120) }));
        await counter.PressExactlyAsync("Pay");
        await counter.SeesAsync("A price has changed. Check the new total.");
        await Assertions.Expect(counter.Page.Locator(".basket .total")).ToContainTextAsync("Rs 120");
    }

    [Fact]
    public async Task A_sale_whose_answer_got_lost_is_not_made_twice_and_the_receipt_shows_what_was_sold()
    {
        await using var node = await OpenAsync();
        await using var counter = await AddCounterAsync(node);
        await Item(counter, "Tea").ClickAsync();
        await counter.PressExactlyAsync("Pay");
        await counter.Page.Locator(".pay-totals button").First.ClickAsync();
        await counter.Page.RouteAsync("**/CompleteSale", async route =>
        {
            await route.FetchAsync();
            await route.AbortAsync();
        });
        await counter.PressAsync("Charge Rs 116");
        await counter.SeesAsync("No connection");
        await counter.Page.UnrouteAsync("**/CompleteSale");

        // Meanwhile, someone adds another one.
        await counter.Page.GetByRole(AriaRole.Button, new() { Name = "Back", Exact = true }).ClickAsync();
        await Item(counter, "Tea").ClickAsync();
        await counter.PressExactlyAsync("Pay");
        await counter.Page.Locator(".pay-totals button").First.ClickAsync();
        await counter.PressAsync("Charge Rs 232");
        await counter.SeesAsync("This order is already paid.");
        await Assertions.Expect(counter.Page.Locator(".receipt-total")).ToContainTextAsync("Rs 116");
        Assert.Single(await node.Counter.AskAsync(new ListSales(null)));
    }

    [Fact]
    public async Task The_sale_reads_well_in_urdu_and_fits_a_phone()
    {
        await using var node = await OpenAsync();
        await using var phone = await AddCounterAsync(node, 390, 844);
        await phone.PressAsync("اردو");
        await Item(phone, "Kurta").ClickAsync();
        await phone.SeesAsync("سائز اور رنگ");
        await phone.PictureAsync("sale-urdu-1-choose");
        await phone.PressAsync("شامل کریں ·");
        await phone.PressAsync("فروخت دیکھیں");
        await Assertions.Expect(phone.Lines).ToHaveCountAsync(1);
        await Readable.CheckAsync(phone, "the shared sale in Urdu");
        await phone.PictureAsync("sale-urdu-2-basket");
        await phone.PressExactlyAsync("ادائیگی");
        await Assertions.Expect(phone.Page.Locator(".pay-totals button")).ToHaveCountAsync(2);
        await phone.PictureAsync("sale-urdu-3-pay");
    }

    private static ILocator Item(Tablet tablet, string name) => tablet.Page.Locator(".sale-item", new() { HasText = name });

    private static async Task<TestNode> OpenAsync()
    {
        var node = await TestNode.OpenAsync(new ClothingModule());
        await node.Counter.SendAsync(new SetPin(node.Staff[StaffRole.Operator], new SecretText(RestaurantNode.StaffPin)));
        var kurta = node.Tea with { ItemId = Guid.NewGuid(), Code = "8901234567890", Name = "Kurta", Price = new(1_800) };
        await node.Counter.SendAsync(new SaveItem(kurta));
        await node.Counter.SendAsync(new SaveVariant(Guid.NewGuid(), kurta.ItemId, "M", "Blue", 1_950));
        await node.Counter.SendAsync(new SaveVariant(Guid.NewGuid(), kurta.ItemId, "L", "Red", 2_050));
        return node;
    }

    private async Task<Tablet> AddCounterAsync(TestNode node, int width = 1280, int height = 800)
    {
        var tablet = await browser.OpenAsync(node.Node.Address, width, height);
        await tablet.Page.GotoAsync("/");
        await tablet.FillAsync("Device name", "Shop counter");
        await tablet.PressAsync("Request approval");
        await tablet.SeesAsync("Waiting for approval");
        var device = (await node.Counter.AskAsync(new ListDevices())).Single(d => d.State == DeviceState.Waiting);
        await node.Counter.SendAsync(new ApproveDevice(device.DeviceId, "2"));
        await tablet.SeesAsync("Select your account");
        await tablet.SignInAsync("Sana", RestaurantNode.StaffPin);
        return tablet;
    }
}
