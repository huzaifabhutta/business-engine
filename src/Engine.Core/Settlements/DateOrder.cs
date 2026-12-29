namespace Engine.Core.Settlements;

/// <summary>How to read a date such as 09/02/2026.</summary>
public enum DateOrder
{
    /// <summary>9 February, as in Pakistan.</summary>
    DayFirst,

    /// <summary>2 September.</summary>
    MonthFirst,
}
