namespace Engine.Core.Taxes;

/// <summary>The two kinds of payment that can have different tax rates.</summary>
public enum PaymentKind
{
    /// <summary>At least part of the bill is not paid digitally.</summary>
    Cash,

    /// <summary>The whole bill is paid by card, wallet or QR.</summary>
    Digital,
}
