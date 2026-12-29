using App.Cloud.Tests.Requests;
using Engine.Contracts.Security;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Modules.Restaurant;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;
using Modules.SelfOrdering;
using Modules.SelfOrdering.Spots;

namespace App.Cloud.Tests.Guests;

/// <summary>A restaurant with a code on each of its two tables, its own program and the cloud.</summary>
internal sealed class GuestPlace : IAsyncDisposable
{
    public HandoverSite Site { get; private set; } = null!;

    public Diner Diner { get; private set; } = null!;

    /// <summary>What is printed for the first table.</summary>
    public string One { get; private set; } = string.Empty;

    /// <summary>What is printed for the second table.</summary>
    public string Two { get; private set; } = string.Empty;

    public static async Task<GuestPlace> OpenAsync(PostgresServer server)
    {
        var place = new GuestPlace();
        place.Site = await HandoverSite.StartAsync(server, place.FillAsync, new SelfOrderingModule());
        return place;
    }

    public GuestPhone Phone(string code) => new(Site.Cloud.Address, code);

    public async ValueTask DisposeAsync() => await Site.DisposeAsync();

    private async Task FillAsync(Till till)
    {
        Diner = await Diner.FillAsync(till);
        till.Site.Role = StaffRole.Owner;
        (One, Two) = (await SaveAsync(Diner.One), await SaveAsync(Diner.Two));

        Task<string> SaveAsync(Table table) => till.SendAsync(new SaveSpot(
            new Spot(table.TableId, $"Table {table.Name}", Channels.DineIn, new Dictionary<string, string> { [OrderAttributes.Table] = $"{table.TableId}" }, true)));
    }
}
