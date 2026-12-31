using Engine.Contracts.Customers;
using Engine.Contracts.Receipts;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Commands;
using Engine.Runtime.Receipts;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Customers;

/// <summary>Carries out <see cref="IssuePaymentSlip"/>.</summary>
public sealed class IssuePaymentSlipHandler : CommandHandler<IssuePaymentSlip, PaymentSlip>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<PaymentSlip> HandleAsync(IssuePaymentSlip command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var payment = await transaction.Customers.FindPaymentAsync(command.PaymentId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("credit.payment-unknown", "This payment does not exist.");
        if (payment.BusinessDate < moment.BusinessDate) moment.Require(EnginePermissions.OldReceipts);
        var customer = await transaction.Customers.FindAsync(payment.ContactId, cancel).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"The payment {command.PaymentId} has no customer.");
        var number = await transaction.Receipts.CountSlipsAsync(command.PaymentId, cancel).ConfigureAwait(false) + 1;
        await transaction.Receipts.AddSlipAsync(command.PaymentId, number, command.Medium, moment.Stamp, cancel).ConfigureAwait(false);
        var details = new { paymentId = command.PaymentId, copy = number, command.Medium };
        await transaction.Events.AddAsync("customer.slip-issued", moment, details, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "customer.slip-issued", payment.ContactId, details, cancel).ConfigureAwait(false);

        var settings = moment.Settings;
        var taker = settings.Staff.FirstOrDefault(s => s.UserId == payment.UserId)?.Name ?? moment.Operator.Name;
        return new PaymentSlip(
            command.PaymentId, new ReceiptHeader(settings.BusinessName, settings.SiteName, settings.Address, settings.TaxRegistration, taker), customer.Name,
            payment.At, payment.Method, payment.Reference, payment.Amount.Amount, payment.Balance.Amount, number, moment.Time, moment.Operator.Name,
            settings.Mode == OperatingMode.Test, settings.Language, ReceiptWords.Of(moment));
    }
}
