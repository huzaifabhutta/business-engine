using System.Globalization;

namespace Modules.Restaurant.Menu.Rows;

/// <summary>Reads the cells of a file, and remembers which of them are wrong.</summary>
internal sealed class MenuCells
{
    private const int LongestName = 60;
    private const int LongestCode = 20;

    private static readonly string[] Yes = ["yes", "y", "true", "1", "ہاں"];
    private static readonly string[] No = ["no", "n", "false", "0", "نہیں"];

    private readonly List<MenuProblem> _problems = [];

    /// <summary>In the order of the rows, and in a row in the order of the columns.</summary>
    public IReadOnlyList<MenuProblem> Problems => [.. _problems.Distinct().OrderBy(p => p.Row).ThenBy(p => p.Column)];

    public void Add(MenuRow row, MenuColumn column, MenuProblemKind kind, MenuRow? other = null) =>
        _problems.Add(new MenuProblem(row.Number, column, kind, other?.Number));

    /// <summary>The text of a cell without spaces around it, or null if it is empty or too long.</summary>
    public string? Text(MenuRow row, MenuColumn column)
    {
        var text = Cell(row, column)?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (text.Length <= (column == MenuColumn.Code ? LongestCode : LongestName)) return text;
        Add(row, column, MenuProblemKind.TooLong);
        return null;
    }

    /// <summary>The price in a cell, or null if it is empty or no price.</summary>
    public decimal? Price(MenuRow row)
    {
        if (row.Price?.Trim() is not { Length: > 0 } text) return null;
        if (decimal.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var price) && Prices.IsPrice(price)) return price;
        Add(row, MenuColumn.Price, MenuProblemKind.NotPrice);
        return null;
    }

    /// <summary>What all rows of a dish say in a column. The first one that says something counts, and the others have to agree.</summary>
    public string? Shared(IReadOnlyList<MenuRow> rows, MenuColumn column)
    {
        var (first, found) = ((MenuRow?)null, (string?)null);
        foreach (var row in rows)
        {
            if (Text(row, column) is not { } text) continue;
            if (first is null) (first, found) = (row, text);
            else if (!Names.AreSame(text, found!)) Add(row, column, MenuProblemKind.Differs, first);
        }

        return found;
    }

    /// <summary>The same for a cell with yes or no.</summary>
    public bool? SharedAnswer(IReadOnlyList<MenuRow> rows, MenuColumn column)
    {
        var (first, found) = ((MenuRow?)null, (bool?)null);
        foreach (var row in rows)
        {
            if (Cell(row, column)?.Trim() is not { Length: > 0 } text) continue;
            var isYes = Yes.Contains(text, StringComparer.OrdinalIgnoreCase);
            if (!isYes && !No.Contains(text, StringComparer.OrdinalIgnoreCase)) Add(row, column, MenuProblemKind.NotYesOrNo);
            else if (first is null) (first, found) = (row, isYes);
            else if (isYes != found) Add(row, column, MenuProblemKind.Differs, first);
        }

        return found;
    }

    /// <summary>Whether somebody wrote anything into a cell.</summary>
    public static bool IsEmpty(MenuRow row, MenuColumn column) => string.IsNullOrWhiteSpace(Cell(row, column));

    private static string? Cell(MenuRow row, MenuColumn column) => column switch
    {
        MenuColumn.Category => row.Category,
        MenuColumn.CategorySecondName => row.CategorySecondName,
        MenuColumn.Code => row.Code,
        MenuColumn.Name => row.Name,
        MenuColumn.SecondName => row.SecondName,
        MenuColumn.Size => row.Size,
        MenuColumn.Price => row.Price,
        MenuColumn.TaxCategory => row.TaxCategory,
        MenuColumn.IncludesTax => row.IncludesTax,
        _ => row.IsActive,
    };
}
