using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Taxes;

namespace Engine.Core.Tests.Billing;

/// <summary>Short ways to write bills in tests.</summary>
internal static class BillExamples
{
    public static readonly DateOnly Today = new(2026, 12, 28);

    public static readonly TaxAuthority Punjab = new("PRA", DiscountBasis.TaxAfterDiscount);

    public static readonly TaxAuthority Sindh = new("SRB", DiscountBasis.TaxBeforeDiscount);

    public static readonly BillCalculator Calculator = new(new TaxRuleBook(
    [
        Rule("PRA", "standard", 16, PaymentKind.Cash), Rule("PRA", "standard", 8, PaymentKind.Digital),
        Rule("SRB", "standard", 15, PaymentKind.Cash), Rule("SRB", "standard", 8, PaymentKind.Digital),
        Rule("PRA", "goods", 18), Rule("PRA", "exempt", 0), Rule("SRB", "exempt", 0),
    ]));

    public static BillLineRequest Line(
        decimal quantity, decimal price, decimal discount = 0m, string category = "standard", PriceBasis basis = PriceBasis.ExcludesTax) =>
        new("Item", new Quantity(quantity), new Money(price), basis, new Money(discount), category);

    public static Bill Calculate(
        IReadOnlyList<BillLineRequest> lines, decimal discount = 0m, TaxAuthority? authority = null, PaymentKind kind = PaymentKind.Cash) =>
        Calculator.Calculate(new BillRequest(authority ?? Punjab, Today, kind, OperatingMode.Test, lines, new Money(discount)));

    private static TaxRule Rule(string authority, string category, decimal percent, PaymentKind? kind = null) =>
        new(authority, category, kind, new TaxRate(percent), new DateOnly(2026, 7, 1), null);
}
