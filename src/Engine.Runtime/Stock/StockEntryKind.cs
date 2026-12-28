namespace Engine.Runtime.Stock;

/// <summary>Why stock moved.</summary>
public enum StockEntryKind
{
    /// <summary>It was sold.</summary>
    Sale,

    /// <summary>A customer brought it back.</summary>
    Return,

    /// <summary>Someone changed it by hand, with a reason.</summary>
    Correction,
}
