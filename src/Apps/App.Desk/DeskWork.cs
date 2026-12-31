using App.Desk.Closing;
using App.Desk.Customers;
using App.Desk.Guests;
using App.Desk.Parts;
using App.Desk.Receipts;
using App.Desk.Reports;
using Engine.Contracts.Security;
using Engine.Runtime.Settings;

namespace App.Desk;

/// <summary>What there is to do for the person who signed in. It depends on the kind of business and on the person.</summary>
internal sealed class DeskWork
{
    private readonly IDeskPlaces? _business;

    /// <param name="desk">The app.</param>
    /// <param name="site">The site.</param>
    /// <param name="person">The person.</param>
    public DeskWork(Desk desk, SiteInfo site, StaffInfo person)
    {
        (Site, Person) = (site, person);

        // Whoever only prepares or only looks at reports has none of its pages.
        _business = !person.May(EnginePermissions.TakeOrders) ? null : desk.Businesses.FirstOrDefault(b => site.Modules.Contains(b.ModuleName))?.Open(desk, site, person);

        Guests = new GuestDesk(desk, attributes => _business?.PlaceOf(attributes), desk.Session);

        // As in the browser: the cash belongs to a drawer, and the reports to those who answer for the business.
        var (canRead, canSell) = (person.May(EnginePermissions.ViewReports), site.IsStation && person.May(EnginePermissions.Sell));
        Pages =
        [
            .. _business?.Pages ?? [],
            .. canSell ? [new DeskPage(desk.Words["desk.receipts"], DeskKey.F3, () => new SalesScreen(desk, site.Staff, person)) { Owns = s => s is SalesScreen, IsUnderName = true }] : Array.Empty<DeskPage>(),
            .. canSell ? [new DeskPage(desk.Words["cash"], DeskKey.F4, () => new CashScreen(desk, site.Staff, desk.Counts, canRead ? day => desk.GoAsync(ShowReports(day)) : null, _business is null ? null : _business.PayAsync)) { Owns = s => s is CashScreen or CountScreen, IsUnderName = true }] : Array.Empty<DeskPage>(),
            .. canSell && site.Parts.Contains(EngineParts.Credit)
                ? [new DeskPage(desk.Words["customers"], DeskKey.ControlK, () => new CustomersScreen(desk)) { Owns = s => s is CustomersScreen or CustomerScreen or SlipScreen, IsUnderName = true }]
                : Array.Empty<DeskPage>(),
            .. canRead ? [new DeskPage(desk.Words["reports"], DeskKey.ControlR, () => ShowReports(null)) { Owns = s => s is ReportScreen, IsUnderName = true }] : Array.Empty<DeskPage>(),
        ];

        ReportScreen ShowReports(DateOnly? day) => new(desk, _business?.HiddenReports ?? [], day);
    }

    public SiteInfo Site { get; }

    public StaffInfo Person { get; }

    /// <summary>The pages, the first one being where people begin.</summary>
    public IReadOnlyList<DeskPage> Pages { get; }

    /// <summary>What guests with a phone wait for.</summary>
    public GuestDesk Guests { get; }

    /// <summary>Reads again what the pages share.</summary>
    /// <param name="type">What happened, or null for anything.</param>
    public Task RefreshAsync(string? type) => _business?.RefreshAsync(type) ?? Task.CompletedTask;
}
