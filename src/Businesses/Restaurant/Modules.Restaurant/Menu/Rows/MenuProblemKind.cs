namespace Modules.Restaurant.Menu.Rows;

/// <summary>Why a cell cannot be used.</summary>
public enum MenuProblemKind
{
    /// <summary>It is empty.</summary>
    Missing,

    /// <summary>It is longer than a name or code may be.</summary>
    TooLong,

    /// <summary>It is no price in rupees with at most two decimal places.</summary>
    NotPrice,

    /// <summary>It is neither yes nor no.</summary>
    NotYesOrNo,

    /// <summary>No tax rate has this category.</summary>
    Unknown,

    /// <summary>Another row says the same already.</summary>
    Repeated,

    /// <summary>Another row of the same dish or category says something else.</summary>
    Differs,

    /// <summary>Several dishes on the menu have this name, so only a code tells which one.</summary>
    Ambiguous,
}
