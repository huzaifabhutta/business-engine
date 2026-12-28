using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Core.Taxes;

namespace Engine.Core.Billing;

/// <summary>Calculates bills. The steps and their order are in specification 5.1.</summary>
/// <param name="rules">The tax rates.</param>
public sealed class BillCalculator(TaxRuleBook rules)
{
    /// <summary>Calculates one bill, or refuses it with a reason.</summary>
    /// <param name="request">The lines, discount and tax situation.</param>
    /// <returns>The bill.</returns>
    public Bill Calculate(BillRequest request)
    {
        if (request.Lines.Count == 0) throw new RefusedException("bill.empty", "The bill has no items.");

        var amounts = request.Lines.Select(AmountAfterLineDiscount).ToArray();
        var shares = ShareDiscount(request.BillDiscount, amounts);
        return new Bill([.. request.Lines.Select((line, i) => CalculateLine(request, line, amounts[i], shares[i]))]);
    }

    private BillLine CalculateLine(BillRequest request, BillLineRequest line, Money amount, Money share)
    {
        var rate = rules.RateFor(
            request.Authority.Code, line.TaxCategory, request.PaymentKind, request.BusinessDate, request.Mode);
        var discount = line.Discount + share;
        var charged = amount - share;

        if (line.PriceBasis == PriceBasis.IncludesTax)
        {
            if (request.Authority.DiscountBasis == DiscountBasis.TaxBeforeDiscount)
            {
                throw new RefusedException(
                    "bill.price-basis-unsupported",
                    $"{request.Authority.Code} has no known rule for prices that include tax, such as the price of {line.Name}.");
            }

            var net = Money.Round(charged.Amount * 100m / (100m + rate.Percent));
            return new BillLine(discount, net, charged - net, rate);
        }

        var taxed = request.Authority.DiscountBasis == DiscountBasis.TaxBeforeDiscount ? charged + discount : charged;
        return new BillLine(discount, charged, Money.Round(taxed.Amount * rate.Percent / 100m), rate);
    }

    private static Money AmountAfterLineDiscount(BillLineRequest line)
    {
        if (line.Quantity <= Quantity.Zero)
            throw new RefusedException("bill.quantity-invalid", $"The quantity of {line.Name} must be more than zero.");
        if (line.UnitPrice < Money.Zero)
            throw new RefusedException("bill.price-invalid", $"The price of {line.Name} is below zero.");
        if (line.Discount < Money.Zero)
            throw new RefusedException("bill.discount-invalid", $"The discount on {line.Name} is below zero.");

        var amount = Money.Round(line.Quantity.Value * line.UnitPrice.Amount);
        if (line.Discount > amount)
            throw new RefusedException("bill.discount-too-large", $"The discount on {line.Name} is larger than its price of {amount}.");
        return amount - line.Discount;
    }

    /// <summary>
    /// Rounds the running share instead of each share. The parts then add up to exactly the discount, and no part is
    /// larger than its line.
    /// </summary>
    private static Money[] ShareDiscount(Money discount, Money[] amounts)
    {
        var total = Money.Sum(amounts);
        if (discount < Money.Zero) throw new RefusedException("bill.discount-invalid", "The discount on the bill is below zero.");
        if (discount > total)
            throw new RefusedException("bill.discount-too-large", $"The discount is larger than the bill of {total}.");

        var shares = new Money[amounts.Length];
        if (discount == Money.Zero) return shares;

        Money running = Money.Zero, shared = Money.Zero;
        for (var i = 0; i < amounts.Length; i++)
        {
            running += amounts[i];
            var target = Money.Round(discount.Amount * running.Amount / total.Amount);
            shares[i] = target - shared;
            shared = target;
        }

        return shares;
    }
}
