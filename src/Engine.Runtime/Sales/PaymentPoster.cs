using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Core.Refusals;
using Engine.Runtime.Cash;
using Engine.Runtime.Customers;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>Puts the payments of a document into the cash and customer records.</summary>
internal static class PaymentPoster
{
    /// <summary>Refuses credit where nobody can check who gets it.</summary>
    public static void CheckCredit(IEnumerable<Payment> payments, SiteMoment moment)
    {
        if (payments.All(p => p.Method != PaymentMethod.CustomerCredit)) return;
        moment.RequirePart(EngineParts.Credit);
        if (moment.Counter is not null) throw new RefusedException("payment.credit-at-counter", "Only a counter can charge an account.");
    }

    /// <summary>Saves the payments of a document.</summary>
    /// <param name="documentId">The sale or credit note.</param>
    /// <param name="kind">Which of the two it is.</param>
    /// <param name="payments">What was paid, or given back.</param>
    /// <param name="cashHolderId">Who takes or gives the cash.</param>
    /// <param name="contactId">Who buys on credit.</param>
    /// <param name="stamp">Who and when.</param>
    /// <param name="transaction">The transaction of the command.</param>
    /// <param name="cancel">Stops the work.</param>
    public static async Task PostAsync(
        Guid documentId, DocumentKind kind, IEnumerable<Payment> payments, Guid cashHolderId, Guid? contactId, EntryStamp stamp,
        IEngineTransaction transaction, CancellationToken cancel)
    {
        var isSale = kind == DocumentKind.Sale;
        foreach (var payment in payments)
        {
            var amount = new Money(payment.Amount);
            if (payment.Method == PaymentMethod.Cash)
            {
                var entry = new CashEntry(
                    cashHolderId, isSale ? CashMovementKind.Sale : CashMovementKind.Refund, amount, null, documentId, null, stamp);
                await transaction.Cash.AddAsync(entry, cancel).ConfigureAwait(false);
            }
            else if (payment.Method == PaymentMethod.CustomerCredit)
            {
                if (contactId is not { } debtor || await transaction.Customers.FindAsync(debtor, cancel).ConfigureAwait(false) is not { } customer)
                    throw new RefusedException("credit.customer-missing", "Credit needs a saved customer.");
                if (isSale) await CheckLimitAsync(customer, amount, transaction, cancel).ConfigureAwait(false);
                var entry = new CustomerEntry(
                    debtor, isSale ? CustomerEntryKind.Sale : CustomerEntryKind.Return, isSale ? amount : -amount, null, null, documentId, stamp);
                await transaction.Customers.AddAsync(entry, cancel).ConfigureAwait(false);
            }
        }
    }

    private static async Task CheckLimitAsync(Contact customer, Money amount, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (customer.CreditLimit is not { } limit) throw new RefusedException("credit.not-allowed", "This customer cannot buy on credit. A manager can allow it.");
        if (await transaction.Customers.BalanceAsync(customer.ContactId, cancel).ConfigureAwait(false) + amount > limit)
            throw new RefusedException("credit.limit-exceeded", $"With this, the customer owes more than {limit}.");
    }
}
