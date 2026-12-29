using Engine.Contracts.Sales;
using Engine.Core.Settlements;
using Engine.Runtime.Settlements;

namespace Engine.Runtime.Storage;

/// <summary>Money received from banks, wallets and card companies. Only the cloud uses it, and it belongs to the whole business.</summary>
public interface ISettlementStore
{
    /// <summary>Waits until nobody else changes the settlements of this business. The lock ends with the transaction.</summary>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>When it is this one's turn.</returns>
    Task LockAsync(CancellationToken cancel);

    /// <summary>Reads the money received in a period, the oldest first.</summary>
    /// <param name="method">The method.</param>
    /// <param name="firstDay">The first day.</param>
    /// <param name="lastDay">The last day.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The money.</returns>
    Task<IReadOnlyList<ReceivedMoney>> ReadReceivedAsync(PaymentMethod method, DateOnly firstDay, DateOnly lastDay, CancellationToken cancel);

    /// <summary>Adds money received.</summary>
    /// <param name="method">The method.</param>
    /// <param name="settlements">The new ones.</param>
    /// <param name="stamp">When and by whom.</param>
    /// <param name="userName">The name of that person.</param>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>When it is done.</returns>
    Task AddAsync(PaymentMethod method, IReadOnlyList<NewSettlement> settlements, EntryStamp stamp, string userName, CancellationToken cancel);

    /// <summary>Reads the terms of a method.</summary>
    /// <param name="method">The method.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>All terms, the newest first.</returns>
    Task<IReadOnlyList<SettlementTerms>> ReadTermsAsync(PaymentMethod method, CancellationToken cancel);

    /// <summary>Saves terms. They replace those with the same first day.</summary>
    /// <param name="method">The method.</param>
    /// <param name="terms">The terms.</param>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>When it is done.</returns>
    Task SaveTermsAsync(PaymentMethod method, SettlementTerms terms, CancellationToken cancel);
}
