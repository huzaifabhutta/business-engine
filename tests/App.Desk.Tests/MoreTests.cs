using App.Desk.Parts;
using Engine.Contracts.Security;

namespace App.Desk.Tests;

/// <summary>The line at the bottom has what people need all day. Everything else is in the list under their name.</summary>
public sealed class MoreTests
{
    [Fact]
    public async Task The_line_at_the_bottom_has_two_pages_and_the_more_has_everything_else_with_its_key()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await node.Counter.SendAsync(new ChangePermissions(node.Staff[StaffRole.Operator], ["orders.take", "sales.sell", "reports.view"]));
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await cashier.SeesAsync("ControlR Reports");
        Assert.Equal(["Tables", "Orders"], await cashier.LookAsync(d => d.Navigation.Where(a => !a.IsUnderName).Select(a => a.Label).ToArray()));
        Assert.Equal("Sana", await cashier.LookAsync(d => d.More!.Label));
        await cashier.PressAsync(DeskKey.ControlM);
        Assert.Equal(
            [("Receipts", DeskKey.F3), ("Cash drawer", DeskKey.F4), ("Customers", DeskKey.ControlK), ("Reports", DeskKey.ControlR), ("Back Office", DeskKey.F9), ("اردو", DeskKey.F12), ("Sign out", DeskKey.F11)],
            await cashier.LookAsync(d => d.Dialog!.Parts.OfType<ListPart>().Single().Rows.Select(r => (r.Title, r.Key!.Value)).ToArray()));

        // The arrows and Enter work as in every list.
        await cashier.ChooseAsync("Cash drawer");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Cash drawer");
        Assert.Null(await cashier.LookAsync(d => d.Dialog));

        // The list says which of its pages is open.
        await cashier.PressAsync(DeskKey.ControlM);
        Assert.Equal(["F4 · Cash drawer"], await cashier.LookAsync(d => d.Dialog!.Parts.OfType<ListPart>().Single().Rows.Where(r => r.IsOn).Select(r => $"{r.Key} · {r.Title}").ToArray()));
    }

    [Fact]
    public async Task Every_key_works_with_and_without_the_more()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await cashier.PressAsync(DeskKey.F3);
        await cashier.SeesAsync("== Receipts ==");
        await cashier.PressAsync(DeskKey.ControlM, DeskKey.F4);
        await cashier.SeesAsync("== Cash drawer");
        await cashier.PressAsync(DeskKey.ControlM, DeskKey.F1);
        await cashier.SeesAsync("== Tables ==");
        foreach (var close in new[] { DeskKey.ControlM, DeskKey.Escape })
        {
            await cashier.PressAsync(DeskKey.ControlM);
            Assert.NotNull(await cashier.LookAsync(d => d.Dialog));
            await cashier.PressAsync(close);
            Assert.Null(await cashier.LookAsync(d => d.Dialog));
        }

        // In the other language, and to the next person.
        await cashier.PressAsync(DeskKey.ControlM, DeskKey.F12);
        await cashier.SeesAsync("== میزیں ==");
        await cashier.PressAsync(DeskKey.ControlM, DeskKey.F12);
        await cashier.PressAsync(DeskKey.ControlM, DeskKey.F11);
        await cashier.SeesAsync("Select your account");
        Assert.Null(await cashier.LookAsync(d => d.More));
        await cashier.PressInVainAsync(DeskKey.ControlM);
    }
}
