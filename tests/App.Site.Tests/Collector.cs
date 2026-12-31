using Engine.Contracts.Devices;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;

namespace App.Site.Tests;

/// <summary>Somebody with a phone of their own who takes payments away from the counter.</summary>
/// <param name="node">The site.</param>
/// <param name="phone">Their phone.</param>
internal sealed class Collector(TestNode node, Screen phone)
{
    /// <summary>The person.</summary>
    public Guid User => phone.User;

    /// <summary>Their phone.</summary>
    public Screen Phone => phone;

    /// <summary>Adds the person and approves their phone.</summary>
    public static async Task<Collector> AddAsync(TestNode node, string name)
    {
        var person = Guid.NewGuid();
        await node.Counter.SendAsync(new SaveStaffMember(person, name, StaffRole.Assistant));
        await node.Counter.SendAsync(new SetPin(person, TestNode.OperatorPin));
        var phone = node.AddScreen();
        await phone.SendAsync(new RequestDevice($"Phone of {name}", phone.Key));
        await node.Counter.SendAsync(new ApproveDevice(phone.Device, null));
        await phone.SignInAsync(person, TestNode.OperatorPin);
        return new Collector(node, phone);
    }

    /// <summary>Places an order without a table and takes its cash.</summary>
    /// <returns>The sale.</returns>
    public async Task<CompletedSale> TakeCashAsync(SaleLine line)
    {
        var order = new OrderDraft(Guid.NewGuid(), "takeaway", [line], new Fulfilment(FulfilmentMethod.Pickup, null, null, null), []);
        await phone.SendAsync(new PlaceOrder(order));
        var total = (await phone.AskAsync(new PriceSale([line], 0))).Cash.Total;
        return await phone.SendAsync(new CompleteSale(new SaleDraft(Guid.NewGuid(), order.OrderId, [line], 0, [new Payment(PaymentMethod.Cash, total, null)])));
    }

    /// <summary>One piece of something that the site sells.</summary>
    /// <param name="size">Its size, where it has some.</param>
    public async Task<SaleLine> LineAsync(Func<Guid, Guid?>? size = null)
    {
        var item = (await node.Counter.AskAsync(new ListItems())).First(i => i.Name is "Roghni Naan" or "Tea");
        return new SaleLine(Guid.NewGuid(), item.ItemId, size?.Invoke(item.ItemId), null, item.Name, 1, item.Price, 0, item.TaxCategory);
    }
}
