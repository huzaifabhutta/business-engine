using App.Desk.Restaurant;
using Engine.Contracts.Security;
using Modules.Restaurant;

namespace App.Desk;

/// <summary>What there is to do for the person who signed in. It depends on the kind of business and on the person.</summary>
internal sealed class DeskWork
{
    private readonly RestaurantWork? _restaurant;

    /// <param name="desk">The app.</param>
    /// <param name="site">The site.</param>
    /// <param name="person">The person.</param>
    public DeskWork(Desk desk, SiteInfo site, StaffInfo person)
    {
        (Site, Person) = (site, person);
        if (site.Modules.Contains(RestaurantModule.ModuleName)) _restaurant = new RestaurantWork(desk, site, person);
        Pages = [.. _restaurant?.Pages ?? []];
    }

    public SiteInfo Site { get; }

    public StaffInfo Person { get; }

    /// <summary>The pages, the first one being where people begin.</summary>
    public IReadOnlyList<DeskPage> Pages { get; }

    /// <summary>Reads again what the pages share.</summary>
    /// <param name="type">What happened, or null for anything.</param>
    public Task RefreshAsync(string? type) => _restaurant?.RefreshAsync(type) ?? Task.CompletedTask;
}
