using App.Desk.Parts;
using App.Desk.Start;
using App.Desk.Tests;
using App.Site;
using App.Site.Tests;
using App.Site.Tests.Taxes;
using Engine.Contracts.Cash;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Contracts.Tax;

namespace App.Desk.Control.Tests;

/// <summary>A technician connects the branch to the tax authority in the control panel, and an owner goes live there.</summary>
public sealed class TaxConnectionScreenTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("tax-");

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public async Task A_technician_connects_the_branch_and_an_owner_goes_live_at_the_same_screen()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await OpenNodeAsync(service.Address);
        await using var technician = await SignInAsync(node, "Usman");
        await technician.PressAsync(DeskKey.F7);
        await technician.SeesAsync("== PRA connection ==");
        await technician.SeesAsync("Sandbox");
        await technician.SeesAsync("The PRA program responds.");
        await technician.PressInVainAsync(DeskKey.F8);

        await technician.ChooseAsync("Registration numbers");
        await technician.PressAsync(DeskKey.Enter);
        await technician.SeesAsync("POS ID of Counter (counter 1)");
        await technician.ReplaceAsync("98A6");
        await technician.PressAsync(DeskKey.Enter);
        await technician.SeesAsync("A POS ID contains only digits.");
        await technician.ReplaceAsync("100007");
        await technician.PressAsync(DeskKey.Enter);
        await technician.SeesAsync("Tax connection saved.");

        await technician.ChooseAsync("Item codes");
        await technician.PressAsync(DeskKey.Enter);
        await technician.ReplaceAsync("9801");
        await technician.PressAsync(DeskKey.Enter);
        await technician.SeesAsync("A PCT code has 8 digits.");
        await technician.ReplaceAsync("98011000");
        await technician.PressAsync(DeskKey.Enter);
        await technician.SeesAsync("Tax connection saved.");
        var entered = await node.Counter.AskAsync(new ReadTaxConnection());
        Assert.Equal("100007", entered.Stations.Single(s => s.Code == "1").Registration);
        Assert.All(entered.Categories, c => Assert.Equal("98011000", c.Classification));

        // The program of the authority was closed, and is started again.
        service.IsWorking = false;
        await technician.PressAsync(DeskKey.F5);
        await technician.SeesAsync("The PRA program was not found on this computer.");
        service.IsWorking = true;
        await technician.SeesAsync("Not confirmed.");
        await ConfirmRatesAsync(node, inDays: 1);
        await technician.PressAsync(DeskKey.F5);
        await technician.SeesAsync("Not confirmed.");
        await ConfirmRatesAsync(node);
        await technician.PressAsync(DeskKey.F5);
        await technician.SeesAsync("Ready to go live");
        Assert.Empty(service.Received);

        // Only an owner does it, and nothing can be typed there that was used for testing.
        await technician.PressAsync(DeskKey.F8);
        await technician.SeesAsync("== Go live ==");
        await technician.SeesAsync("This cannot be undone.");
        await technician.SeesAsync("Test sales are not copied.");
        await technician.SeesAsync("First install the PRA program again for real sales.");
        await technician.SeesAsync("Ayesha");
        Assert.DoesNotContain("Hamza", await technician.ReadAsync(), StringComparison.Ordinal);
        await technician.TypeAsync("200001");
        await technician.PressInVainAsync(DeskKey.Enter);
        await technician.GoToAsync("PIN");
        await technician.TypeAsync("0000");
        await technician.PressAsync(DeskKey.Enter);
        await technician.SeesAsync("Incorrect PIN");
        Assert.True((await node.Counter.AskAsync(new ReadTaxConnection())).IsTest);
        await technician.TypeAsync(Cashier.OwnerPin);
        await technician.PressAsync(DeskKey.Enter);
        await technician.SeesAsync("The branch is live. Sign in again.");
        await technician.DoesNotSeeAsync("Sandbox. Sales here are not real.");

        // The real database has the same staff with the same PINs.
        await technician.SignInAsync("Usman", Cashier.StaffPin);
        await technician.PressAsync(DeskKey.F7);
        await technician.SeesAsync("Every new invoice is real");
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], new SecretText(Cashier.OwnerPin));
        Assert.False((await node.Counter.AskAsync(new ReadTaxConnection())).IsTest);
        await technician.PressInVainAsync(DeskKey.F8);

        // From now on a wrong number would send real invoices in the name of another counter.
        await technician.ChooseAsync("Registration numbers");
        await technician.PressAsync(DeskKey.Enter);
        await technician.SeesAsync("== Registration numbers ==");
        await technician.SeesAsync("Ayesha");
        await technician.PressAsync(DeskKey.Escape);
        await technician.PressAsync(DeskKey.Escape);
        await technician.SeesAsync("== Control panel ==");
    }

    [Theory]
    [InlineData(false, "SAMPLE")]
    [InlineData(true, "PRA")]
    public async Task An_owner_goes_live_without_the_authority_and_every_page_says_so(bool isSupported, string name)
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await OpenNodeAsync(isSupported ? service.Address : null);
        await using var technician = await SignInAsync(node, "Usman");
        await technician.PressAsync(DeskKey.F7);
        await technician.SeesAsync("An owner confirms them in the Back Office under Business profile.");
        await technician.PressInVainAsync(DeskKey.F6);
        await ConfirmRatesAsync(node);
        await technician.PressAsync(DeskKey.Escape);
        await technician.PressAsync(DeskKey.F7);
        await technician.SeesAsync($"F6 Go live without {name}");
        await technician.PressAsync(DeskKey.F6);
        await technician.SeesAsync($"nothing is sent to {name}. This cannot be undone.");
        await technician.SeesAsync("Ask the tax adviser.");
        await technician.GoToAsync("PIN");
        await technician.TypeAsync(Cashier.OwnerPin);
        await technician.PressAsync(DeskKey.Enter);
        await technician.SeesAsync("The branch is live. Sign in again.");
        await technician.DoesNotSeeAsync("Sandbox. Sales here are not real.");
        await technician.SignInAsync("Usman", Cashier.StaffPin);
        await technician.SeesAsync($"Not connected to {name}.");
        await technician.PressAsync(DeskKey.F7);
        await technician.SeesAsync($"Receipts have no number from {name} and say that they are not a tax invoice.");
        await technician.PressInVainAsync(DeskKey.F6);
        Assert.Empty(service.Received);
    }

    [Fact]
    public async Task Nothing_is_asked_for_an_authority_that_this_version_does_not_know()
    {
        await using var node = await OpenNodeAsync(null);
        await using var technician = await SignInAsync(node, "Usman");
        await technician.PressAsync(DeskKey.F7);
        await technician.SeesAsync("This version cannot connect to SAMPLE.");
        await technician.PressInVainAsync(DeskKey.F5);
        await technician.PressInVainAsync(DeskKey.F8);
        await technician.PressAsync(DeskKey.Escape);
        await technician.SeesAsync("== Control panel ==");
    }

    [Fact]
    public async Task A_manager_opens_it_from_the_status_but_a_cashier_cannot()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await OpenNodeAsync(service.Address);
        await using var person = await SignInAsync(node, "Hamza");
        await person.PressAsync(DeskKey.F10);
        await person.SeesAsync("Connected to PRA for testing.");
        await person.ChooseAsync("Tax connection");
        await person.PressAsync(DeskKey.Enter);
        await person.SeesAsync("== PRA connection ==");
        await person.PressAsync(DeskKey.F11);
        await person.SignInAsync("Sana", Cashier.StaffPin);
        await person.PressAsync(DeskKey.F10);
        await person.PressInVainAsync(DeskKey.F7);
    }

    [Fact]
    public async Task Its_key_works_before_the_status_is_known()
    {
        await using var node = await OpenNodeAsync(null);
        using var isKnown = new ManualResetEventSlim(initialState: true);
        await using var person = await SignInAsync(node, "Hamza", new FakeService { State = SiteState.Running, Reading = () => isKnown.Wait(TimeSpan.FromSeconds(20)) });
        isKnown.Reset();
        try
        {
            await person.PressAsync(DeskKey.F10);
            await person.SeesAsync("== Control panel ==");
            Assert.DoesNotContain("Running since", await person.ReadAsync(), StringComparison.Ordinal);
            await person.PressAsync(DeskKey.F7);
            await person.SeesAsync("== PRA connection ==".Replace("PRA", "SAMPLE", StringComparison.Ordinal));
        }
        finally
        {
            isKnown.Set();
        }
    }

    private static async Task ConfirmRatesAsync(TestNode node, int inDays = 0) => await node.Counter.SendAsync(new ChangeTaxRates(
        (await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate.AddDays(inDays), [new("standard", "Cash", 16), new("standard", "Digital", 8)], IsConfirmed: true));

    private static async Task<TestNode> OpenNodeAsync(Uri? service)
    {
        var node = await Cashier.OpenRestaurantAsync(service);
        await node.Counter.SendAsync(new SaveStaffMember(node.Staff[StaffRole.Technician], "Usman", StaffRole.Technician));
        await node.Counter.SendAsync(new SetPin(node.Staff[StaffRole.Technician], new SecretText(Cashier.StaffPin)));
        return node;
    }

    private async Task<Cashier> SignInAsync(TestNode node, string person, FakeService? service = null)
    {
        var site = new OwnSite(new SiteNodeOptions(_folder.FullName) { Address = node.Node.Address.ToString() }, service ?? new FakeService());
        return await Cashier.SignInAsync(node, person, change: options => options with { Control = site });
    }
}
