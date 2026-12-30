using App.Desk.Parts;
using Engine.Contracts.Security;

namespace App.Desk.Tests;

public sealed class SignInTests
{
    [Fact]
    public async Task People_sign_in_with_their_pin_and_a_wrong_one_is_told_until_it_is_locked()
    {
        await using var node = await Cashier.OpenNodeAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await cashier.PressAsync(DeskKey.F11);
        await cashier.SeesAsync("Select your account");
        Assert.Equal(string.Empty, await cashier.LookAsync(d => d.Heading));

        await cashier.ChooseAsync("Hamza");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Hamza ==");
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.ChooseAsync("Sana");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.TypeAsync("1234");
        Assert.Contains("[****]", await cashier.ReadAsync(), StringComparison.Ordinal);
        for (var i = 0; i < 5; i++)
        {
            await cashier.ReplaceAsync("11112222");
            await cashier.PressAsync(DeskKey.Enter);
            await cashier.SeesAsync("Incorrect PIN.");
            await cashier.SeesAsync("PIN: []");
        }

        await cashier.TypeAsync("11112222");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Too many incorrect PINs. Try again at ");
        Assert.DoesNotContain("1111", await cashier.ReadAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Whoever_types_a_pin_after_someone_signed_out_is_not_sent_back_by_a_slow_answer()
    {
        await using var node = await Cashier.OpenNodeAsync();
        using var line = new BadLine();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", line: line);
        await cashier.SeesAsync("F11 ");
        var answer = new TaskCompletionSource();
        line.After = path => path.EndsWith("/SignOut", StringComparison.Ordinal) ? answer.Task : Task.CompletedTask;
        await cashier.PressWithoutWaitingAsync(DeskKey.F11);

        // The site ends the connection for changes at once, which is long before its answer arrives.
        await Task.Delay(500, TestContext.Current.CancellationToken);
        var isFree = (await cashier.ReadAsync()).Contains("Select your account", StringComparison.Ordinal);
        if (!isFree) answer.SetResult();
        await cashier.ChooseAsync("Ayesha");
        await cashier.PressWithoutWaitingAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Ayesha ==");
        await cashier.TypeAsync("1234");
        answer.TrySetResult();
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Contains("[****]", await cashier.ReadAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_language_changes_everywhere_and_is_kept()
    {
        await using var node = await Cashier.OpenNodeAsync();
        var store = new MemoryStore();
        await using (var cashier = await Cashier.StartAsync(node.Node.Address, store))
        {
            await cashier.SeesAsync("Connect this device");
            await cashier.PressAsync(DeskKey.F12);
            await cashier.SeesAsync("اس ڈیوائس کو جوڑیں");
            Assert.True(await cashier.LookAsync(d => d.IsRightToLeft));
        }

        await using var again = await Cashier.StartAsync(node.Node.Address, store);
        await again.SeesAsync("اس ڈیوائس کو جوڑیں");
        await again.PressForNewScreenAsync(DeskKey.F12);
        await again.SeesAsync("Connect this device");
        await again.TypeAsync("PC");
        await again.PressAsync(DeskKey.Enter);
        await again.SeesAsync("Waiting");
        await Cashier.ApproveAsync(node);
        await again.SignInAsync("Sana", Cashier.StaffPin);
        await again.PressAsync(DeskKey.F12);
        await again.SeesAsync("F11 سائن آؤٹ");
        Assert.Equal("Sample Business · Sana", await again.LookAsync(d => d.Heading));
    }

    [Fact]
    public async Task Everything_else_opens_in_the_browser_and_a_warning_says_what_to_do()
    {
        await using var node = await Cashier.OpenNodeAsync();
        await using var printer = new App.Printing.Tests.Printers.SimulatedPrinter { PaperLeft = 0 };
        await node.Counter.SendAsync(new App.Site.Printing.SavePrinters([new("Till", $"127.0.0.1:{printer.Port}", "80mm")], [], []));
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await cashier.PressAsync(DeskKey.F9);
        Assert.Equal([new Uri(node.Node.Address, "/office")], cashier.Pages);
        await node.Counter.SendAsync(new App.Site.Printing.PrintTestPage("Till"));
        await cashier.SeesAsync("⚠ Till: out of paper Insert a new roll.");
        printer.PaperLeft = int.MaxValue;
        await cashier.DoesNotSeeAsync("⚠");
    }

    [Fact]
    public async Task Someone_who_was_just_added_finds_their_name_and_someone_who_was_removed_is_gone()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await node.Counter.SendAsync(new RemoveStaffMember(node.Staff[StaffRole.Operator]));
        await cashier.SeesAsync("Select your account");
        await cashier.DoesNotSeeAsync("Sana");

        var danish = Guid.NewGuid();
        await node.Counter.SendAsync(new SaveStaffMember(danish, "Danish", StaffRole.Operator));
        await node.Counter.SendAsync(new SetPin(danish, new SecretText("5512")));
        await cashier.SeesAsync("Danish");
        await cashier.SignInAsync("Danish", "5512");
    }
}
