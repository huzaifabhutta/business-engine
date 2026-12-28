namespace Engine.Contracts.Tax;

/// <summary>Where a document stands with the tax authority.</summary>
public enum TaxStatus
{
    /// <summary>The business is not registered for this.</summary>
    NotRequired,

    /// <summary>Not sent yet, or no connection.</summary>
    Pending,

    /// <summary>The authority gave a number.</summary>
    Issued,

    /// <summary>The authority refused it.</summary>
    Rejected,

    /// <summary>Sent, but no answer came. Not resent by itself, because that could create a duplicate.</summary>
    Uncertain,
}
