using App.Desk.Parts;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;

namespace App.Desk.Tests;

public sealed class DiscountTests
{
    [Fact]
    public async Task A_discount_changes_both_totals_before_the_guest_decides()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await PayTests.OpenBillAsync(node, "karahi chicken");
        await cashier.PressAsync(DeskKey.ControlD);
        await cashier.TypeAsync("10");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Discount 10% \u2212Rs 180");
        await cashier.SeesAsync("Cash · including Rs 259.20 tax · Rs 1,879.20");
        await cashier.SeesAsync("Card or digital · including Rs 129.60 tax · Rs 1,749.60");

        // It is still there after a look at another page.
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("== Table 4 ==");
        await cashier.PressAsync(DeskKey.F6);
        await cashier.SeesAsync("Discount 10% \u2212Rs 180");
        await cashier.PressAsync(DeskKey.ControlD);
        await cashier.SeesAsync("Cash · including Rs 288 tax · Rs 2,088");

        // In rupees, and not more than the bill.
        await cashier.PressAsync(DeskKey.ControlD);
        await cashier.TypeAsync("1801");
        await cashier.GoToAsync("Discount");
        await cashier.PressAsync(DeskKey.Right, DeskKey.Enter);
        await cashier.SeesAsync("! Enter a discount that is greater than zero");
        await cashier.ReplaceAsync("100");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Discount \u2212Rs 100");
        await cashier.PressAsync(DeskKey.F5, DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        Assert.Equal([new(PaymentMethod.Cash, 1_972, null)], Assert.Single(await node.Counter.AskAsync(new ListSales(null))).Payments);
    }

    [Fact]
    public async Task A_manager_approves_a_large_discount_with_their_pin_and_the_cashier_goes_on()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await PayTests.OpenBillAsync(node, "karahi chicken");
        await cashier.PressAsync(DeskKey.ControlD);
        await cashier.TypeAsync("100");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Discount above the limit ==");
        await cashier.TypeAsync("Staff meal");
        await cashier.GoToAsync("PIN");
        await cashier.TypeAsync(Cashier.StaffPin);
        await cashier.SeesAsync("Enter Approve discount");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Discount 100% \u2212Rs 1,800");

        // Nothing is left to pay.
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("Enter Charge Rs 0");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        var sale = Assert.Single(await node.Counter.AskAsync(new ListSales(null)));
        Assert.Empty(sale.Payments);
        var report = await node.Counter.AskAsync(new RunReport("Exceptions", [node.Site], new DateOnly(2020, 1, 1), new DateOnly(2099, 1, 1)));
        Assert.Equal(["Sana|Discount|1800.00|Hamza"], report.Rows.Select(r => $"{r[0]}|{r[1]}|{r[3]}|{r[4]}"));
    }

    [Fact]
    public async Task A_discount_that_was_approved_for_a_smaller_order_has_to_be_entered_again()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await PayTests.OpenBillAsync(node, "karahi chicken");
        await cashier.PressAsync(DeskKey.ControlD);
        await cashier.TypeAsync("20");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.TypeAsync("Late");
        await cashier.GoToAsync("PIN");
        await cashier.TypeAsync(Cashier.StaffPin);
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Discount 20% \u2212Rs 360");

        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("== Table 4 ==");
        await cashier.AddAsync("naan");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("* Order s");
        await cashier.PressAsync(DeskKey.F6);
        await cashier.SeesAsync("! The order was changed. Enter the discount again.");
        await cashier.DoesNotSeeAsync("Discount 20%");
    }
}
