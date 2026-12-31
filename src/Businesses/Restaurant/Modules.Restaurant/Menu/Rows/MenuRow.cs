namespace Modules.Restaurant.Menu.Rows;

/// <summary>
/// One row of a menu file, as somebody typed it. A dish with several sizes has a row for each. An empty cell changes nothing about a
/// dish that is there already.
/// </summary>
/// <param name="Number">Where it stands in the file, so that a person finds it again.</param>
public sealed record MenuRow(int Number)
{
    /// <summary>The part of the menu.</summary>
    public string? Category { get; init; }

    /// <summary>The name of that part in the second language.</summary>
    public string? CategorySecondName { get; init; }

    /// <summary>The code of the dish. Without one, the dish is found by its name.</summary>
    public string? Code { get; init; }

    /// <summary>The name of the dish.</summary>
    public string? Name { get; init; }

    /// <summary>Its name in the second language.</summary>
    public string? SecondName { get; init; }

    /// <summary>The size, or empty for a dish with only one.</summary>
    public string? Size { get; init; }

    /// <summary>The price in rupees, such as "1,250.50".</summary>
    public string? Price { get; init; }

    /// <summary>A category that has a tax rate. Empty means the first one.</summary>
    public string? TaxCategory { get; init; }

    /// <summary>Yes or no, in English or Urdu.</summary>
    public string? IncludesTax { get; init; }

    /// <summary>Yes or no, in English or Urdu.</summary>
    public string? IsActive { get; init; }
}
