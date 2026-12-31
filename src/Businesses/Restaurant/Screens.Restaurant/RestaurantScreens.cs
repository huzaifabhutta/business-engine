using App.Desk;
using App.Screens;
using Engine.Contracts.Security;
using Modules.Restaurant;
using Modules.Restaurant.Kitchen;

namespace Screens.Restaurant;

/// <summary>The tables, the orders and their payment.</summary>
public sealed class RestaurantScreens : DeskBusiness
{
    /// <inheritdoc/>
    public override string ModuleName => RestaurantModule.ModuleName;

    /// <inheritdoc/>
    public override IReadOnlyDictionary<string, ScreenWord> Words { get; } =
        ScreenWords.Of(BusinessPages.Find([(RestaurantModule.ModuleName, typeof(RestaurantModule).Assembly)]).Single());

    internal override bool HasDisplays(SiteInfo site) => site.Parts.Contains(RestaurantModule.KitchenDisplay);

    internal override Task<IReadOnlyList<string>> ReadDestinationsAsync(Desk desk) => desk.Client.AskAsync(new ListPrintPlaces(), desk.Session);

    internal override IDeskPlaces Open(Desk desk, SiteInfo site, StaffInfo person) => new RestaurantWork(desk, site, person);
}
