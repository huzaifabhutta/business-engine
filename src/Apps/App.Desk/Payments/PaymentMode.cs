namespace App.Desk.Payments;

/// <summary>How a bill is paid.</summary>
internal enum PaymentMode
{
    /// <summary>All of it in cash.</summary>
    Cash,

    /// <summary>All of it by card or phone.</summary>
    Digital,

    /// <summary>Several payments.</summary>
    Shares,

    /// <summary>Later, by a customer who may owe something.</summary>
    Account,
}
