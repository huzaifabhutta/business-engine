namespace Engine.Contracts.Sales;

/// <summary>The kinds of finished sales document.</summary>
public enum DocumentKind
{
    /// <summary>A completed sale.</summary>
    Sale,

    /// <summary>A full or partial return of a sale.</summary>
    CreditNote,
}
