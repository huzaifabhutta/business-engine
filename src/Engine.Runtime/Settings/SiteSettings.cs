using System.Text.RegularExpressions;
using Engine.Core.Closing;
using Engine.Core.Refusals;
using Engine.Core.Taxes;

namespace Engine.Runtime.Settings;

/// <summary>Everything a site needs to know about itself. A saved version never changes.</summary>
public sealed partial record SiteSettings
{
    /// <summary>The name on receipts.</summary>
    public required string BusinessName { get; init; }

    /// <summary>The name of this site.</summary>
    public required string SiteName { get; init; }

    /// <summary>The site's part of the invoice number, for example "LHR".</summary>
    public required string SiteCode { get; init; }

    /// <summary>The address on receipts.</summary>
    public required string Address { get; init; }

    /// <summary>The number from the tax authority, if there is one.</summary>
    public string? TaxRegistration { get; init; }

    /// <summary>For example "Asia/Karachi".</summary>
    public required string TimeZone { get; init; }

    /// <summary>When the business day changes. A bill made earlier counts towards the evening before.</summary>
    public TimeOnly DayStartsAt { get; init; } = new(5, 0);

    /// <summary>The language of receipts.</summary>
    public required string Language { get; init; }

    /// <summary>Who receives the tax.</summary>
    public required TaxAuthority Authority { get; init; }

    /// <summary>Whether the site is trying things out or really selling.</summary>
    public required OperatingMode Mode { get; init; }

    /// <summary>All tax rates, with the date each one starts.</summary>
    public required IReadOnlyList<TaxRule> TaxRules { get; init; }

    /// <summary>The devices that may sell.</summary>
    public required IReadOnlyList<Station> Stations { get; init; }

    /// <summary>Everyone who works here.</summary>
    public required IReadOnlyList<StaffMember> Staff { get; init; }

    /// <summary>When business days begin and end.</summary>
    /// <returns>The rule for this site.</returns>
    public BusinessDay ToBusinessDay() => new(TimeZoneInfo.FindSystemTimeZoneById(TimeZone), DayStartsAt);

    /// <summary>Refuses settings that would fail later, in the middle of a sale.</summary>
    public void Check()
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(TimeZone, out _))
            throw new RefusedException("settings.time-zone-unknown", $"The time zone '{TimeZone}' does not exist.");

        foreach (var code in Stations.Select(s => s.Code).Prepend(SiteCode))
        {
            if (!Code().IsMatch(code))
                throw new RefusedException("settings.code-invalid", $"The code '{code}' must be 1 to 10 capital letters or digits.");
        }

        if (Stations.DistinctBy(s => s.Code).Count() != Stations.Count || Stations.DistinctBy(s => s.DeviceId).Count() != Stations.Count)
            throw new RefusedException("settings.station-repeated", "Two stations have the same code or device.");
        if (Staff.DistinctBy(s => s.UserId).Count() != Staff.Count)
            throw new RefusedException("settings.staff-repeated", "Someone is in the staff list twice.");

        _ = new TaxRuleBook(TaxRules);
    }

    [GeneratedRegex("^[A-Z0-9]{1,10}$")]
    private static partial Regex Code();
}
