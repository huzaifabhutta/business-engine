namespace App.Desk.Parts;

/// <summary>How a window draws a list.</summary>
public enum ListShape
{
    /// <summary>One row below the other.</summary>
    Rows,

    /// <summary>One row below the other, with its texts in columns. It needs the large part of a screen.</summary>
    Wide,

    /// <summary>Large buttons beside each other, such as tables or dishes.</summary>
    Tiles,

    /// <summary>Small buttons in one line, such as categories.</summary>
    Tabs,

    /// <summary>Tall buttons below each other at the edge, such as groups of items.</summary>
    Rail,

    /// <summary>Banknotes below each other, in their own colours.</summary>
    Notes,

    /// <summary>Two amounts beside each other that take money when somebody presses them.</summary>
    Totals,

    /// <summary>Each row where it stands in a drawing. Every group has a drawing of its own, and one of them is open.</summary>
    Plan,
}
