namespace Engine.Core.Settlements;

/// <summary>Why a payment and money received belong together.</summary>
public enum MatchReason
{
    /// <summary>The same reference and the right amount.</summary>
    Reference,

    /// <summary>The right amount within the normal days, and no other possibility.</summary>
    AmountAndDate,

    /// <summary>Someone decided it.</summary>
    Person,
}
