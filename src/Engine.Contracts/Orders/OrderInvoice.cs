using Engine.Contracts.Sales;

namespace Engine.Contracts.Orders;

/// <summary>The invoice that the customer of an open order has, but has not paid yet.</summary>
/// <param name="SaleId">Its ID.</param>
/// <param name="InvoiceNumber">Its number.</param>
/// <param name="Total">Its total.</param>
/// <param name="Due">What is still to be paid after the advance payments.</param>
/// <param name="Payments">How the customer wanted to pay.</param>
/// <param name="IssuedAt">When it was made.</param>
public sealed record OrderInvoice(
    Guid SaleId, string InvoiceNumber, decimal Total, decimal Due, IReadOnlyList<Payment> Payments, DateTimeOffset IssuedAt);
