namespace Modules.Restaurant.Menu.Rows;

/// <summary>What a cell of a menu file is about.</summary>
public enum MenuColumn
{
    /// <summary>The part of the menu.</summary>
    Category,

    /// <summary>The name of that part in the second language.</summary>
    CategorySecondName,

    /// <summary>The code of the dish.</summary>
    Code,

    /// <summary>The name of the dish.</summary>
    Name,

    /// <summary>Its name in the second language.</summary>
    SecondName,

    /// <summary>The size that this row is about.</summary>
    Size,

    /// <summary>What that size costs.</summary>
    Price,

    /// <summary>Which tax rate the dish has.</summary>
    TaxCategory,

    /// <summary>Whether its prices contain the tax.</summary>
    IncludesTax,

    /// <summary>Whether it is on the menu.</summary>
    IsActive,
}
