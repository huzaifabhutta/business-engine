using App.Shipped;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Taxes;
using Engine.Runtime.Settings;

namespace App.Cloud.Online;

/// <summary>What the page for registering a business asks for. How its owner signs in comes after it.</summary>
/// <param name="BusinessName">The name on receipts.</param>
/// <param name="SiteName">The first branch, or nothing if it is called like the business.</param>
/// <param name="SiteCode">The beginning of its invoice numbers.</param>
/// <param name="Address">Its address on receipts.</param>
/// <param name="Area">Who receives its sales tax, such as "PRA".</param>
/// <param name="OwnerName">Who registers it.</param>
/// <param name="Language">"en" or "ur".</param>
/// <param name="Kind">The kind of business. It can be left out as long as there is only one.</param>
internal sealed record Register(string BusinessName, string? SiteName, string SiteCode, string Address, string Area, string OwnerName, string Language, string? Kind = null)
{
    /// <summary>What the first site begins with.</summary>
    /// <param name="ownerId">The ID of the owner.</param>
    /// <param name="kinds">The kinds of business that can register.</param>
    /// <returns>The settings. The rates of tax are entered at the computer of the site.</returns>
    public SiteSettings ToSettings(Guid ownerId, IReadOnlyList<Kind> kinds)
    {
        if (Language is not ("en" or "ur")) throw new CommandRefusedException("request.invalid", "The language must be en or ur.");
        var area = TaxArea.All.FirstOrDefault(a => a.Code == Area) ?? throw new CommandRefusedException("request.invalid", $"The area '{Area}' does not exist.");
        var kind = Kind is null && kinds is [var only] ? only : kinds.FirstOrDefault(k => k.Module.Name == Kind)
            ?? throw new CommandRefusedException("request.invalid", $"The kind of business '{Kind}' does not exist.");
        var business = BusinessName.Trim();
        return new SiteSettings
        {
            BusinessName = business,
            SiteName = string.IsNullOrWhiteSpace(SiteName) ? business : SiteName.Trim(),
            SiteCode = SiteCode.Trim().ToUpperInvariant(),
            Address = Address.Trim(),
            TimeZone = "Asia/Karachi",
            Language = Language,
            Authority = new TaxAuthority(area.Code, area.Basis),
            Mode = OperatingMode.Test,
            TaxRules = [],
            Modules = [kind.Module.Name],
            Staff = [new StaffMember(ownerId, OwnerName.Trim(), StaffRole.Owner)],
        };
    }
}
