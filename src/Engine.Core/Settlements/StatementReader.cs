using System.Globalization;
using System.Text;
using Engine.Core.Amounts;
using Engine.Core.Refusals;

namespace Engine.Core.Settlements;

/// <summary>Reads statements of banks, wallets and card companies that were saved as text with columns (CSV).</summary>
public static class StatementReader
{
    /// <summary>A reference is cut after so many characters.</summary>
    public const int LongestReference = 60;

    // Some statements begin with the name of the bank and the account.
    private const int LinesBeforeHeadings = 30;

    private static readonly char[] Separators = [',', ';', '\t', '|'];
    private static readonly string[] DateNames = ["date"];
    private static readonly string[] AmountNames = ["net amount", "credit", "settled", "received", "deposit", "amount"];
    private static readonly string[] ReferenceNames = ["rrn", "reference", "ref", "transaction id", "trx id", "txn id", "transaction no", "stan"];

    // The first two parts of numbers follow the order that the person chose.
    private static readonly string[] SureFormats =
        ["yyyy-M-d", "yyyyMMdd", "d-MMM-yyyy", "d-MMMM-yyyy", "d-MMM-yy", "MMM-d-yyyy", "MMMM-d-yyyy"];

    private static readonly string[] DayFirstFormats = [.. SureFormats, "d-M-yyyy", "d-M-yy"];
    private static readonly string[] MonthFirstFormats = [.. SureFormats, "M-d-yyyy", "M-d-yy"];

    /// <summary>Finds the headings and guesses what the columns are.</summary>
    /// <param name="text">The whole file.</param>
    /// <returns>The guess.</returns>
    public static StatementGuess Guess(string text)
    {
        foreach (var separator in Separators)
        {
            var rows = ReadRows(text, separator).Take(LinesBeforeHeadings).ToList();
            foreach (var (number, cells) in rows.Where(r => r.Cells.Count > 1))
            {
                var layout = new StatementLayout(separator, Find(cells, DateNames), Find(cells, AmountNames), Find(cells, ReferenceNames), DateOrder.DayFirst);
                if (layout is { DateColumn: not null, AmountColumn: not null }) return new StatementGuess(number, cells, layout);
            }
        }

        foreach (var separator in Separators)
        {
            if (ReadRows(text, separator).Take(LinesBeforeHeadings).FirstOrDefault(r => r.Cells.Count > 1) is { Cells: { } cells, Number: var number })
                return new StatementGuess(number, cells, new StatementLayout(separator, null, null, null, DateOrder.DayFirst));
        }

        throw new RefusedException("statement.unreadable", "No columns were found in this file. Please save it as CSV.");
    }

    /// <summary>Reads all lines after the headings.</summary>
    /// <param name="text">The whole file.</param>
    /// <param name="layout">Where to find what.</param>
    /// <param name="today">Money cannot have arrived later than this.</param>
    /// <returns>The lines, and those that could not be read.</returns>
    public static Statement Read(string text, StatementLayout layout, DateOnly today)
    {
        if (layout.DateColumn is not { } dateColumn || layout.AmountColumn is not { } amountColumn)
            throw new RefusedException("statement.columns-missing", "Please choose the columns with the date and the amount.");

        var headings = Guess(text).HeadingLine;
        var (lines, problems, withoutAmount) = (new List<StatementLine>(), new List<ProblemLine>(), 0);
        foreach (var (number, cells) in ReadRows(text, layout.Separator).Where(r => r.Number > headings))
        {
            var amountText = Cell(amountColumn);
            var amount = ReadAmount(amountText);
            if (amountText.Length == 0 && Cell(dateColumn).Length > 0 || amount == Money.Zero) withoutAmount++;
            else if (ReadDate(Cell(dateColumn), layout.DateOrder) is not { } date) problems.Add(new(number, StatementProblem.DateUnclear));
            else if (date > today) problems.Add(new(number, StatementProblem.DateInFuture));
            else if (amount is null) problems.Add(new(number, StatementProblem.AmountUnclear));
            else if (IsDamaged(Cell(layout.ReferenceColumn))) problems.Add(new(number, StatementProblem.ReferenceDamaged));
            else lines.Add(new StatementLine(date, amount.Value, Shorten(Cell(layout.ReferenceColumn))));

            string Cell(int? column) => column < cells.Count ? cells[column.Value] : string.Empty;
        }

        return new Statement(lines, problems, withoutAmount);
    }

    private static int? Find(IReadOnlyList<string> headings, string[] names)
    {
        foreach (var name in names)
        {
            // Whole words only, because "stan" is also in "outstanding".
            var column = headings.ToList().FindIndex(h =>
                $" {string.Concat(h.Select(c => char.IsLetterOrDigit(c) ? c : ' '))} ".Contains($" {name} ", StringComparison.OrdinalIgnoreCase));
            if (column >= 0) return column;
        }

        return null;
    }

    private static DateOnly? ReadDate(string text, DateOrder order)
    {
        // The time of the day does not matter, and every sign between the parts means the same.
        var parts = text.Replace('T', ' ').Split([' ', ',', '/', '.', '-'], StringSplitOptions.RemoveEmptyEntries).TakeWhile(p => !p.Contains(':', StringComparison.Ordinal)).ToList();
        var date = parts is [{ Length: 8 }, ..] ? parts[0] : string.Join('-', parts.Take(3));
        return DateOnly.TryParseExact(
            date, order == DateOrder.DayFirst ? DayFirstFormats : MonthFirstFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var found) ? found : null;
    }

    private static Money? ReadAmount(string text)
    {
        var amount = text.ToUpperInvariant();
        var isTaken = amount.EndsWith("DR", StringComparison.Ordinal);
        foreach (var word in (string[])["PKR", "RS.", "RS", "CR", "DR"]) amount = amount.Replace(word, string.Empty, StringComparison.Ordinal);
        const NumberStyles Styles = NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint | NumberStyles.AllowParentheses
            | NumberStyles.AllowLeadingSign | NumberStyles.AllowTrailingSign | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;
        if (!decimal.TryParse(amount.Trim(), Styles, CultureInfo.InvariantCulture, out var value)) return null;
        if (Math.Abs(value) > Money.Limit || decimal.Round(value, 2) != value) return null;
        return new Money(isTaken ? -value : value);
    }

    private static bool IsDamaged(string reference) =>
        reference.Contains("E+", StringComparison.OrdinalIgnoreCase) && decimal.TryParse(reference, NumberStyles.Float, CultureInfo.InvariantCulture, out _);

    private static string? Shorten(string reference) =>
        reference.Length == 0 ? null : reference.Length > LongestReference ? reference[..LongestReference] : reference;

    /// <summary>Splits the file into cells. A cell in quotes can contain separators and line ends.</summary>
    private static List<(int Number, IReadOnlyList<string> Cells)> ReadRows(string text, char separator)
    {
        var rows = new List<(int Number, IReadOnlyList<string> Cells)>();
        var (cells, cell, isQuoted, line, firstLine, quotedLine) = (new List<string>(), new StringBuilder(), false, 1, 1, 1);
        for (var i = text.StartsWith('\uFEFF') ? 1 : 0; i <= text.Length; i++)
        {
            var sign = i < text.Length ? text[i] : '\n';
            if (isQuoted && i < text.Length)
            {
                if (sign == '\n') line++;
                if (sign != '"') cell.Append(sign);
                else if (i + 1 < text.Length && text[i + 1] == '"') cell.Append(text[++i]);
                else isQuoted = false;
            }
            else if (sign == '"' && string.IsNullOrWhiteSpace(cell.ToString()))
            {
                isQuoted = true;
                quotedLine = line;
            }
            else if (sign == separator || sign == '\n')
            {
                cells.Add(cell.ToString().Trim());
                cell.Clear();
                if (sign == separator) continue;
                if (cells.Any(c => c.Length > 0)) rows.Add((firstLine, cells));
                cells = [];
                firstLine = ++line;
            }
            else
            {
                cell.Append(sign);
            }
        }

        // Everything after it would be missing, and nobody would notice.
        if (isQuoted) throw new RefusedException("statement.quote-open", $"A quotation mark in line {quotedLine} is never closed.");
        return rows;
    }
}
