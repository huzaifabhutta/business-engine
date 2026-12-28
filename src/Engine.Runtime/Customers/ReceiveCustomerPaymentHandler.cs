using Engine.Contracts.Commands;
using Engine.Contracts.Customers;
using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Core.Refusals;
using Engine.Runtime.Cash;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Customers;

/// <summary>Carries out <see cref="ReceiveCustomerPayment"/>.</summary>
/// <param name="time">The clock.</param>
public sealed class ReceiveCustomerPaymentHandler(TimeProvider time) : CommandHandler<ReceiveCustomerPayment, decimal>
{
    /// <inheritdoc/>
    protected override async Task<decimal> HandleAsync(
        ReceiveCustomerPayment command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var (method, amount, reference) = command.Payment;
        if (amount <= 0) throw new RefusedException("credit.amount-invalid", "The amount must be more than zero.");
        if (method == PaymentMethod.CustomerCredit) throw new RefusedException("credit.method-invalid", "Credit cannot be paid with credit.");
        if (await transaction.Customers.FindAsync(command.ContactId, cancel).ConfigureAwait(false) is null)
            throw new RefusedException("credit.customer-missing", "This customer does not exist.");

        var moment = await SiteMoment.ReadAsync(time, context, transaction, cancel).ConfigureAwait(false);
        var money = new Money(amount);
        var entry = new CustomerEntry(command.ContactId, CustomerEntryKind.Payment, -money, method, reference, null, moment.Stamp);
        await transaction.Customers.AddAsync(entry, cancel).ConfigureAwait(false);
        if (method == PaymentMethod.Cash)
        {
            var cash = new CashEntry(context.DeviceId, CashMovementKind.PaidIn, money, "Customer payment", null, null, moment.Stamp);
            await transaction.Cash.AddAsync(cash, cancel).ConfigureAwait(false);
        }

        await transaction.Events.AddAsync("customer.paid", moment, entry, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(context, "customer.paid", command.ContactId, new { method, amount }, cancel).ConfigureAwait(false);
        return (await transaction.Customers.BalanceAsync(command.ContactId, cancel).ConfigureAwait(false)).Amount;
    }
}
