using Engine.Core.Amounts;
using Engine.Core.Settlements;

namespace Engine.Core.Tests.Settlements;

public sealed class SettlementMatcherTests
{
    private static readonly DateOnly Today = new(2026, 9, 30);
    private static readonly SettlementTerms Terms = new(DateOnly.MinValue, 1.5m, new Money(5), 3);
    private readonly List<ExpectedPayment> _payments = [];
    private readonly List<ReceivedMoney> _received = [];
    private readonly List<MatchDecision> _decisions = [];

    [Fact]
    public void Money_is_matched_waiting_missing_or_unknown()
    {
        var full = Pay(1000, 20, "AB-1001");
        var lessFee = Pay(2000, 20, "AB-1002");
        var waiting = Pay(300, 27);
        var missing = Pay(400, 26);
        var first = Receive(1000, 21, "AB1001");
        var second = Receive(1965, 21, "ab 1002");
        var unknown = Receive(77, 21, "ZZ-9");

        var result = Match();
        Assert.Equal((SettlementStatus.Matched, first), Of(result, full));
        Assert.Equal((SettlementStatus.Matched, second), Of(result, lessFee));
        Assert.Equal((SettlementStatus.Waiting, null), Of(result, waiting));
        Assert.Equal((SettlementStatus.Missing, null), Of(result, missing));
        Assert.Equal(SettlementStatus.Unknown, Of(result, unknown).Status);
        Assert.Empty(Of(result, unknown).Candidates);
        Assert.Equal((SettlementStatus.Matched, full), (Of(result, first).Status, Of(result, first).Payment));
        Assert.Equal((4, 3), (result.Payments.Count, result.Received.Count));
    }

    [Fact]
    public void Without_a_reference_the_only_payment_with_that_amount_in_the_normal_days_is_matched()
    {
        var first = Pay(500, 10);
        var second = Pay(700, 10, "1234567");
        var other = Pay(900, 10);
        var onTheLastDay = Receive(500, 13);
        var withFee = Receive(684.50m, 10);
        var tooEarly = Receive(900, 9);

        var result = Match();
        Assert.Equal((SettlementStatus.Matched, onTheLastDay), Of(result, first));
        Assert.Equal((SettlementStatus.Matched, withFee), Of(result, second));
        Assert.Equal((SettlementStatus.Missing, null), Of(result, other));
        Assert.Empty(Of(result, tooEarly).Candidates);
        Assert.All(result.Payments.Take(2), p => Assert.Equal(MatchReason.AmountAndDate, p.Reason));
    }

    [Theory]
    [InlineData(13, SettlementStatus.Matched, 0)]
    [InlineData(14, SettlementStatus.Unknown, 1)]
    [InlineData(40, SettlementStatus.Unknown, 1)]
    [InlineData(41, SettlementStatus.Unknown, 0)]
    public void Money_that_comes_later_than_normal_is_left_for_a_person(int day, SettlementStatus status, int candidates)
    {
        Pay(500, 10);
        var money = Of(Match(Receive(500, day)));
        Assert.Equal((status, candidates), (money.Status, money.Candidates.Count));
    }

    [Theory]
    [InlineData(40, SettlementStatus.Matched)]
    [InlineData(41, SettlementStatus.Unknown)]
    public void With_its_reference_late_money_is_matched_up_to_30_days(int day, SettlementStatus status)
    {
        Pay(500, 10, "778899");
        Assert.Equal(status, Of(Match(Receive(500, day, "778899"))).Status);
    }

    [Fact]
    public void Two_equally_possible_payments_are_left_for_a_person()
    {
        var (one, two) = (Pay(500, 10), Pay(500, 11));
        var money = Of(Match(Receive(500, 11)));
        Assert.Equal((SettlementStatus.Unknown, null), (money.Status, money.Payment));
        Assert.Equal([one, two], money.Candidates);
    }

    [Fact]
    public void Two_equally_possible_amounts_received_are_left_for_a_person()
    {
        var payment = Pay(500, 10);
        Receive(500, 11);
        Receive(492.50m - 5m, 12);
        var result = Match();
        Assert.Equal((SettlementStatus.Missing, null), Of(result, payment));
        Assert.All(result.Received, m => Assert.Equal([payment], m.Candidates));
    }

    [Fact]
    public void The_same_reference_twice_is_decided_by_the_amount_or_by_a_person()
    {
        // Some write down the last 4 digits of the card, and guests come back.
        var (small, large) = (Pay(500, 10, "4821"), Pay(800, 10, "4821"));
        var money = Receive(800, 11, "4821");
        Assert.Equal((SettlementStatus.Matched, money), Of(Match(), large));

        Pay(800, 11, "4821");
        var undecided = Of(Match(), money);
        Assert.Equal(SettlementStatus.Unknown, undecided.Status);
        Assert.Equal(3, undecided.Candidates.Count);
        Assert.Contains(small, undecided.Candidates);
    }

    [Fact]
    public void A_reference_can_be_the_end_of_the_other_one()
    {
        var typed = Pay(500, 10, "004821");
        var other = Pay(500, 10, "990011");
        var whole = Receive(500, 11, "TRX-7700004821");
        var result = Match();
        Assert.Equal((SettlementStatus.Matched, whole), Of(result, typed));
        Assert.Equal(MatchReason.Reference, result.Payments[0].Reason);
        Assert.Equal((SettlementStatus.Missing, null), Of(result, other));
    }

    [Fact]
    public void The_whole_reference_comes_before_the_end_of_one()
    {
        var typed = Pay(500, 10, "4821");
        var whole = Pay(500, 10, "774821");
        var money = Receive(500, 11, "774821");
        var result = Match();
        Assert.Equal((SettlementStatus.Matched, money), Of(result, whole));
        Assert.Equal((SettlementStatus.Missing, null), Of(result, typed));
    }

    [Fact]
    public void Three_digits_at_the_end_prove_nothing()
    {
        Pay(500, 10, "821");
        var money = Of(Match(Receive(500, 11, "774821")));
        Assert.Equal((SettlementStatus.Unknown, 1), (money.Status, money.Candidates.Count));
    }

    [Fact]
    public void The_same_reference_with_another_amount_is_left_for_a_person()
    {
        var wrong = Pay(500, 10, "778899");
        var tempting = Pay(450, 10);
        var money = Receive(450, 11, "778899");
        var result = Match();
        Assert.Equal((SettlementStatus.Missing, null), Of(result, wrong));
        Assert.Equal((SettlementStatus.Missing, null), Of(result, tempting));
        Assert.Equal([wrong], Of(result, money).Candidates);
    }

    [Fact]
    public void Different_references_with_the_same_amount_are_left_for_a_person()
    {
        var payment = Pay(500, 10, "111111");
        var money = Of(Match(Receive(500, 11, "999999")));
        Assert.Equal(SettlementStatus.Unknown, money.Status);
        Assert.Equal([payment], money.Candidates);
    }

    [Fact]
    public void Money_paid_back_is_compared_like_money_received()
    {
        var sale = Pay(500, 10);
        var refund = Pay(-500, 10);
        var refundLessFee = Pay(-2000, 10);
        var taken = Receive(-500, 11);
        var takenLessFee = Receive(-1965, 11);
        var result = Match();
        Assert.Equal((SettlementStatus.Missing, null), Of(result, sale));
        Assert.Equal((SettlementStatus.Matched, taken), Of(result, refund));
        Assert.Equal((SettlementStatus.Matched, takenLessFee), Of(result, refundLessFee));
    }

    [Theory]
    [InlineData(333.33, 1.5, 0, 328.33, true)]
    [InlineData(333.33, 1.5, 0, 328.34, true)]
    [InlineData(333.33, 1.5, 0, 328.32, false)]
    [InlineData(333.33, 1.5, 0, 328.35, false)]
    [InlineData(1000, 0, 0, 1000, true)]
    [InlineData(1000, 0, 0, 999.99, false)]
    [InlineData(4, 0, 5, 4, true)]
    [InlineData(4, 0, 5, -1, false)]
    public void A_fee_may_be_rounded_up_or_down_to_the_paisa(decimal paid, decimal percent, decimal fixedFee, decimal received, bool isAccepted)
    {
        var terms = new SettlementTerms(DateOnly.MinValue, percent, new Money(fixedFee), 3);
        Assert.Equal(isAccepted, terms.AcceptedFor(new Money(paid)).Contains(new Money(received)));
    }

    [Fact]
    public void A_new_fee_counts_for_sales_from_its_first_day()
    {
        var (before, after) = (Pay(1000, 14), Pay(1000, 15));
        var (old, recent) = (Receive(980, 15), Receive(970, 16));
        var result = SettlementMatcher.Match(
            _payments, _received, [new(new(2026, 9, 15), 3, Money.Zero, 1), new(DateOnly.MinValue, 2, Money.Zero, 1)], _decisions, Today);
        Assert.Equal((SettlementStatus.Matched, old), Of(result, before));
        Assert.Equal((SettlementStatus.Matched, recent), Of(result, after));
    }

    [Fact]
    public void Without_terms_there_is_no_fee_and_three_normal_days()
    {
        Pay(1000, 26);
        Pay(1000, 27);
        var result = SettlementMatcher.Match(_payments, [], [], [], Today);
        Assert.Equal([SettlementStatus.Missing, SettlementStatus.Waiting], result.Payments.Select(p => p.Status));
    }

    [Fact]
    public void A_person_decides_between_equal_payments_and_the_rule_does_the_rest()
    {
        var (one, two) = (Pay(500, 10), Pay(500, 10));
        var (first, second) = (Receive(500, 11), Receive(500, 11));
        Decide(MatchAction.Match, first, two);
        var result = Match();
        Assert.Equal((SettlementStatus.Matched, first), Of(result, two));
        Assert.Equal((SettlementStatus.Matched, second), Of(result, one));
        Assert.Equal([MatchReason.AmountAndDate, MatchReason.Person], result.Payments.Select(p => p.Reason!.Value));
    }

    [Fact]
    public void A_person_may_match_another_amount()
    {
        var payment = Pay(500, 1, "111111");
        var money = Receive(430, 29, "999999");
        Decide(MatchAction.Match, money, payment);
        Assert.Equal((SettlementStatus.Matched, money), Of(Match(), payment));
    }

    [Fact]
    public void An_undone_match_does_not_come_back_by_itself()
    {
        var payment = Pay(500, 10, "778899");
        var money = Receive(500, 11, "778899");
        Decide(MatchAction.Undo, money, payment);
        var result = Match();
        Assert.Equal((SettlementStatus.Missing, null), Of(result, payment));
        Assert.Equal(SettlementStatus.Unknown, Of(result, money).Status);
        Assert.Empty(Of(result, money).Candidates);

        Decide(MatchAction.Match, money, payment);
        Assert.Equal((SettlementStatus.Matched, money), Of(Match(), payment));
        Decide(MatchAction.Undo, money, payment);
        Assert.Equal((SettlementStatus.Missing, null), Of(Match(), payment));
    }

    [Fact]
    public void After_an_undone_match_another_one_can_be_found()
    {
        var (wrong, right) = (Pay(500, 10), Pay(500, 10));
        var money = Receive(500, 11);
        Decide(MatchAction.Undo, money, wrong);
        Assert.Equal((SettlementStatus.Matched, money), Of(Match(), right));
    }

    [Fact]
    public void Money_that_was_set_aside_is_matched_with_nothing_until_it_is_brought_back()
    {
        var payment = Pay(500, 10);
        var money = Receive(500, 11);
        Decide(MatchAction.SetAside, money);
        var result = Match();
        Assert.Equal((SettlementStatus.Missing, null), Of(result, payment));
        Assert.Equal(SettlementStatus.SetAside, Of(result, money).Status);

        Decide(MatchAction.BringBack, money);
        Assert.Equal((SettlementStatus.Matched, money), Of(Match(), payment));
    }

    [Fact]
    public void The_last_decision_about_a_payment_or_an_amount_counts()
    {
        var (one, two) = (Pay(500, 10), Pay(600, 10));
        var (first, second) = (Receive(1, 11), Receive(2, 11));
        Decide(MatchAction.Match, first, one);
        Decide(MatchAction.Match, second, one);
        Assert.Equal((SettlementStatus.Matched, second), Of(Match(), one));
        Assert.Equal(SettlementStatus.Unknown, Of(Match(), first).Status);

        Decide(MatchAction.Match, second, two);
        Assert.Equal((SettlementStatus.Missing, null), Of(Match(), one));
        Decide(MatchAction.SetAside, second);
        Assert.Equal((SettlementStatus.Missing, null), Of(Match(), two));
        Decide(MatchAction.Match, second, two);
        Assert.Equal((SettlementStatus.Matched, second), Of(Match(), two));
    }

    [Fact]
    public void A_payment_whose_reference_arrived_with_another_amount_is_not_given_to_other_money()
    {
        var payment = Pay(500, 10, "778899");
        Receive(450, 11, "778899");
        var tempting = Receive(500, 11);
        var result = Match();
        Assert.Equal((SettlementStatus.Missing, null), Of(result, payment));
        Assert.Equal([payment], Of(result, tempting).Candidates);
    }

    [Fact]
    public void A_later_decision_ends_an_earlier_one_for_good()
    {
        var (one, two) = (Pay(500, 10), Pay(600, 10));
        var money = Receive(500, 11);
        Decide(MatchAction.Undo, money, one);
        Decide(MatchAction.Match, money, one);
        Decide(MatchAction.Match, money, two);
        Decide(MatchAction.Undo, money, two);
        Assert.Equal((SettlementStatus.Matched, money), Of(Match(), one));

        Decide(MatchAction.SetAside, money);
        Decide(MatchAction.Match, money, one);
        Decide(MatchAction.Undo, money, one);
        Assert.Equal(SettlementStatus.Unknown, Of(Match(), money).Status);
    }

    [Fact]
    public void A_decision_about_something_outside_the_period_still_counts()
    {
        var payment = Pay(500, 10);
        var money = Receive(500, 11);
        var elsewhere = Guid.NewGuid();
        Decide(MatchAction.Match, elsewhere, payment);
        var result = Match();
        Assert.Equal((SettlementStatus.Matched, elsewhere), Of(result, payment));
        Assert.Equal(SettlementStatus.Unknown, Of(result, money).Status);
        Assert.Empty(Of(result, money).Candidates);
    }

    [Fact]
    public void Nothing_is_matched_twice_and_the_order_of_the_input_does_not_matter() =>
        RandomCases.Run(20_000, random => new SettlementMatcherTests().CheckRandomCase(random));

    [Fact]
    public void The_period_that_is_read_does_not_change_the_state_of_a_payment() => RandomCases.Run(3_000, random =>
    {
        // Few references and amounts, so that one state often depends on the next.
        string? Reference() => random.Next(3) == 0 ? null : $"{random.Next(1, 3)}000{random.Next(1, 4)}";
        var example = new SettlementMatcherTests();
        for (var i = 0; i < 60; i++)
        {
            example.Pay(random.Next(1, 4) * 100, random.Next(-200, 200), Reference());
            example.Receive(random.Next(1, 4) * 100, random.Next(-200, 200), Reference());
        }

        var whole = example.Match();
        var (from, to) = (Day(-SettlementMatcher.Neighbourhood), Day(SettlementMatcher.Neighbourhood));
        example._payments.RemoveAll(p => p.Date < from || p.Date > to);
        example._received.RemoveAll(r => r.Date < from || r.Date > to);
        var part = example.Match();
        Assert.Equal(whole.Payments.Where(p => p.Payment.Date == Day(0)), part.Payments.Where(p => p.Payment.Date == Day(0)));
        foreach (var money in part.Received.Where(m => m.Money.Date == Day(0)))
        {
            var same = Of(whole, money.Money.SettlementId);
            Assert.Equal((same.Status, same.Payment, same.Reason), (money.Status, money.Payment, money.Reason));
            Assert.Equal(same.Candidates, money.Candidates);
        }
    });

    private static (SettlementStatus Status, Guid? Money) Of(SettlementResult result, PaymentKey payment)
    {
        var found = result.Payments.Single(p => p.Payment.Key == payment);
        return (found.Status, found.SettlementId);
    }

    private static MoneyOutcome Of(SettlementResult result, Guid money) => result.Received.Single(m => m.Money.SettlementId == money);

    private static MoneyOutcome Of(SettlementResult result) => Assert.Single(result.Received);

    // Day 31 and later are in October.
    private static DateOnly Day(int day) => new DateOnly(2026, 8, 31).AddDays(day);

    private PaymentKey Pay(decimal amount, int day, string? reference = null)
    {
        _payments.Add(new ExpectedPayment(new PaymentKey(Guid.NewGuid(), 1), new Money(amount), Day(day), reference));
        return _payments[^1].Key;
    }

    private Guid Receive(decimal amount, int day, string? reference = null)
    {
        _received.Add(new ReceivedMoney(Guid.NewGuid(), new Money(amount), Day(day), reference));
        return _received[^1].SettlementId;
    }

    private void Decide(MatchAction action, Guid money, PaymentKey? payment = null) => _decisions.Add(new MatchDecision(action, money, payment));

    private SettlementResult Match(Guid _) => Match();

    private SettlementResult Match() => SettlementMatcher.Match(_payments, _received, [Terms], _decisions, Today);

    private void CheckRandomCase(Random random)
    {
        string? Reference() => random.Next(3) == 0 ? null : $"{random.Next(1, 4)}000{random.Next(1, 4)}";
        for (var i = random.Next(8); i > 0; i--) Pay(random.Next(1, 4) * 100, random.Next(1, 30), Reference());
        for (var i = random.Next(8); i > 0; i--) Receive((random.Next(1, 4) * 100) - (random.Next(2) == 0 ? 0 : 6.5m), random.Next(1, 30), Reference());

        var pairs = PairsOf(Match());
        Assert.Equal(pairs.Count, pairs.Select(p => p.Payment).Distinct().Count());
        _payments.Reverse();
        _received.Reverse();
        Assert.Equal(pairs, PairsOf(Match()));
    }

    /// <summary>Both sides have to say the same.</summary>
    private static HashSet<(Guid Money, PaymentKey Payment)> PairsOf(SettlementResult result)
    {
        var pairs = result.Payments.Where(p => p.Status == SettlementStatus.Matched).Select(p => (p.SettlementId!.Value, p.Payment.Key)).ToHashSet();
        Assert.Equal(pairs, result.Received.Where(m => m.Status == SettlementStatus.Matched).Select(m => (m.Money.SettlementId, m.Payment!.Value)).ToHashSet());
        return pairs;
    }
}
