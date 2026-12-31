using Microsoft.Playwright;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class DiscountScreenTests(Browser browser)
{
    [Fact]
    public async Task A_discount_changes_both_totals_and_a_large_one_needs_the_pin_of_a_manager()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await PayScreenTests.OrderAsync(counter, "4", "Chicken Karahi", "Full");
        await counter.PressExactlyAsync("Pay");
        await counter.PressExactlyAsync("Discount");
        await counter.FillAsync("Percent or amount", "101");
        await counter.PressExactlyAsync("Apply discount");
        await counter.SeesAsync("Enter a discount that is greater than zero");
        await counter.FillAsync("Percent or amount", "10");
        await counter.PictureAsync("discount-1-enter");
        await counter.PressExactlyAsync("Apply discount");
        await Assertions.Expect(PayScreenTests.Totals(counter)).ToHaveTextAsync(["CashRs 1,879.20including Rs 259.20 tax", "Card or digitalRs 1,749.60including Rs 129.60 tax"]);
        await Assertions.Expect(counter.Page.Locator(".pay-discount")).ToContainTextAsync("Discount 10%\u2212Rs 180");
        await Assertions.Expect(counter.Page.Locator(".message")).ToHaveCountAsync(0);
        await Readable.CheckBothAsync(counter, "a discount");
        await counter.PictureAsync("discount-2-totals");
        await counter.PressExactlyAsync("Remove discount");
        await Assertions.Expect(PayScreenTests.Totals(counter).First).ToContainTextAsync("Rs 2,088");

        await counter.PressExactlyAsync("Discount");
        await counter.FillAsync("Percent or amount", "500");
        await counter.ChooseAsync("Rupees");
        await counter.PressExactlyAsync("Apply discount");
        await counter.SeesAsync("Discount above the limit");
        await counter.FillAsync("Reason", "Regular guest");
        await counter.FillAsync("PIN", RestaurantNode.StaffPin);
        await counter.PictureAsync("discount-3-approval");
        await counter.PressExactlyAsync("Approve discount");
        await Assertions.Expect(counter.Page.Locator(".pay-discount")).ToContainTextAsync("\u2212Rs 500");

        // It is still there after a look at the order.
        await counter.PressExactlyAsync("Back");
        await counter.PressExactlyAsync("Pay");
        await Assertions.Expect(PayScreenTests.Totals(counter).Last).ToContainTextAsync("Rs 1,404");
        await PayScreenTests.Totals(counter).Last.ClickAsync();
        await counter.PictureAsync("discount-4-card");
        await counter.PressAsync("Charge Rs 1,404");
        await Assertions.Expect(PayScreenTests.Receipt(counter)).ToContainTextAsync("Discount");
        await counter.PictureAsync("discount-5-receipt");

        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.Page.GotoAsync(new Uri(node.Node.Node.Address, "/office#/reports/Exceptions").ToString());
        await Assertions.Expect(owner.Page.GetByRole(AriaRole.Columnheader, new() { Name = "Approved by" })).ToBeVisibleAsync();
        await Assertions.Expect(owner.Page.Locator("tbody tr:not(.group)").First).ToContainTextAsync("Hamza");
        await owner.PictureAsync("discount-6-report");
    }
}
