using App.Desk.Parts;
using App.Site.Tests;
using Engine.Contracts.Approvals;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Approvals;
using Engine.Runtime.Requests;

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
    public async Task An_owner_somewhere_else_allows_a_large_discount_and_the_cashier_goes_on()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await PayTests.OpenBillAsync(node, "karahi chicken");

        // Without a connection, only somebody here can be asked.
        await AskForAsync(cashier, "25");
        await cashier.DoesNotSeeAsync("Ask the owner");
        await cashier.PressAsync(DeskKey.Escape);
        await node.DamageAsync(
            $"INSERT INTO sync_state (business_id, site_id, confirmed_number, last_success_at, difference_count) SELECT business_id, site_id, 0, '{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss}.0000000Z', 0 FROM site_settings LIMIT 1");
        await AskForAsync(cashier, "25");
        await cashier.TypeAsync("Waited too long");
        await cashier.SeesAsync("F6 Ask the owner");
        await cashier.PressAsync(DeskKey.F6);
        await cashier.SeesAsync("Sent to the owner. The request ends at");

        // The first answer is a no, and the cashier asks once more.
        await AnswerAsync(node, OwnerQuestionState.Declined);
        await cashier.SeesAsync("Ayesha declined the request.");
        await cashier.PressAsync(DeskKey.F6);
        await cashier.SeesAsync("F6 Withdraw request");
        await AnswerAsync(node, OwnerQuestionState.Approved);
        await cashier.SeesAsync("Discount 25% \u2212Rs 450");
        await cashier.SeesAsync("Approved by Ayesha.");
        await cashier.PressAsync(DeskKey.F5, DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        var report = await node.Counter.AskAsync(new RunReport("Exceptions", [node.Site], new DateOnly(2020, 1, 1), new DateOnly(2099, 1, 1)));
        Assert.Equal(["Sana|Discount|450.00|Ayesha"], report.Rows.Select(r => $"{r[0]}|{r[1]}|{r[3]}|{r[4]}"));
    }

    [Fact]
    public async Task Whoever_closes_the_question_to_the_owner_does_not_wait_any_more()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await node.DamageAsync(
            $"INSERT INTO sync_state (business_id, site_id, confirmed_number, last_success_at, difference_count) SELECT business_id, site_id, 0, '{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss}.0000000Z', 0 FROM site_settings LIMIT 1");
        await using var cashier = await PayTests.OpenBillAsync(node, "karahi chicken");
        await AskForAsync(cashier, "25");
        await cashier.TypeAsync("Waited too long");
        await cashier.PressAsync(DeskKey.F6);
        await cashier.SeesAsync("Sent to the owner.");
        var question = await WaitingAsync(node);
        await cashier.PressAsync(DeskKey.Escape);
        var until = DateTime.UtcNow.AddSeconds(8);
        while ((await node.Counter.AskAsync(new ReadOwnerQuestion(question))).State != OwnerQuestionState.Ended)
        {
            Assert.True(DateTime.UtcNow < until, "The question still waits.");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    private static async Task AskForAsync(Cashier cashier, string percent)
    {
        await cashier.PressAsync(DeskKey.ControlD);
        await cashier.TypeAsync(percent);
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Discount above the limit ==");
    }

    /// <summary>What comes from the cloud after an owner answered on the phone.</summary>
    private static async Task AnswerAsync(TestNode node, OwnerQuestionState state) => await node.SendInsideAsync(
        new ReceiveRequests([]) { OwnerAnswers = [new OwnerAnswer(await WaitingAsync(node), state, node.Staff[StaffRole.Owner], "Ayesha")] });

    private static async Task<Guid> WaitingAsync(TestNode node) =>
        Guid.Parse((await node.ReadTextAsync("SELECT question_id FROM owner_questions WHERE is_waiting = 1"))!);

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
