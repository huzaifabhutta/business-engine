using App.Desk.Words;

namespace App.Desk.Payments;

/// <summary>A discount on a whole bill, as someone typed it.</summary>
/// <param name="IsPercent">Whether the value is percent, and not rupees.</param>
/// <param name="Value">What was typed.</param>
internal sealed record DiscountChoice(bool IsPercent, decimal Value)
{
    /// <summary>The amount in rupees, or null if it is not possible for this bill.</summary>
    public decimal? AmountOf(decimal subtotal)
    {
        var amount = IsPercent ? decimal.Round(subtotal * Value / 100, 2, MidpointRounding.AwayFromZero) : Value;
        return amount > 0 && amount <= subtotal ? amount : null;
    }

    /// <summary>What a bill calls it. Between Urdu words, the number still stands before its sign.</summary>
    public string NameIn(DeskWords words)
    {
        if (!IsPercent) return words["discount"];
        var percent = $"{DeskWords.Count(Value)}%";
        return $"{words["discount"]} {(words.IsRightToLeft ? $"\u2066{percent}\u2069" : percent)}";
    }
}
