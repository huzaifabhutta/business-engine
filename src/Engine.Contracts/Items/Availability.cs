namespace Engine.Contracts.Items;

/// <summary>Whether something can be ordered.</summary>
public enum Availability
{
    /// <summary>It can.</summary>
    Available,

    /// <summary>Not until the business day ends.</summary>
    SoldOutToday,

    /// <summary>Not until somebody brings it back.</summary>
    SoldOut,
}
