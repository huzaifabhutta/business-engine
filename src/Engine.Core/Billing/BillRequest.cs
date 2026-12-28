using Engine.Core.Amounts;
using Engine.Core.Taxes;

namespace Engine.Core.Billing;

/// <summary>Everything needed to calculate a bill.</summary>
/// <param name="Authority">The tax authority of the site.</param>
/// <param name="BusinessDate">Decides which rates apply.</param>
/// <param name="PaymentKind">How the whole bill is paid.</param>
/// <param name="Mode">Real sales need confirmed rates.</param>
/// <param name="Lines">At least one.</param>
/// <param name="BillDiscount">Discount on the whole bill, shared between the lines.</param>
public sealed record BillRequest(
    TaxAuthority Authority, DateOnly BusinessDate, PaymentKind PaymentKind, OperatingMode Mode,
    IReadOnlyList<BillLineRequest> Lines, Money BillDiscount);
