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

    /// <summary>The ID of someone who works at the site. The app shows the name.</summary>
    Person,

    /// <summary>A decimal number of minutes. Added up they mean nothing, so no total is shown.</summary>
    Minutes,
}
