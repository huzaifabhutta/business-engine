namespace Engine.Core.Settlements;

/// <summary>What is known about a payment, or about money received.</summary>
public enum SettlementStatus
{
    /// <summary>Received in full, or in full minus the known fee, or matched by a person.</summary>
    Matched,

    /// <summary>Not received yet, and still within the normal number of days.</summary>
    Waiting,

    /// <summary>The normal number of days has passed.</summary>
    Missing,

    /// <summary>Money received with no matching sale.</summary>
    Unknown,

    /// <summary>Money that a person explained: it has nothing to do with a sale.</summary>
    SetAside,
}
