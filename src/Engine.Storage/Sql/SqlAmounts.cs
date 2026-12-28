using Engine.Core.Amounts;
using Engine.Core.Taxes;

namespace Engine.Storage.Sql;

/// <summary>Exact numbers as whole numbers, because SQLite cannot add up decimals exactly.</summary>
internal static class SqlAmounts
{
    /// <summary>Adds a column up. PostgreSQL gives sums a larger type, which is brought back here.</summary>
    public static string Sum(string column) => $"CAST(COALESCE(SUM({column}), 0) AS BIGINT)";

    public static long ToPaisa(Money money) => (long)(money.Amount * 100m);

    public static Money ToMoney(long paisa) => new(paisa / 100m);

    public static long ToThousandths(Quantity quantity) => (long)(quantity.Value * 1000m);

    public static Quantity ToQuantity(long thousandths) => new(thousandths / 1000m);

    public static long ToHundredths(TaxRate rate) => (long)(rate.Percent * 100m);

    public static TaxRate ToRate(long hundredths) => new(hundredths / 100m);
}
