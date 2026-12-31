using Engine.Contracts.Customers;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Core.Refusals;
using Engine.Runtime.Cash;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Customers;

/// <summary>Carries out <see cref="ReceiveCustomerPayment"/>.</summary>
public sealed class ReceiveCustomerPaymentHandler : CommandHandler<ReceiveCustomerPayment, decimal>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<decimal> HandleAsync(
        ReceiveCustomerPayment command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        moment.RequirePart(EngineParts.Credit);
        var (method, amount, reference) = command.Payment;
        if (amount <= 0) throw new RefusedException("credit.amount-invalid", "The amount must be more than zero.");
        if (method == PaymentMethod.CustomerCredit) throw new RefusedException("credit.method-invalid", "Credit cannot be paid with credit.");
        if (await transaction.Customers.FindAsync(command.ContactId, cancel).ConfigureAwait(false) is null)
            throw new RefusedException("credit.customer-missing", "This customer does not exist.");

        if (command.PaymentId is { } known && await transaction.Customers.FindPaymentAsync(known, cancel).ConfigureAwait(false) is not null)
            throw new RefusedException("credit.payment-exists", "This payment was already saved.");
        var (money, drawer) = (new Money(amount), moment.Drawer);
        var entry = new CustomerEntry(command.ContactId, CustomerEntryKind.Payment, -money, method, reference, null, moment.Stamp) { EntryId = command.PaymentId };
        await transaction.Customers.AddAsync(entry, cancel).ConfigureAwait(false);
        if (method == PaymentMethod.Cash)
        {
            var cash = new CashEntry(drawer, CashMovementKind.PaidIn, money, null, null, null, moment.Stamp);
            await transaction.Cash.AddAsync(cash, cancel).ConfigureAwait(false);
        }

        await transaction.Events.AddAsync("customer.paid", moment, entry, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "customer.paid", command.ContactId, new { method, amount }, cancel).ConfigureAwait(false);
        return (await transaction.Customers.BalanceAsync(command.ContactId, cancel).ConfigureAwait(false)).Amount;
    }
}
