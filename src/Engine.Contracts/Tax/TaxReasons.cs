namespace Engine.Contracts.Tax;

/// <summary>Why a document has no number yet, in fixed codes that a screen can translate. Anything else in a message comes from the authority.</summary>
public static class TaxReasons
{
    /// <summary>The sale that this return belongs to has no number yet.</summary>
    public const string SaleWaits = "tax.sale-waits";

    /// <summary>The number of the station was already used in the other mode, for testing or for real sales.</summary>
    public const string RegistrationMixed = "tax.registration-mixed";
}
