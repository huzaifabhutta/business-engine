using System.Globalization;
using System.Text.Json;
using App.Desk.Words;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;

namespace App.Desk.Reports;

/// <summary>Writes the cells of a report as people read them.</summary>
/// <param name="words">All words.</param>
/// <param name="names">Who works here or did before.</param>
internal sealed class ReportCells(DeskWords words, IReadOnlyList<StaffName> names)
{
    // These hold IDs, which mean nothing to a person.
    private static readonly string[] Hidden = ["SiteId", "VariantId"];

    public (IReadOnlyList<(string Title, bool IsNumber)> Columns, IReadOnlyList<IReadOnlyList<string>> Rows, IReadOnlyList<string> Totals) Write(ReportTable table)
    {
        var shown = table.Columns.Select((column, i) => (Column: column, Index: i)).Where(c => !Hidden.Contains(c.Column.Name)).ToArray();
        return (
            [.. shown.Select(c => (words.Find($"column.{c.Column.Name}") ?? c.Column.Name, c.Column.Kind is ColumnKind.Money or ColumnKind.Quantity or ColumnKind.Percent or ColumnKind.Minutes))],
            [.. table.Rows.Select(row => (IReadOnlyList<string>)[.. shown.Select(c => WriteCell(row[c.Index], c.Column))])],
            table.Rows.Count < 2 ? [] : [.. shown.Select((c, i) => WriteTotal(table, c.Column, c.Index) ?? (i == 0 ? words["pay.total"] : string.Empty))]);
    }

    private string? WriteTotal(ReportTable table, ReportColumn column, int index)
    {
        // One bill can have several items, so their numbers of bills say nothing together.
        if (column.Kind is not (ColumnKind.Money or ColumnKind.Quantity) || column.Name == "OnBills") return null;
        var sum = table.Rows.Sum(r => Text(r[index]) is { } text ? Number(text) : 0);
        return column.Kind == ColumnKind.Money ? words.Rupees(sum) : DeskWords.Count(sum);
    }

    private string WriteCell(object? value, ReportColumn column)
    {
        if (Text(value) is not { } text) return "–";
        return column.Kind switch
        {
            ColumnKind.Money => words.Rupees(Number(text)),
            ColumnKind.Quantity => DeskWords.Count(Number(text)),
            ColumnKind.Percent => $"{DeskWords.Count(Number(text))}%",
            ColumnKind.Minutes => words["minutes", ("count", DeskWords.Count(Number(text)))],
            ColumnKind.Date => DeskWords.Day(DateOnly.Parse(text, CultureInfo.InvariantCulture)),
            ColumnKind.Person => names.FirstOrDefault(s => Guid.TryParse(text, out var id) && s.UserId == id)?.Name ?? "–",
            _ => column.Name switch
            {
                "PaymentMethod" => words[$"method.{text.Split('.')[1]}"],
                "Weekday" => words[$"weekday.{text}"],
                "Exception" => words[$"exception.{text}"],
                "Channel" => words.Find(text) ?? text,
                _ => text,
            },
        };
    }

    private static string? Text(object? value) => value switch
    {
        null or JsonElement { ValueKind: JsonValueKind.Null } => null,
        JsonElement element => element.ToString(),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture),
    };

    private static decimal Number(string text) => decimal.Parse(text, NumberStyles.Number, CultureInfo.InvariantCulture);
}
