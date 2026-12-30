using App.Desk;
using Engine.Contracts.Security;
using Modules.Restaurant;

namespace Screens.Restaurant;

/// <summary>The tables, the orders and their payment.</summary>
public sealed class RestaurantScreens : DeskBusiness
{
    /// <inheritdoc/>
    public override string ModuleName => RestaurantModule.ModuleName;

    internal override IDeskPlaces Open(Desk desk, SiteInfo site, StaffInfo person) => new RestaurantWork(desk, site, person);
}
