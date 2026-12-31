using Engine.Contracts.Devices;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Closing;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Cash;

/// <summary>A till with a phone. Bilal takes orders on it, and Sana stands at the counter.</summary>
internal sealed class Floor : IAsyncDisposable
{
    private Floor(Till till) => (Till, Counter) = (till, till.Site.Device);

    public Till Till { get; }

    public Guid Counter { get; }

    public Guid Phone { get; } = Guid.NewGuid();

    public Guid Bilal => Till.Site.Staff[StaffRole.Assistant];

    public static async Task<Floor> OpenAsync(DatabaseKind kind, PostgresServer server)
    {
        var floor = new Floor(await Till.OpenAsync(kind, server));
        await floor.Till.SendAsync(new SaveStaffMember(floor.Bilal, "Bilal", StaffRole.Assistant));
        floor.GoToPhone();
        await floor.Till.SendAsync(new RequestDevice("Phone", floor.Till.Site.DeviceKey));
        floor.GoToCounter(StaffRole.Owner);
        await floor.Till.SendAsync(new ApproveDevice(floor.Phone, null));
        floor.GoToPhone();
        return floor;
    }

    public void GoToPhone(StaffRole role = StaffRole.Assistant) => (Till.Site.Device, Till.Site.Role) = (Phone, role);

    public void GoToCounter(StaffRole role = StaffRole.Operator) => (Till.Site.Device, Till.Site.Role) = (Counter, role);

    /// <summary>Places an order for one large one: 2,088 in cash and 1,944 by card.</summary>
    public async Task<OrderDraft> OrderAsync()
    {
        var order = OrderTests.Draft(Till);
        await Till.SendAsync(new PlaceOrder(order));
        return order;
    }

    /// <summary>Places an order and takes its cash.</summary>
    public async Task<SaleDraft> CollectAsync()
    {
        var sale = OrderTests.Sale(await OrderAsync(), Till.Pay(PaymentMethod.Cash, 2_088));
        await Till.SendAsync(new CompleteSale(sale));
        return sale;
    }

    /// <summary>What a holder should have on a day.</summary>
    public async Task<decimal> ExpectedAsync(Guid holder, DateOnly date) => CashClosing.Expect(
        holder, (await Till.ReadAsync(t => t.Cash.ReadAsync(date, CancellationToken.None))).Select(e => new CashMovement(e.HolderId, e.Kind, e.Amount))).Amount;

    public ValueTask DisposeAsync() => Till.DisposeAsync();
}
