namespace Engine.Contracts.Reports;

/// <summary>Something that is allowed, but that an owner wants to know about.</summary>
public enum ExceptionKind
{
    /// <summary>A discount on a line or on the whole bill.</summary>
    Discount,

    /// <summary>An item was sold for less than its price.</summary>
    LowerPrice,

    /// <summary>Goods were taken back.</summary>
    Return,

    /// <summary>An order was cancelled, or a part of it on which work had started.</summary>
    Cancellation,

    /// <summary>A receipt was issued once more.</summary>
    DuplicateReceipt,

    /// <summary>The cash drawer was opened without a sale.</summary>
    DrawerOpened,
}
