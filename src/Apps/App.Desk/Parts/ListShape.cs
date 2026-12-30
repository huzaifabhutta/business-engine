namespace App.Desk.Parts;

/// <summary>How a window draws a list.</summary>
public enum ListShape
{
    /// <summary>One row below the other.</summary>
    Rows,

    /// <summary>Large buttons beside each other, such as tables or dishes.</summary>
    Tiles,

    /// <summary>Small buttons in one line, such as categories.</summary>
    Tabs,

    /// <summary>Each row where it stands in a drawing. Every group has a drawing of its own, and one of them is open.</summary>
    Plan,
}
