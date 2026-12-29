using Engine.Contracts.Security;

namespace App.Desk;

/// <summary>What there is to do for the person who signed in. It depends on the kind of business and on the person.</summary>
/// <param name="site">The site.</param>
/// <param name="person">The person.</param>
internal sealed class DeskWork(SiteInfo site, StaffInfo person)
{
    public SiteInfo Site { get; } = site;

    public StaffInfo Person { get; } = person;

    /// <summary>The pages, the first one being where people begin.</summary>
    public IReadOnlyList<DeskPage> Pages { get; } = [];
}
