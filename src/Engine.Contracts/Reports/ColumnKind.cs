namespace Engine.Contracts.Reports;

/// <summary>What a column holds, so the app can show it properly.</summary>
public enum ColumnKind
{
    /// <summary>Words.</summary>
    Text,

    /// <summary>A decimal quantity.</summary>
    Quantity,

    /// <summary>A decimal amount in rupees.</summary>
    Money,

    /// <summary>A decimal percentage.</summary>
    Percent,

    /// <summary>A date without time.</summary>
    Date,
}
