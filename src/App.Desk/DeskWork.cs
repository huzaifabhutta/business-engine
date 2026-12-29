using App.Desk.Closing;
using App.Desk.Guests;
using App.Desk.Parts;
using App.Desk.Reports;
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

        Guests = new GuestDesk(desk, attributes => _restaurant?.PlaceOf(attributes), desk.Session);

        // As in the browser: the cash belongs to a drawer, and the reports to those who answer for the business.
        var canRead = person.Role is StaffRole.Manager or StaffRole.Owner;
        Pages =
        [
            .. _restaurant?.Pages ?? [],
            .. site.IsStation ? [new DeskPage(desk.Words["cash"], DeskKey.F3, () => new CashScreen(desk, desk.Counts, canRead ? day => desk.GoAsync(ShowReports(day)) : null))] : Array.Empty<DeskPage>(),
            .. canRead ? [new DeskPage(desk.Words["reports"], DeskKey.F4, () => ShowReports(null))] : Array.Empty<DeskPage>(),
        ];

        ReportScreen ShowReports(DateOnly? day) => new(desk, site, _restaurant is null ? [] : RestaurantWork.HiddenReports, day);
    }

    public SiteInfo Site { get; }

    public StaffInfo Person { get; }

    /// <summary>The pages, the first one being where people begin.</summary>
    public IReadOnlyList<DeskPage> Pages { get; }

    /// <summary>What guests with a phone wait for.</summary>
    public GuestDesk Guests { get; }

    /// <summary>Reads again what the pages share.</summary>
    /// <param name="type">What happened, or null for anything.</param>
    public Task RefreshAsync(string? type) => _restaurant?.RefreshAsync(type) ?? Task.CompletedTask;
}
