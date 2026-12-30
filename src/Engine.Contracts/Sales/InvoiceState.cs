namespace Engine.Contracts.Sales;

/// <summary>How far an invoice is that was made before its money was there.</summary>
public enum InvoiceState
{
    /// <summary>Nobody has paid it yet.</summary>
    Due,

    /// <summary>The money was received.</summary>
    Paid,

    /// <summary>A credit note cancelled it before anyone paid.</summary>
    Cancelled,
}
