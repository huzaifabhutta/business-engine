using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Engine.Contracts.Receipts;
using Engine.Contracts.Security;
using Engine.Core.Closing;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Receipts;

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

    /// <summary>What the business adds to its receipts, or null if it never chose anything.</summary>
    public ReceiptDesign? Receipt { get; init; }

    /// <summary>Who receives the tax.</summary>
    public required TaxAuthority Authority { get; init; }

    /// <summary>Whether the site is trying things out or really selling.</summary>
    public required OperatingMode Mode { get; init; }

    /// <summary>All tax rates, with the date each one starts.</summary>
    public required IReadOnlyList<TaxRule> TaxRules { get; init; }

    /// <summary>How invoices are sent to the authority, or null if this site does not send them.</summary>
    public TaxSubmission? Submission { get; init; }

    /// <summary>What was entered so far, while this site sells without sending its invoices. They are sent once it is complete.</summary>
    [JsonIgnore]
    public TaxSubmission? Prepared { get; init; }

    /// <summary>The modules that are switched on. The words of later ones win.</summary>
    public IReadOnlyList<string> Modules { get; init; } = [];

    /// <summary>
    /// The parts that are switched off, of modules and of the engine. New parts and settings from before are therefore on, and a program that does
    /// not know a part ignores its name.
    /// </summary>
    public IReadOnlyList<string> PartsOff { get; init; } = [];

    /// <summary>The largest discount an operator can give alone, in percent of the full price.</summary>
    public decimal OperatorDiscountPercent { get; init; } = 10;

    /// <summary>Everyone who works here.</summary>
    public required IReadOnlyList<StaffMember> Staff { get; init; }

    /// <summary>Who worked here before. Old bills only know their IDs.</summary>
    public IReadOnlyList<StaffName> FormerStaff { get; init; } = [];

    /// <summary>When business days begin and end.</summary>
    /// <returns>The rule for this site.</returns>
    public BusinessDay ToBusinessDay() => new(TimeZoneInfo.FindSystemTimeZoneById(TimeZone), DayStartsAt);

    /// <summary>Refuses settings that would fail later, in the middle of a sale.</summary>
    public void Check()
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(TimeZone, out _))
            throw new RefusedException("settings.time-zone-unknown", $"The time zone '{TimeZone}' does not exist.");

        CheckCode(SiteCode);
        if (OperatorDiscountPercent is < 0 or > 100)
            throw new RefusedException("settings.discount-invalid", "The discount limit must be between 0 and 100 percent.");

        // Without an owner, nobody could ever change the settings again.
        if (Staff.All(s => s.Role != StaffRole.Owner)) throw new RefusedException("settings.owner-missing", "The site needs an owner.");
        if (Staff.DistinctBy(s => s.UserId).Count() != Staff.Count)
            throw new RefusedException("settings.staff-repeated", "Someone is in the staff list twice.");

        _ = new TaxRuleBook(TaxRules);
        Submission?.Check(Mode);
        if (Receipt is not null) _ = ReceiptDesignRules.Read(Receipt);
    }

    /// <summary>Whether someone is an owner of this site.</summary>
    /// <param name="userId">The person.</param>
    /// <returns>False also when they do not work here.</returns>
    public bool IsOwner(Guid userId) => Staff.Any(s => s.UserId == userId && s.Role == StaffRole.Owner);

    /// <summary>Refuses codes that cannot be part of an invoice number.</summary>
    /// <param name="code">The code of a site or station.</param>
    public static void CheckCode(string code)
    {
        if (!Code().IsMatch(code))
            throw new RefusedException("settings.code-invalid", $"The code '{code}' must be 1 to 10 capital letters or digits.");
    }

    [GeneratedRegex("^[A-Z0-9]{1,10}$")]
    private static partial Regex Code();
}
