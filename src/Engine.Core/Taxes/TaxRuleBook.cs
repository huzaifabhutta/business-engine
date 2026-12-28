using Engine.Core.Refusals;

namespace Engine.Core.Taxes;

/// <summary>Finds tax rates. A rate that is missing is refused, never guessed.</summary>
public sealed class TaxRuleBook
{
    private readonly ILookup<(string AuthorityCode, string Category), TaxRule> _rules;

    /// <summary>Creates a rule book. Refuses rules that contradict each other.</summary>
    /// <param name="rules">All rules, past and future.</param>
    public TaxRuleBook(IEnumerable<TaxRule> rules)
    {
        var all = rules.ToArray();
        var conflict = all.GroupBy(r => (r.AuthorityCode, r.Category, r.PaymentKind, r.StartsOn)).FirstOrDefault(g => g.Count() > 1);
        if (conflict is not null)
        {
            var (authority, category, kind, date) = conflict.Key;
            throw new RefusedException("tax.rules-conflict", $"There are two rates for {Describe(authority, category, kind, date)}.");
        }

        _rules = all.ToLookup(r => (r.AuthorityCode, r.Category));
    }

    /// <summary>
    /// Finds the newest rate that has started. On the same date, a rate for this payment kind goes before a general one.
    /// </summary>
    /// <param name="authorityCode">The authority.</param>
    /// <param name="category">The tax category.</param>
    /// <param name="paymentKind">How the whole bill is paid.</param>
    /// <param name="date">The business date.</param>
    /// <param name="mode">In live mode, a rate must be confirmed.</param>
    /// <returns>The rate.</returns>
    public TaxRate RateFor(string authorityCode, string category, PaymentKind paymentKind, DateOnly date, OperatingMode mode)
    {
        var rule = _rules[(authorityCode, category)]
            .Where(r => r.StartsOn <= date && (r.PaymentKind is null || r.PaymentKind == paymentKind))
            .MaxBy(r => (r.StartsOn, r.PaymentKind is not null));

        if (rule is null)
        {
            throw new RefusedException(
                "tax.rate-missing", $"No tax rate is set for {Describe(authorityCode, category, paymentKind, date)}.");
        }

        if (mode == OperatingMode.Live && rule.Confirmation is null)
        {
            throw new RefusedException(
                "tax.rate-unconfirmed",
                $"The tax rate of {rule.Rate} for {Describe(authorityCode, category, paymentKind, date)} is not confirmed yet.");
        }

        return rule.Rate;
    }

    private static string Describe(string authorityCode, string category, PaymentKind? kind, DateOnly date) =>
        FormattableString.Invariant($"{authorityCode}, category '{category}', {kind?.ToString() ?? "any"} payment, on {date:yyyy-MM-dd}");
}
