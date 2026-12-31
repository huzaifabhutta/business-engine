using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Core.Taxes;
using Engine.Runtime.Labels;
using Engine.Runtime.Settings;

namespace Engine.Runtime.Receipts;

/// <summary>An invented receipt, to see how those of a site look. It has no number of an invoice, because nobody sold anything.</summary>
public static class SampleReceipt
{
    /// <summary>Makes one with two lines and the tax rate of today.</summary>
    /// <param name="closing">The last line, or null for none.</param>
    /// <param name="moment">The site and the time.</param>
    /// <returns>The receipt.</returns>
    public static Receipt Create(string? closing, SiteMoment moment)
    {
        var (settings, rate) = (moment.Settings, FindRate(moment));
        var words = new Dictionary<string, string>(moment.Modules.Labels.ForReceipt(settings.Language));
        if (closing is not null) words[ReceiptLabels.Closing] = closing;
        ReceiptLine[] lines = [CreateLine(1, 2, 500), CreateLine(2, 1, 250)];
        var (tax, total) = (lines.Sum(l => l.Tax), lines.Sum(l => l.Total));
        return new Receipt(
            Guid.Empty, DocumentKind.Sale, $"{settings.SiteCode}-0-000000", moment.Time,
            new ReceiptHeader(settings.BusinessName, settings.SiteName, settings.Address, settings.TaxRegistration, moment.Operator.Name),
            lines, 0, total - tax, tax, total, [new Payment(PaymentMethod.Cash, total, null)],
            new TaxResult(settings.Submission is null ? TaxStatus.NotRequired : TaxStatus.Issued, null, null, null), [], 1, moment.Time, moment.Operator.Name,
            settings.Mode == OperatingMode.Test, settings.Language, words);

        ReceiptLine CreateLine(int number, decimal quantity, decimal price)
        {
            var (net, tax) = (quantity * price, Math.Round(quantity * price * rate / 100, 2, MidpointRounding.AwayFromZero));
            return new ReceiptLine($"{words["Item"]} {number}", quantity, price, 0, rate, tax, net + tax);
        }
    }

    private static decimal FindRate(SiteMoment moment) =>
        moment.Settings.TaxRules
            .Where(r => r.AuthorityCode == moment.Settings.Authority.Code && r.StartsOn <= moment.BusinessDate && r.PaymentKind is null or PaymentKind.Cash)
            .MaxBy(r => r.StartsOn)?.Rate.Percent ?? 0;
}
