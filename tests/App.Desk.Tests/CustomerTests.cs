using App.Desk.Parts;
using App.Desk.Payments;
using App.Printing.Tests.Printers;
using App.Site.Printing;
using App.Site.Tests;
using Engine.Contracts.Cash;
using Engine.Contracts.Customers;
using Engine.Contracts.Devices;
using Engine.Contracts.Sales;
using Engine.Contracts.Settings;
using Engine.Runtime.Settings;

namespace App.Desk.Tests;

public sealed class CustomerTests
{
    [Fact]
    public async Task A_bill_goes_to_the_account_of_a_customer_and_part_of_it_can_be_cash()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        var bilal = await AddAsync(node, "Bilal", 5_000);
        await using var cashier = await PayTests.OpenBillAsync(node, "karahi chicken");
        await cashier.PressAsync(DeskKey.ControlU);
        await cashier.TypeAsync("bil");
        await cashier.SeesAsync("Bilal · 0300 1112223");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Available credit Rs 5,000");
        await cashier.SeesAsync("Enter Charge Rs 2,088 to account");
        await cashier.TypeAsync("88");
        await cashier.SeesAsync("Enter Charge Rs 2,000 to account");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        Assert.Equal([new(PaymentMethod.Cash, 88, null), new(PaymentMethod.CustomerCredit, 2_000, null)], Assert.Single(await PayTests.SalesAsync(node)).Payments);
        Assert.Equal(2_000, (await node.Counter.AskAsync(new ReadCustomer(bilal, null))).Customer.Balance);
    }

    [Fact]
    public async Task Nobody_owes_more_than_their_limit_and_without_one_nothing_at_all()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await AddAsync(node, "Bilal", 1_000);
        await AddAsync(node, "Nadia", null);
        await using var cashier = await PayTests.OpenBillAsync(node, "karahi chicken");
        await cashier.PressAsync(DeskKey.ControlU);
        await cashier.TypeAsync("bilal");
        await cashier.SeesAsync("Bilal · 0300 1112223");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("This amount exceeds the credit limit.");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.GoToAsync("Change customer");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.ReplaceAsync("nadia");
        await cashier.SeesAsync("Nadia · 0300 1112223");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("This customer has no credit limit.");
        await cashier.PressInVainAsync(DeskKey.Enter);
        Assert.Empty(await PayTests.SalesAsync(node));
    }

    [Fact]
    public async Task A_payment_lowers_the_balance_is_in_the_drawer_and_comes_out_of_the_printer()
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await Cashier.OpenRestaurantAsync();
        var bilal = await AddAsync(node, "Bilal", 5_000);
        await using var cashier = await PayTests.OpenBillAsync(node, "karahi chicken");
        var device = (await node.Counter.AskAsync(new ListDevices())).Single(d => d.Name == "Counter PC").DeviceId;
        await node.Counter.SendAsync(new SavePrinters([new("Till", $"127.0.0.1:{printer.Port}", "80mm")], [], [new StationLink(device, "Till", true)]));
        await cashier.PressAsync(DeskKey.ControlU);
        await cashier.TypeAsync("bilal");
        await cashier.SeesAsync("Bilal · 0300 1112223");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Enter Charge Rs 2,088 to account");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Receipt sent to printer Till.");
        await ReceiptTests.UntilAsync(() => printer.Paper.Pieces.Count == 1);
        var pulses = printer.Paper.DrawerPulses;

        await cashier.PressAsync(DeskKey.Enter, DeskKey.ControlK);
        await cashier.TypeAsync("0300 111");
        await cashier.SeesAsync("Bilal · 0300 1112223");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Balance due Rs 2,088");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.ReplaceAsync("1500");
        await cashier.SeesAsync("Balance after payment Rs 588");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Payment slip ==");
        await cashier.SeesAsync("Slip sent to printer Till.");
        await ReceiptTests.UntilAsync(() => printer.Paper.Pieces.Count == 2 && printer.Paper.DrawerPulses > pulses);
        Assert.NotEmpty(await cashier.LookAsync(d => ((IPictureScreen)d.Screen).Picture));
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("DUPLICATE 2");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Balance due Rs 588");
        await cashier.SeesAsync("Payment · Cash");
        await cashier.PressAsync(DeskKey.F4);
        await cashier.SeesAsync("Customer account payment");
        Assert.Equal(588, (await node.Counter.AskAsync(new ReadCustomer(bilal, null))).Customer.Balance);
        var day = await node.Counter.AskAsync(new ReadOpenDay());
        Assert.Equal(1_500, day.Moves.Single(m => m.IsAccountPayment).Amount);
    }

    [Fact]
    public async Task Without_credit_there_are_no_accounts()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await node.Counter.SendAsync(new SwitchPart(EngineParts.Credit, false));
        await using var cashier = await PayTests.OpenBillAsync(node, "naan");
        await cashier.PressInVainAsync(DeskKey.ControlU);
        await cashier.PressInVainAsync(DeskKey.ControlK);
        await cashier.DoesNotSeeAsync("Customers");
    }

    private static async Task<Guid> AddAsync(TestNode node, string name, decimal? limit)
    {
        var contactId = Guid.NewGuid();
        await node.Counter.SendAsync(new SaveContact(contactId, name, "0300 1112223"));
        if (limit is not null) await node.Counter.SendAsync(new SetCreditLimit(contactId, limit));
        return contactId;
    }
}
