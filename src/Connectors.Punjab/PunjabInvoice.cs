using System.Globalization;
using System.Text.Json.Nodes;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;

namespace Connectors.Punjab;

/// <summary>Writes an invoice with the field names of the authority. A further tax does not exist for these businesses, so it is always 0.</summary>
internal static class PunjabInvoice
{
    private const int NewInvoice = 1;
    private const int CreditInvoice = 3;
    private const int Cash = 1;
    private const int Card = 2;
    private const int Mixed = 5;
    private const int Cheque = 6;

    public static string Write(TaxDocument document)
    {
        var kind = document.Kind == DocumentKind.CreditNote ? CreditInvoice : NewInvoice;
        var invoice = new JsonObject
        {
            ["InvoiceNumber"] = string.Empty,
            ["POSID"] = long.Parse(document.Registration, CultureInfo.InvariantCulture),
            ["USIN"] = document.InvoiceNumber,
            ["RefUSIN"] = document.OriginalInvoiceNumber,
            ["DateTime"] = document.CompletedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            ["TotalSaleValue"] = document.Lines.Sum(l => l.Amount),
            ["TotalTaxCharged"] = document.Lines.Sum(l => l.Tax),
            ["TotalQuantity"] = document.Lines.Sum(l => l.Quantity),
            ["Discount"] = document.Lines.Sum(l => l.Discount),
            ["FurtherTax"] = 0m,
            ["TotalBillAmount"] = document.Lines.Sum(l => l.Total),
            ["PaymentMode"] = FindMode(document.Payments),
            ["InvoiceType"] = kind,
            ["Items"] = new JsonArray([.. document.Lines.Select(l => WriteLine(l, kind, document.OriginalInvoiceNumber))]),
        };
        return invoice.ToJsonString();
    }

    private static JsonObject WriteLine(TaxDocumentLine line, int kind, string? original) => new()
    {
        ["ItemCode"] = Cut(line.Code, 50),
        ["ItemName"] = Cut(line.Name, 150),
        ["PCTCode"] = line.Classification,
        ["Quantity"] = line.Quantity,
        ["TaxRate"] = line.TaxRatePercent,
        ["SaleValue"] = line.Amount,
        ["Discount"] = line.Discount,
        ["FurtherTax"] = 0m,
        ["TaxCharged"] = line.Tax,
        ["TotalAmount"] = line.Total,
        ["InvoiceType"] = kind,
        ["RefUSIN"] = original,
    };

    private static int FindMode(IReadOnlyList<Payment> payments)
    {
        var modes = payments.Select(p => ModeOf(p.Method)).Distinct().ToArray();
        return modes.Length switch { 0 => Cash, 1 => modes[0], _ => Mixed };
    }

    /// <summary>The authority has no mode of its own for wallets, Raast, transfers or unpaid bills. Each goes where its tax rate belongs.</summary>
    private static int ModeOf(PaymentMethod method) => method switch
    {
        PaymentMethod.Card or PaymentMethod.Wallet or PaymentMethod.Raast => Card,
        PaymentMethod.Cheque => Cheque,
        _ => Cash,
    };

    private static string Cut(string text, int longest)
    {
        if (text.Length <= longest) return text;

        // Some characters take two places, and half of one is not valid.
        return char.IsHighSurrogate(text[longest - 1]) ? text[..(longest - 1)] : text[..longest];
    }
}
