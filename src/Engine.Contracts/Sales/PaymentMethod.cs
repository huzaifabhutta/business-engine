namespace Engine.Contracts.Sales;

/// <summary>How money was received.</summary>
public enum PaymentMethod
{
    /// <summary>Notes and coins.</summary>
    Cash,

    /// <summary>Debit or credit card.</summary>
    Card,

    /// <summary>State Bank's instant payment, by QR code or ID.</summary>
    Raast,

    /// <summary>A mobile wallet such as JazzCash or Easypaisa.</summary>
    Wallet,

    /// <summary>A transfer to the bank account.</summary>
    BankTransfer,

    /// <summary>A cheque.</summary>
    Cheque,

    /// <summary>Not paid yet. Added to what the contact owes.</summary>
    CustomerCredit,
}
