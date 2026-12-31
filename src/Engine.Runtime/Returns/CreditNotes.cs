using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Core.Taxes;
using Engine.Runtime.Documents;
using Engine.Runtime.Receipts;
using Engine.Runtime.Settings;

namespace Engine.Runtime.Returns;

/// <summary>Makes the documents that correct a sale.</summary>
internal static class CreditNotes
{
    public static FinishedDocument Create(
        Guid documentId, FinishedDocument sale, IReadOnlyList<FinishedLine> lines, IReadOnlyList<FinishedPayment> payments, string number, SiteMoment moment)
    {
        var settings = moment.Settings;
        return new FinishedDocument(lines, payments)
        {
            DocumentId = documentId,
            Kind = DocumentKind.CreditNote,
            OriginalDocumentId = sale.DocumentId,
            OrderId = sale.OrderId,
            ContactId = sale.ContactId,
            SiteId = moment.Context.SiteId,
            OperatorId = moment.Operator.UserId,
            InvoiceNumber = number,
            CompletedAt = moment.Time,
            BusinessDate = moment.BusinessDate,
            Header = new ReceiptHeader(settings.BusinessName, settings.SiteName, settings.Address, settings.TaxRegistration, moment.Operator.Name),
            IsTestMode = settings.Mode == OperatingMode.Test,
            DiscountBasis = sale.DiscountBasis,
            Language = settings.Language,
            Labels = ReceiptWords.Of(moment),
        };
    }
}
