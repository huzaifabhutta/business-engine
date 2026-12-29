using App.Desk.Parts;
using Engine.Contracts.Security;

namespace App.Desk.Start;

/// <summary>Who works here.</summary>
internal sealed class PeopleScreen : DeskScreen
{
    private readonly Desk _desk;
    private readonly SiteInfo _site;
    private readonly ListPart _people;

    public PeopleScreen(Desk desk, SiteInfo site)
    {
        (_desk, _site) = (desk, site);
        _people = new ListPart(desk.Words["sign-in.who"], row => desk.GoAsync(new PinScreen(desk, site, (StaffInfo)row.Subject!, () => desk.GoAsync(new PeopleScreen(desk, site)))))
        {
            Shape = ListShape.Tiles,
        };
        _people.Fill(site.Staff.Select(s => new Row(s.Name) { Detail = desk.Words[$"role.{s.Role}"], Subject = s }));
    }

    public override string Title => _desk.Words["sign-in.who"];

    public override IReadOnlyList<Fact> Facts => [new(string.Empty, $"{_site.BusinessName}, {_site.SiteName}")];

    public override IReadOnlyList<Part> Parts => [_people];

    public override IReadOnlyList<DeskAction> Actions => [new(_desk.Words["language"], DeskKey.F12, _desk.SwitchLanguageAsync)];
}
