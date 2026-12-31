using Engine.Core.Refusals;
using Engine.Core.Settlements;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settlements;

/// <summary>What all decisions about money received have in common.</summary>
internal sealed class DecisionRecorder
{
    private readonly SiteMoment _moment;
    private readonly IEngineTransaction _transaction;

    private DecisionRecorder(SiteMoment moment, IEngineTransaction transaction, MoneyOutcome money, SettlementView view) =>
        (_moment, _transaction, Money, View) = (moment, transaction, money, view);

    /// <summary>The money, and what is known about it now.</summary>
    public MoneyOutcome Money { get; }

    /// <summary>Everything around it.</summary>
    public SettlementView View { get; }

    /// <summary>Finds the money. From then on, nobody else can decide about it until the transaction ends.</summary>
    public static async Task<DecisionRecorder> FindAsync(Guid settlementId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        await transaction.Settlements.LockAsync(cancel).ConfigureAwait(false);
        var (method, date) = await transaction.Settlements.FindReceivedAsync(settlementId, cancel).ConfigureAwait(false)
            ?? throw Unknown();
        var view = await SettlementView.ReadAsync(method, date, date, moment, transaction, cancel).ConfigureAwait(false);
        var found = view.Result.Received.FirstOrDefault(m => m.Money.SettlementId == settlementId) ?? throw Unknown();
        return new DecisionRecorder(moment, transaction, found, view);
    }

    private static RefusedException Unknown() => new("settlement.unknown", "This money was not entered.");

    /// <summary>Saves the decision with the person who made it. Returns its number.</summary>
    public async Task<int> SaveAsync(MatchAction action, string name, PaymentKey? payment, string? reason, CancellationToken cancel)
    {
        var decision = new RecordedDecision(new MatchDecision(action, Money.Money.SettlementId, payment), reason, _moment.Operator.Name, _moment.Time);
        var position = View.Decisions.Count + 1;
        await _transaction.Settlements.AddDecisionAsync(position, decision, _moment.Operator.UserId, cancel).ConfigureAwait(false);
        var details = new
        {
            Money.Money.SettlementId,
            Received = Money.Money.Amount.Amount,
            payment?.DocumentId,
            payment?.Position,
            InvoiceNumber = payment is { } key ? View.Payments.GetValueOrDefault(key)?.InvoiceNumber : null,
            reason,
        };
        await _transaction.Events.AddAsync(name, _moment, details, cancel).ConfigureAwait(false);
        await _transaction.Audit.AddAsync(_moment.Context, name, Money.Money.SettlementId, details, cancel).ConfigureAwait(false);
        return position;
    }
}
