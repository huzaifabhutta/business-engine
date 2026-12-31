using App.Site.Tests;
using Engine.Contracts.Cash;
using Engine.Contracts.Customers;
using Engine.Contracts.Sales;
using Engine.Contracts.Settings;
using Engine.Runtime.Settings;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>Customers, and what they owe.</summary>
[Trait("Speed", "Slow")]
public sealed class CustomerScreenTests(Browser browser)
{
    [Fact]
    public async Task A_bill_goes_to_an_account_and_a_payment_lowers_the_balance_is_in_the_drawer_and_has_a_slip()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var bilal = await AddAsync(node.Node, "Bilal Ahmed", "0300 1112223", 5_000);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await PayScreenTests.OrderAsync(counter, "4", "Chicken Karahi", "Full");
        await counter.PressExactlyAsync("Pay");
        await ChargeAsync();
        await counter.PictureAsync("customer-1-charge");
        await Readable.CheckBothAsync(counter, "charge to account");

        // Another language draws the page again, so it begins again.
        await ChargeAsync();
        await counter.PressExactlyAsync("Charge Rs 2,000 to account");
        await Assertions.Expect(counter.Page.Locator(".receipt")).ToContainTextAsync("Bilal Ahmed");
        Assert.Equal(2_000, await BalanceAsync(node, bilal));

        await counter.PressExactlyAsync("Done");
        await counter.GoToAsync("Customers");
        await counter.FillAsync("Name or phone number", "0300 111");
        await counter.PressAsync("Bilal Ahmed");
        await counter.SeesAsync("LHR-2-000001");
        await counter.PictureAsync("customer-2-account");
        await Readable.CheckBothAsync(counter, "customer account");
        await counter.PressExactlyAsync("Record payment");
        var sheet = counter.Page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(sheet.GetByLabel("Amount")).ToHaveValueAsync("2000");
        await sheet.GetByLabel("Amount").FillAsync("1,500");
        await Assertions.Expect(sheet).ToContainTextAsync("Rs 500");
        await counter.PictureAsync("customer-3-payment");
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Record payment" }).ClickAsync();
        var slip = counter.Page.Locator(".receipt");
        foreach (var text in new[] { "Bilal Ahmed", "Rs 1,500", "Rs 500", "Payment received" }) await Assertions.Expect(slip).ToContainTextAsync(text);
        await Assertions.Expect(slip).Not.ToContainTextAsync("DUPLICATE");
        await counter.PictureAsync("customer-4-slip");
        await counter.PressExactlyAsync("Done");
        await Assertions.Expect(counter.Page.Locator(".figures")).ToContainTextAsync("Rs 500");

        await counter.GoToAsync("Cash drawer");
        await counter.SeesAsync("Customer account payment");
        await counter.PictureAsync("customer-5-drawer");
        Assert.Equal(500, await BalanceAsync(node, bilal));
        Assert.Equal(1_500, (await node.Node.Counter.AskAsync(new ReadOpenDay())).Moves.Single(m => m.IsAccountPayment).Amount);

        async Task ChargeAsync()
        {
            await counter.PressExactlyAsync("Charge to account");
            await counter.FillAsync("Name or phone number", "bil");
            await counter.PressAsync("Bilal Ahmed");
            await counter.SeesAsync("Available credit");
            await counter.FillAsync("Paid now in cash", "88");
        }
    }

    [Fact]
    public async Task A_customer_without_a_limit_or_above_it_cannot_be_charged()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await AddAsync(node.Node, "Bilal", null, 1_000);
        await AddAsync(node.Node, "Nadia", null, null);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await PayScreenTests.OrderAsync(counter, "4", "Chicken Karahi", "Full");
        await counter.PressExactlyAsync("Pay");
        await counter.PressExactlyAsync("Charge to account");
        await counter.FillAsync("Name or phone number", "bilal");
        await counter.PressAsync("Bilal");
        await counter.SeesAsync("This amount exceeds the credit limit.");
        var charge = counter.Page.GetByRole(AriaRole.Button, new() { Name = "Charge Rs" });
        await Assertions.Expect(charge).ToBeDisabledAsync();
        await counter.FillAsync("Paid now in cash", "1,100");
        await Assertions.Expect(charge).ToBeEnabledAsync();
        await counter.PressExactlyAsync("Change customer");
        await counter.FillAsync("Name or phone number", "nadia");
        await counter.PressAsync("Nadia");
        await counter.SeesAsync("This customer has no credit limit.");
        await Assertions.Expect(charge).ToBeDisabledAsync();
    }

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(390, 844)]
    public async Task A_manager_finds_who_owes_and_decides_how_much_they_may(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = node.Node.Counter;
        for (var i = 1; i <= 60; i++) await AddAsync(node.Node, $"Guest {i:00}", $"0321 55500{i:00}", i == 7 ? 9_000 : null);
        var debtor = (await counter.AskAsync(new FindContacts("Guest 07"))).Single().ContactId;
        var line = new SaleLine(Guid.NewGuid(), node.Node.Tea.ItemId, null, null, node.Node.Tea.Name, 10, node.Node.Tea.Price.Amount, 0, node.Node.Tea.TaxCategory);
        var total = (await counter.AskAsync(new PriceSale([line], 0))).Cash.Total;
        await node.Node.SendInsideAsync(new CompleteSale(new SaleDraft(Guid.NewGuid(), null, [line], 0, [new Payment(PaymentMethod.CustomerCredit, total, null)]) { ContactId = debtor }));

        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin, width, height);
        await manager.GoToAsync("Dashboard");
        await manager.GoToAsync("Customers");
        var rows = manager.Page.Locator(".customers tbody tr");
        await Assertions.Expect(rows).ToHaveCountAsync(50);
        await manager.PressExactlyAsync("Show more");
        await Assertions.Expect(rows).ToHaveCountAsync(60);
        await manager.PressExactlyAsync("With balance due");
        await Assertions.Expect(rows).ToHaveCountAsync(1);
        await Assertions.Expect(rows).ToContainTextAsync("Guest 07");
        await manager.PressExactlyAsync("Everyone");
        await Assertions.Expect(rows).ToHaveCountAsync(60);
        await manager.PictureAsync($"customers-{width}");
        await Readable.CheckBothAsync(manager, "customers");
        Assert.True(await manager.Page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"));

        await manager.FillAsync("Name or phone number", "guest 12");
        await Assertions.Expect(rows).ToHaveCountAsync(1);
        await manager.PressExactlyAsync("Guest 12");
        await manager.PressExactlyAsync("Edit");
        await manager.FillAsync("Credit limit", "3,000");
        await manager.PictureAsync($"customer-limit-{width}");
        await manager.PressExactlyAsync("Save");
        await Assertions.Expect(manager.Page.Locator(".figures")).ToContainTextAsync("Rs 3,000");
        await manager.PictureAsync($"customer-account-{width}");

        // The money belongs to a drawer, and this device has none.
        await Assertions.Expect(manager.Page.GetByRole(AriaRole.Button, new() { Name = "Record payment" })).ToHaveCountAsync(0);
        await manager.SeesAsync("Payments are taken at the counter.");
    }

    [Fact]
    public async Task Without_credit_the_customers_stay_and_nobody_is_offered_an_account()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.Node.Counter.SendAsync(new SwitchPart(EngineParts.Credit, false));
        await AddAsync(node.Node, "Bilal", null, null);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await PayScreenTests.OrderAsync(counter, "4", "Chicken Karahi", "Full");
        await counter.PressExactlyAsync("Pay");
        await counter.SeesAsync("Split payment");
        await DoesNotSeeAsync(counter, "Charge to account");
        await DoesNotSeeAsync(counter, "Customers");
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        await manager.GoToAsync("Dashboard");
        await manager.GoToAsync("Customers");
        await manager.SeesAsync("Bilal");
        await DoesNotSeeAsync(manager, "Balance due");
    }

    private static Task DoesNotSeeAsync(Tablet tablet, string words) => Assertions.Expect(tablet.Page.GetByText(words)).ToHaveCountAsync(0);

    private static async Task<decimal> BalanceAsync(RestaurantNode node, Guid contactId) => (await node.Node.Counter.AskAsync(new ReadCustomer(contactId, null))).Customer.Balance;

    private static async Task<Guid> AddAsync(TestNode node, string name, string? phone, decimal? limit)
    {
        var contactId = Guid.NewGuid();
        await node.SendInsideAsync(new SaveContact(contactId, name, phone));
        if (limit is not null) await node.SendInsideAsync(new SetCreditLimit(contactId, limit));
        return contactId;
    }
}
