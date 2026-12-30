using App.Desk.Parts;
using App.Site.Tests;
using Engine.Contracts.Devices;
using Engine.Storage.Tests;

namespace App.Desk.Tests;

public sealed class StartTests
{
    [Fact]
    public async Task A_new_computer_is_approved_by_a_manager_and_then_remembers_who_it_is()
    {
        await using var node = await Cashier.OpenNodeAsync();
        var store = new MemoryStore();
        await using (var cashier = await Cashier.StartAsync(node.Node.Address, store))
        {
            await cashier.SeesAsync("Connect this device");
            await cashier.PressInVainAsync(DeskKey.Enter);
            await cashier.TypeAsync(" Counter PC ");
            await cashier.PressAsync(DeskKey.Enter);
            await cashier.SeesAsync("A manager approves this device in the Back Office under Settings");
            var device = (await node.Counter.AskAsync(new ListDevices())).Single(d => d.State == DeviceState.Waiting);
            Assert.Equal("Counter PC", device.Name);
            await cashier.SeesAsync($"{device.DeviceId}"[^4..].ToUpperInvariant());

            await Cashier.ApproveAsync(node);
            await cashier.SignInAsync("Sana", Cashier.StaffPin);
            Assert.Equal("Sample Business · Sana", await cashier.LookAsync(d => d.Heading));
        }

        // It was switched off. The device is still known, and the person has to sign in again.
        await using var again = await Cashier.StartAsync(node.Node.Address, store);
        await again.SeesAsync("Select your account");
        Assert.Equal(2, (await node.Counter.AskAsync(new ListDevices())).Count);
    }

    [Fact]
    public async Task The_app_follows_the_site_when_it_is_empty_or_blocks_this_computer_or_goes_away()
    {
        await using var node = await TestNode.StartAsync();
        await using var early = await Cashier.StartAsync(new Uri("http://192.168.1.10:5080"), line: new BadLine { Target = node.Node.Address });
        await early.SeesAsync("This branch is not set up yet.");
        await early.SeesAsync("Complete the set-up on the main computer first.");

        await using var other = await Cashier.OpenNodeAsync();
        await using var cashier = await Cashier.SignInAsync(other, "Sana");
        await other.RestartAsync(async () => await cashier.SeesAsync("(no connection)"));
        await cashier.DoesNotSeeAsync("(no connection)");
        Assert.Equal("Sample Business · Sana", await cashier.LookAsync(d => d.Heading));

        var device = (await other.Counter.AskAsync(new ListDevices())).Single(d => d.Name == "Counter PC");
        await other.Counter.SendAsync(new BlockDevice(device.DeviceId, "Stolen"));
        await cashier.SeesAsync("This device is blocked.");
        Assert.Equal(string.Empty, await cashier.LookAsync(d => d.Heading));
    }

    [Fact]
    public async Task Nothing_listens_yet_and_later_it_does()
    {
        await using var node = await Cashier.OpenNodeAsync();
        var address = node.Node.Address;
        Cashier? early = null;
        await node.RestartAsync(async () =>
        {
            early = await Cashier.StartAsync(address);
            await early.SeesAsync("No connection. Reconnecting");
        });
        await using var cashier = early!;
        await cashier.SeesAsync("Connect this device");
    }

    [Fact]
    public async Task Damaged_records_show_what_to_do_instead_of_a_way_to_sell()
    {
        await using var node = await Cashier.OpenNodeAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        var (file, copy) = (Path.Combine(node.Folder, "site.db"), Path.Combine(node.Folder, "good"));
        await node.RestartAsync(async () =>
        {
            File.Copy(file, copy);
            await DamagedFile.MakeAsync(file);
        });
        await cashier.SeesAsync("Selling has stopped.");
        await cashier.SeesAsync("2. Write each order on paper");
        await cashier.SeesAsync("Latest backup Never");
        Assert.DoesNotContain("App.Site", await cashier.ReadAsync(), StringComparison.Ordinal);

        // The same person goes on without a new PIN.
        await node.RestartAsync(() =>
        {
            File.Move(copy, file, overwrite: true);
            return Task.CompletedTask;
        });
        await cashier.SeesAsync("Sample Business · Sana");
    }
}
