namespace Engine.Contracts.Tax;

/// <summary>Why a document has no number yet, in fixed codes that a screen can translate. Anything else in a message comes from the authority.</summary>
public static class TaxReasons
{
    /// <summary>The sale that this return belongs to has no number yet.</summary>
    public const string SaleWaits = "tax.sale-waits";

    /// <summary>The number of the station was already used in the other mode, for testing or for real sales.</summary>
    public const string RegistrationMixed = "tax.registration-mixed";

    /// <summary>The settings have no number of the authority for the station, or not a possible one.</summary>
    public const string RegistrationMissing = "tax.registration-missing";

    /// <summary>The settings have no code of the authority for a tax category, or not a possible one.</summary>
    public const string ClassificationMissing = "tax.classification-missing";

    /// <summary>This program cannot send to the authority of the settings.</summary>
    public const string ConnectorMissing = "tax.connector-missing";

    /// <summary>The authority's service does not work or cannot be reached. Nothing was sent.</summary>
    public const string ServiceOff = "tax.service-off";

    /// <summary>It was sent, but no answer came in time.</summary>
    public const string NoAnswer = "tax.no-answer";

    /// <summary>It was sent, but the answer makes no sense.</summary>
    public const string AnswerUnclear = "tax.answer-unclear";

    /// <summary>The program stopped while it was being sent.</summary>
    public const string Interrupted = "tax.interrupted";

    /// <summary>It waited when a backup was made, and that backup was restored. It may have been sent in between.</summary>
    public const string Restored = "tax.restored";
}
