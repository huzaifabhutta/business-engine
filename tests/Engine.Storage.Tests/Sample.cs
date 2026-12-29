using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Taxes;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;

namespace Engine.Storage.Tests;

/// <summary>A made-up business. Its tax rates are only for tests.</summary>
internal static class Sample
{
    /// <summary>Invented numbers for two stations.</summary>
    public static TaxSubmission Submission { get; } = new(
        OperatingMode.Test, new Dictionary<string, string> { ["1"] = "100001", ["2"] = "100002" }, new Dictionary<string, string> { ["standard"] = "98010000" });

    public static SiteSettings Settings(IReadOnlyDictionary<StaffRole, Guid> staff) => new()
    {
        BusinessName = "Sample Business",
        SiteName = "Main site",
        SiteCode = "LHR",
        Address = "Lahore",
        TimeZone = "Asia/Karachi",
        Language = "en",
        Authority = new TaxAuthority("SAMPLE", DiscountBasis.TaxAfterDiscount),
        Mode = OperatingMode.Test,
        TaxRules =
        [
            new("SAMPLE", "standard", PaymentKind.Cash, new TaxRate(16), new DateOnly(2020, 1, 1), null),
            new("SAMPLE", "standard", PaymentKind.Digital, new TaxRate(8), new DateOnly(2020, 1, 1), null),
        ],
        Staff =
        [
            new(staff[StaffRole.Owner], "Ayesha", StaffRole.Owner), new(staff[StaffRole.Manager], "Hamza", StaffRole.Manager),
            new(staff[StaffRole.Operator], "Sana", StaffRole.Operator),
        ],
    };

    public static Item Item(string code, string name, decimal price = 250.50m) => new(
        Guid.NewGuid(), code, name, "piece", "standard", new Money(price), PriceBasis.ExcludesTax, true, true, new Dictionary<string, string>());
}
