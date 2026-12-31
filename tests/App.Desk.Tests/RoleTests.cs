using App.Desk.Parts;
using App.Site.Tests;
using Engine.Contracts.Security;

namespace App.Desk.Tests;

/// <summary>The app offers what a person may do, whatever their role is called.</summary>
public sealed class RoleTests
{
    [Fact]
    public async Task A_waiter_takes_orders_at_the_counter_and_has_neither_the_drawer_nor_the_receipts()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await AddAsync(node, "Adeel", StaffRole.Assistant);
        await using var cashier = await Cashier.SignInAsync(node, "Adeel", station: "2");
        var pages = await cashier.LookAsync(d => d.Navigation.Where(a => a.IsPage).Select(a => a.Label).ToArray());
        Assert.Equal(["Tables", "Takeaway and phone"], pages);
        await cashier.OpenTableAsync("4");
        await cashier.AddAsync("roghni");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("* Order saved");
    }

    [Fact]
    public async Task Whoever_only_cooks_has_no_page_here_and_finds_the_way_to_the_kitchen()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await AddAsync(node, "Nasir", StaffRole.Preparer);
        await using var cashier = await Cashier.SignInAsync(node, "Nasir", station: "2");
        Assert.Empty(await cashier.LookAsync(d => d.Navigation.Where(a => a.IsPage).ToArray()));
    }

    [Fact]
    public async Task A_page_comes_and_goes_with_the_permission_while_somebody_works()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        var sana = node.Staff[StaffRole.Operator];
        await node.Counter.SendAsync(new ChangePermissions(sana, ["orders.take", "sales.sell", "reports.view"]));
        await SeesPagesAsync(cashier, "Tables", "Takeaway and phone", "Receipts", "Cash drawer", "Customers", "Reports");
        await node.Counter.SendAsync(new ChangePermissions(sana, ["orders.take"]));
        await SeesPagesAsync(cashier, "Tables", "Takeaway and phone");
    }

    private static async Task SeesPagesAsync(Cashier cashier, params string[] expected)
    {
        string[] pages = [];
        for (var i = 0; i < 100; i++)
        {
            pages = await cashier.LookAsync(d => d.Navigation.Where(a => a.IsPage).Select(a => a.Label).ToArray());
            if (pages.SequenceEqual(expected)) return;
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.Equal(expected, pages);
    }

    private static async Task AddAsync(TestNode node, string name, StaffRole role)
    {
        var person = Guid.NewGuid();
        await node.Counter.SendAsync(new SaveStaffMember(person, name, role));
        await node.Counter.SendAsync(new SetPin(person, new SecretText(Cashier.StaffPin)));
    }
}
