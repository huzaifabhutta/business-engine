using Engine.Contracts.Sales;
using Engine.Core.Taxes;
using Engine.Runtime.Documents;

namespace Engine.Runtime.Sales;

/// <summary>Which tax rate the payments of an invoice get.</summary>
internal static class InvoicePayments
{
    public static PaymentKind KindOf(FinishedDocument invoice) => KindOf(invoice.Payments.Select(p => p.Method));

    public static PaymentKind KindOf(IEnumerable<PaymentMethod> methods) => PaymentKinds.ForWholeBill([.. methods.Select(PaymentRules.KindOf)]);
}
