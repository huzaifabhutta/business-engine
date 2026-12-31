using System.Net;
using App.Shipped;
using App.Web.Operations;
using Engine.Contracts.Devices;
using Engine.Contracts.Events;
using Engine.Contracts.Items;
using Engine.Contracts.Security;
using Modules.Restaurant.Kitchen;

namespace App.Site.Tests;

/// <summary>A display hangs in the kitchen. Nobody signs in on it.</summary>
public sealed class DisplayTests
{
    [Fact]
    public async Task A_display_reads_and_finishes_its_work_and_hears_of_changes_without_a_person()
    {
        await using var node = await TestNode.OpenAsync([.. ShippedModules.All]);
        var display = await AddAsync(node);

        Assert.Empty(await display.AskAsync(new ListPlaces()));
        Assert.Single(await display.AskAsync(new ListItems()));
        Assert.Equal((HttpStatusCode.Conflict, "restaurant.ticket-unknown"), await display.RefusalAsync(new FinishKitchenTicket(7, true)));
        await display.SendAsync(new ChangeAvailability(node.Tea.ItemId, null, Availability.SoldOutToday));
        Assert.Single(await display.AskAsync(new ListSoldOut()));
        Assert.Equal($"{display.Device}", await node.ReadTextAsync("SELECT user_id FROM audit_entries WHERE action = 'item.availability'"), ignoreCase: true);
        Assert.NotNull(await display.AskAsync(new ListChanges(null)));
    }

    [Fact]
    public async Task A_display_can_do_nothing_but_the_work_that_is_listed_here()
    {
        await using var node = await TestNode.OpenAsync([.. ShippedModules.All]);
        var display = await AddAsync(node);
        var allowed = new List<string>();
        foreach (var operation in SiteNode.DescribeOperations().Where(o => o.Proof == ProofNeeded.Person))
        {
            // The engine looks at the permission before it looks at the content.
            using var answer = await display.PostAsync(Example.Of(operation.InputType));
            if (answer.IsSuccessStatusCode || (await Screen.RefusalAsync(answer)).Code != "permission.missing") allowed.Add(operation.Name);
        }

        Assert.Equal(
            ["ChangeAvailability", "ListChanges", "ListItems", "ListSoldOut", "ListStaffNames", "restaurant.FinishKitchenTicket", "restaurant.ListKitchenTickets", "restaurant.ListPlaces", "restaurant.ListUnservedTickets", "restaurant.ReadMenu", "restaurant.ServeTickets"],
            allowed.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Nobody_can_sign_in_on_a_display_or_use_the_code_of_a_person_there()
    {
        await using var node = await TestNode.OpenAsync();
        var display = await AddAsync(node);
        display.User = node.Staff[StaffRole.Owner];
        Assert.Equal((HttpStatusCode.Forbidden, "permission.missing"), await display.RefusalAsync(new SignIn(TestNode.OwnerPin)));

        display.Code = node.Counter.Code;
        Assert.Equal((HttpStatusCode.Forbidden, "permission.missing"), await display.RefusalAsync(new ListDevices()));
    }

    [Fact]
    public async Task A_blocked_display_is_refused_at_once()
    {
        await using var node = await TestNode.OpenAsync();
        var display = await AddAsync(node);
        await node.Counter.SendAsync(new BlockDevice(display.Device, "Lost"));
        Assert.Equal((HttpStatusCode.Unauthorized, "device.blocked"), await display.RefusalAsync(new ListItems()));
    }

    [Fact]
    public async Task A_display_never_has_a_station_code_and_can_be_given_back_to_the_staff()
    {
        await using var node = await TestNode.OpenAsync();
        Assert.Equal("device.station-fixed", (await node.Counter.RefusalAsync(new ApproveDevice(node.Counter.Device, null, DeviceUse.Display))).Code);
        var display = await AddAsync(node);
        Assert.Equal("device.display-station", (await node.Counter.RefusalAsync(new ApproveDevice(display.Device, "2", DeviceUse.Display))).Code);
        Assert.Equal([DeviceUse.Staff, DeviceUse.Display], (await node.Counter.AskAsync(new ListDevices())).Select(d => d.Use));

        await node.Counter.SendAsync(new ApproveDevice(display.Device, null));
        Assert.Equal((HttpStatusCode.Unauthorized, "staff.signed-out"), await display.RefusalAsync(new ListItems()));
    }

    private static async Task<Screen> AddAsync(TestNode node)
    {
        var display = node.AddScreen();
        await display.SendAsync(new RequestDevice("Kitchen display", display.Key));
        await node.Counter.SendAsync(new ApproveDevice(display.Device, null, DeviceUse.Display));
        return display;
    }
}
