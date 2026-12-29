using Engine.Core.Settlements;

namespace Engine.Core.Tests.Settlements;

public sealed class StatementReaderTests
{
    private static readonly DateOnly Today = new(2026, 9, 30);

    [Fact]
    public void Lines_are_read_with_date_amount_and_reference()
    {
        var statement = Read(
            """
            Date,Description,Reference,Amount
            21/09/2026,"POS, Main Branch",AB-1001,"1,000.00"
            22/09/2026,Refund,AB-1002,-250.50
            """,
            new(',', 0, 3, 2, DateOrder.DayFirst));
        Assert.Equal(["2026-09-21 1000.00 AB-1001", "2026-09-22 -250.50 AB-1002"], Texts(statement));
        Assert.Empty(statement.Problems);
    }

    [Theory]
    [InlineData("21/09/2026", "2026-09-21")]
    [InlineData("1/9/2026", "2026-09-01")]
    [InlineData("21-09-2026 14:33:05", "2026-09-21")]
    [InlineData("21.09.26", "2026-09-21")]
    [InlineData("2026-09-21", "2026-09-21")]
    [InlineData("2026-09-21T23:59:59", "2026-09-21")]
    [InlineData("21-Sep-2026", "2026-09-21")]
    [InlineData("21 September 2026 02:33 PM", "2026-09-21")]
    [InlineData("Sep 21, 2026", "2026-09-21")]
    [InlineData("20260921", "2026-09-21")]
    public void Dates_are_read_as_statements_write_them(string text, string date) => Assert.Equal(date, Iso(One(text, "5").Date));

    [Fact]
    public void The_month_comes_first_only_when_the_person_says_so()
    {
        Assert.Equal("2026-02-09", Iso(One("09/02/2026", "5").Date));
        Assert.Equal("2026-09-02", Iso(One("09/02/2026", "5", DateOrder.MonthFirst).Date));
    }

    [Theory]
    [InlineData("1,234.50", 1234.50)]
    [InlineData("12,34,567", 1234567)]
    [InlineData("Rs. 1,234.5", 1234.5)]
    [InlineData("PKR 500", 500)]
    [InlineData("500.00 CR", 500)]
    [InlineData("500.00 DR", -500)]
    [InlineData("(500.00)", -500)]
    [InlineData("-500", -500)]
    [InlineData("500-", -500)]
    [InlineData("+500", 500)]
    [InlineData("\u00a0500.00\u00a0", 500)]
    public void Amounts_are_read_as_statements_write_them(string text, decimal amount) => Assert.Equal(amount, One("21/09/2026", text).Amount.Amount);

    [Theory]
    [InlineData("31/02/2026", "5", StatementProblem.DateUnclear)]
    [InlineData("yesterday", "5", StatementProblem.DateUnclear)]
    [InlineData("", "5", StatementProblem.DateUnclear)]
    [InlineData("02/10/2026", "5", StatementProblem.DateInFuture)]
    [InlineData("21/09/2026", "five", StatementProblem.AmountUnclear)]
    [InlineData("21/09/2026", "1.234,50", StatementProblem.AmountUnclear)]
    [InlineData("21/09/2026", "5.005", StatementProblem.AmountUnclear)]
    [InlineData("21/09/2026", "9999999999999999", StatementProblem.AmountUnclear)]
    [InlineData("21/09/2026", "4.5E+3", StatementProblem.AmountUnclear)]
    public void A_line_that_cannot_be_read_is_named_with_its_number(string date, string amount, StatementProblem problem)
    {
        var statement = Read($"Date;Amount\n20/09/2026;1\n{date};{amount}\n", new(';', 0, 1, null, DateOrder.DayFirst));
        Assert.Single(statement.Lines);
        Assert.Equal((3, problem), (Assert.Single(statement.Problems).Number, statement.Problems[0].Problem));
    }

    [Fact]
    public void Lines_without_an_amount_are_counted_but_are_no_problem()
    {
        // Money that went out has its own column in most statements.
        var statement = Read("Date,Out,In\n21/09/2026,700,\n21/09/2026,,0.00\n21/09/2026,,300\n\n  \n", new(',', 0, 2, null, DateOrder.DayFirst));
        Assert.Equal((1, 2, 0), (statement.Lines.Count, statement.WithoutAmount, statement.Problems.Count));
    }

    [Fact]
    public void Lines_before_the_headings_are_skipped()
    {
        const string text = "Sample Bank Limited\nAccount,000-000\n\nTxn Date,Narration,Credit,RRN\n21/09/2026,x,500,778899\n";
        var guess = StatementReader.Guess(text);
        Assert.Equal(4, guess.HeadingLine);
        Assert.Equal(["Txn Date", "Narration", "Credit", "RRN"], guess.Headings);
        Assert.Equal((0, 2, 3), (guess.Layout.DateColumn, guess.Layout.AmountColumn, guess.Layout.ReferenceColumn));
        Assert.Equal(["2026-09-21 500.00 778899"], Texts(Read(text, guess.Layout)));
    }

    [Theory]
    [InlineData("Date,Amount,Ref\n", ',')]
    [InlineData("Date;Amount;Ref\n", ';')]
    [InlineData("Date\tAmount\tRef\n", '\t')]
    [InlineData("Date|Amount|Ref\n", '|')]
    public void The_separator_is_found_in_the_headings(string text, char separator) =>
        Assert.Equal(separator, StatementReader.Guess(text + $"21/09/2026{separator}5{separator}1\n").Layout.Separator);

    [Fact]
    public void Columns_that_cannot_be_guessed_are_left_open()
    {
        var guess = StatementReader.Guess("aa,bb\n1,2\n");
        Assert.Equal((null, null, null), (guess.Layout.DateColumn, guess.Layout.AmountColumn, guess.Layout.ReferenceColumn));
        Refused.With("statement.columns-missing", () => Read("aa,bb\n1,2\n", guess.Layout));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n \n")]
    [InlineData("only words\nand no columns\n")]
    public void A_file_without_columns_is_refused(string text) => Refused.With("statement.unreadable", () => StatementReader.Guess(text));

    [Fact]
    public void Quotes_line_ends_and_the_mark_at_the_start_are_understood()
    {
        const string text = "\uFEFFDate,Note,Amount,Reference\r\n21/09/2026,\"two\r\nlines, \"\"quoted\"\"\",500,\"حوالہ \"\"۱۲۳\"\"\"\r\n22/09/2026,x,abc,1\r\n";
        var guess = StatementReader.Guess(text);
        Assert.Equal("Date", guess.Headings[0]);
        var statement = Read(text, guess.Layout);
        Assert.Equal(["2026-09-21 500.00 حوالہ \"۱۲۳\""], Texts(statement));
        Assert.Equal(4, Assert.Single(statement.Problems).Number);
    }

    [Fact]
    public void A_quotation_mark_that_is_never_closed_does_not_swallow_the_rest()
    {
        var message = Refused.With("statement.quote-open", () => Read("Date,Amount\n21/09/2026,5\n21/09/2026,\"6\n21/09/2026,7\n", new(',', 0, 1, null, DateOrder.DayFirst)));
        Assert.Equal("A quotation mark in line 3 is never closed.", message);
    }

    [Fact]
    public void Only_whole_words_in_the_headings_name_a_column() =>
        Assert.Equal(new(',', 2, 3, 4, DateOrder.DayFirst), StatementReader.Guess("Updated,Outstanding,Date.,Credit(PKR),Trx-Id").Layout);

    [Fact]
    public void A_line_with_too_few_columns_is_named() =>
        Assert.Equal(StatementProblem.DateUnclear, Assert.Single(Read("Note,Amount,Date\n21/09/2026\n", new(',', 2, 1, null, DateOrder.DayFirst)).Problems).Problem);

    [Fact]
    public void A_long_reference_is_cut_and_a_number_written_by_a_spreadsheet_is_named()
    {
        // A spreadsheet turns long numbers into 1.23457E+11, and then many references look the same.
        var statement = Read($"Date,Amount,Ref\n21/09/2026,5,1.23457E+11\n21/09/2026,6,{new string('7', 200)}\n", new(',', 0, 1, 2, DateOrder.DayFirst));
        Assert.Equal((2, StatementProblem.ReferenceDamaged), (Assert.Single(statement.Problems).Number, statement.Problems[0].Problem));
        Assert.Equal(StatementReader.LongestReference, Assert.Single(statement.Lines).Reference!.Length);
    }

    [Fact]
    public void The_language_of_the_computer_does_not_matter()
    {
        var before = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new("ur-PK");
            Assert.Equal(("2026-09-21", 1234.5m), (Iso(One("21-Sep-2026", "1,234.50").Date), One("21/09/2026", "1,234.50").Amount.Amount));
            System.Globalization.CultureInfo.CurrentCulture = new("de-DE");
            Assert.Equal(1234.5m, One("21/09/2026", "1,234.50").Amount.Amount);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = before;
        }
    }

    private static Statement Read(string text, StatementLayout layout) => StatementReader.Read(text, layout, Today);

    private static StatementLine One(string date, string amount, DateOrder order = DateOrder.DayFirst)
    {
        var statement = Read($"Date|Amount\n{date}|{amount}\n", new('|', 0, 1, null, order));
        Assert.Empty(statement.Problems);
        return Assert.Single(statement.Lines);
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static IEnumerable<string> Texts(Statement statement) => statement.Lines.Select(l => $"{Iso(l.Date)} {l.Amount} {l.Reference}");
}
