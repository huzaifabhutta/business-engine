using Engine.Core.Amounts;

namespace Engine.Core.Settlements;

/// <summary>
/// Compares payments with the money received: first the decisions of people, then the reference, then amount and date.
/// Without a decision, two are only matched when neither has another possibility.
/// </summary>
public static class SettlementMatcher
{
    /// <summary>For so many days after a payment, its money is looked for.</summary>
    public const int Reach = 30;

    /// <summary>
    /// How many days before and after a period have to be read as well. The state of a payment depends on its neighbours, and
    /// theirs on others: the rule works in 3 rounds, and each looks <see cref="Reach"/> days further.
    /// </summary>
    public const int Neighbourhood = 4 * Reach;

    // Shorter ends are the same by chance too often.
    private const int ShortestEnd = 4;

    /// <summary>Compares the payments of one method with the money received for it.</summary>
    /// <param name="payments">The payments.</param>
    /// <param name="received">The money received.</param>
    /// <param name="terms">The terms of the method, in any order. A later one replaces an earlier one from its first day.</param>
    /// <param name="decisions">What people decided, the oldest first.</param>
    /// <param name="today">The business date.</param>
    /// <returns>What became of each of them.</returns>
    public static SettlementResult Match(
        IReadOnlyList<ExpectedPayment> payments, IReadOnlyList<ReceivedMoney> received, IReadOnlyList<SettlementTerms> terms,
        IReadOnlyList<MatchDecision> decisions, DateOnly today)
    {
        var decided = Decided.From(decisions);
        SettlementTerms[] newestFirst = [.. terms.OrderByDescending(t => t.StartsOn), SettlementTerms.Usual];
        var sales = payments.Select(p => new Sale(p, newestFirst.First(t => t.StartsOn <= p.Date))).ToList();
        var pairs = decided.Pairs.ToDictionary(p => p.Key, p => (Payment: p.Value, Reason: MatchReason.Person));
        var taken = decided.Pairs.Values.ToHashSet();
        var open = received.Where(m => !pairs.ContainsKey(m.SettlementId) && !decided.Aside.Contains(m.SettlementId)).ToHashSet();
        var candidates = new Dictionary<Guid, IReadOnlyList<PaymentKey>>();

        MatchByReference((money, sale) => money == sale, reference => reference);
        MatchByReference(IsEndOf, reference => reference.Length < ShortestEnd ? null : reference[^ShortestEnd..]);
        MatchByAmount();

        var moneyOf = pairs.ToDictionary(p => p.Value.Payment, p => (SettlementId: p.Key, p.Value.Reason));
        return new SettlementResult([.. sales.Select(OutcomeOf)], [.. received.Select(MoneyOutcomeOf)]);

        // What has the same reference belongs together. If the amount says something else, a person has to look.
        void MatchByReference(Func<string, string, bool> isSame, Func<string, string?> indexOf)
        {
            var byReference = FreeSales().Where(s => s.Reference is not null).ToLookup(s => indexOf(s.Reference!));
            var links = open.ToDictionary(m => m, m => Normalise(m.Reference) is { } reference && indexOf(reference) is { } index
                ? byReference[index].Where(s => isSame(reference, s.Reference!) && IsWithin(m, s, Reach)).ToList()
                : []);
            MatchPairs(links.SelectMany(l => l.Value.Where(s => s.Accepts(l.Key)).Select(s => (l.Key, s))), MatchReason.Reference);

            foreach (var (money, linked) in links.Where(l => !pairs.ContainsKey(l.Key.SettlementId)))
            {
                var left = linked.Where(s => !taken.Contains(s.Key)).ToList();
                if (left.Count == 0) continue;
                candidates[money.SettlementId] = [.. left.Select(s => s.Key)];
                open.Remove(money);
                foreach (var sale in left) sale.IsLeftForPerson = true;
            }
        }

        void MatchByAmount()
        {
            var links = LinksByAmount((money, sale) => IsWithin(money, sale, sale.Terms.NormalDays) && !sale.IsLeftForPerson).ToList();
            MatchPairs(links, MatchReason.AmountAndDate, l => l.Sale.Reference is null || Normalise(l.Money.Reference) is null);
            foreach (var choice in LinksByAmount((money, sale) => IsWithin(money, sale, Reach)).GroupBy(l => l.Money.SettlementId, l => l.Sale.Key))
                candidates[choice.Key] = [.. choice];
        }

        IEnumerable<(ReceivedMoney Money, Sale Sale)> LinksByAmount(Func<ReceivedMoney, Sale, bool> isPossible)
        {
            var byAmount = FreeSales().SelectMany(s => s.Accepted.Select(a => (Amount: a, Sale: s))).ToLookup(s => s.Amount, s => s.Sale);
            return open.SelectMany(m => byAmount[m.Amount].Where(s => isPossible(m, s)).Select(s => (m, s)));
        }

        // Counts all links before it uses any. Otherwise the order of the input would decide.
        void MatchPairs(IEnumerable<(ReceivedMoney Money, Sale Sale)> links, MatchReason reason, Func<(ReceivedMoney Money, Sale Sale), bool>? isProof = null)
        {
            var all = links.ToList();
            var ofMoney = all.CountBy(l => l.Money.SettlementId).ToDictionary();
            var ofSale = all.CountBy(l => l.Sale.Key).ToDictionary();
            foreach (var link in all.Where(l => ofMoney[l.Money.SettlementId] == 1 && ofSale[l.Sale.Key] == 1 && isProof?.Invoke(l) != false))
            {
                pairs.Add(link.Money.SettlementId, (link.Sale.Key, reason));
                taken.Add(link.Sale.Key);
                open.Remove(link.Money);
            }
        }

        bool IsWithin(ReceivedMoney money, Sale sale, int days) =>
            money.Date >= sale.Payment.Date && money.Date <= sale.Payment.Date.AddDays(days) && !decided.Undone.Contains((money.SettlementId, sale.Key));

        IEnumerable<Sale> FreeSales() => sales.Where(s => !taken.Contains(s.Key));

        PaymentOutcome OutcomeOf(Sale sale) => moneyOf.TryGetValue(sale.Key, out var match)
            ? new PaymentOutcome(sale.Payment, SettlementStatus.Matched, match.SettlementId, match.Reason)
            : new PaymentOutcome(sale.Payment, today > sale.Payment.Date.AddDays(sale.Terms.NormalDays) ? SettlementStatus.Missing : SettlementStatus.Waiting, null, null);

        MoneyOutcome MoneyOutcomeOf(ReceivedMoney money)
        {
            if (pairs.TryGetValue(money.SettlementId, out var match)) return new MoneyOutcome(money, SettlementStatus.Matched, match.Payment, match.Reason, []);
            var status = decided.Aside.Contains(money.SettlementId) ? SettlementStatus.SetAside : SettlementStatus.Unknown;
            return new MoneyOutcome(money, status, null, null, candidates.GetValueOrDefault(money.SettlementId) ?? []);
        }
    }

    /// <summary>Only letters and digits count, because everyone writes the rest differently.</summary>
    /// <param name="reference">As it was written.</param>
    /// <returns>Null when nothing is left.</returns>
    public static string? Normalise(string? reference)
    {
        var letters = string.Concat((reference ?? string.Empty).Where(char.IsLetterOrDigit)).ToUpperInvariant();
        return letters.Length == 0 ? null : letters;
    }

    private static bool IsEndOf(string one, string other) =>
        one.EndsWith(other, StringComparison.Ordinal) || other.EndsWith(one, StringComparison.Ordinal);

    private sealed class Sale(ExpectedPayment payment, SettlementTerms terms)
    {
        public ExpectedPayment Payment => payment;

        public SettlementTerms Terms => terms;

        public PaymentKey Key => payment.Key;

        public string? Reference { get; } = Normalise(payment.Reference);

        public IReadOnlyCollection<Money> Accepted { get; } = terms.AcceptedFor(payment.Amount);

        // Money with its reference has arrived, but with another amount.
        public bool IsLeftForPerson { get; set; }

        public bool Accepts(ReceivedMoney money) => Accepted.Contains(money.Amount);
    }

    /// <summary>What is left of all decisions, when each one replaces what it contradicts.</summary>
    private sealed record Decided(Dictionary<Guid, PaymentKey> Pairs, HashSet<(Guid SettlementId, PaymentKey Payment)> Undone, HashSet<Guid> Aside)
    {
        public static Decided From(IEnumerable<MatchDecision> decisions)
        {
            var decided = new Decided([], [], []);
            foreach (var decision in decisions) decided.Add(decision);
            return decided;
        }

        private void Add(MatchDecision decision)
        {
            var money = decision.SettlementId;
            if (decision.Action == MatchAction.BringBack)
            {
                Aside.Remove(money);
                return;
            }

            if (decision.Action == MatchAction.SetAside)
            {
                Pairs.Remove(money);
                Aside.Add(money);
                return;
            }

            var payment = decision.Payment!.Value;
            foreach (var other in Pairs.Where(p => p.Value == payment).Select(p => p.Key).ToList()) Pairs.Remove(other);
            if (decision.Action == MatchAction.Undo)
            {
                Undone.Add((money, payment));
                return;
            }

            Aside.Remove(money);
            Undone.Remove((money, payment));
            Pairs[money] = payment;
        }
    }
}
