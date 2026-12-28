using Engine.Contracts.Sales;
using Engine.Contracts.Tax;

namespace Engine.Runtime.Labels;

/// <summary>The engine's own words for receipts. Modules can replace them.</summary>
public static class ReceiptLabels
{
    private static readonly (string Name, string English, string Urdu)[] Words =
    [
        ("Sale", "Receipt", "رسید"),
        ("CreditNote", "Return", "واپسی"),
        ("Duplicate", "DUPLICATE", "نقل"),
        ("TestMode", "TEST - NOT A REAL RECEIPT", "آزمائشی - اصل رسید نہیں"),
        ("InvoiceNumber", "Invoice no.", "بل نمبر"),
        ("TaxNumber", "Tax invoice no.", "ٹیکس انوائس نمبر"),
        ("TaxRegistration", "Tax registration", "ٹیکس رجسٹریشن"),
        ("CompletedAt", "Date", "تاریخ"),
        ("Operator", "Served by", "عملہ"),
        ("Item", "Item", "آئٹم"),
        ("Quantity", "Qty", "تعداد"),
        ("UnitPrice", "Price", "قیمت"),
        ("Discount", "Discount", "رعایت"),
        ("Net", "Before tax", "ٹیکس سے پہلے"),
        ("Tax", "Tax", "ٹیکس"),
        ("Total", "Total", "کل رقم"),
        (Of(PaymentMethod.Cash), "Cash", "نقد"),
        (Of(PaymentMethod.Card), "Card", "کارڈ"),
        (Of(PaymentMethod.Raast), "Raast", "راست"),
        (Of(PaymentMethod.Wallet), "Wallet", "موبائل والٹ"),
        (Of(PaymentMethod.BankTransfer), "Bank transfer", "بینک ٹرانسفر"),
        (Of(PaymentMethod.Cheque), "Cheque", "چیک"),
        (Of(PaymentMethod.CustomerCredit), "On credit", "ادھار"),
        (Of(TaxStatus.NotRequired), "This is not a tax invoice", "یہ ٹیکس انوائس نہیں ہے"),
        (Of(TaxStatus.Pending), "Tax number not received yet", "ٹیکس نمبر ابھی موصول نہیں ہوا"),
        (Of(TaxStatus.Issued), "Tax invoice", "ٹیکس انوائس"),
        (Of(TaxStatus.Rejected), "Refused by the tax authority", "ٹیکس ادارے نے مسترد کر دیا"),
        (Of(TaxStatus.Uncertain), "Sent to the tax authority, no answer yet", "ٹیکس ادارے کو بھیجا گیا، جواب نہیں ملا"),
    ];

    /// <summary>All engine names a receipt has a word for.</summary>
    public static IReadOnlyList<string> Names { get; } = [.. Words.Select(w => w.Name)];

    /// <summary>The standard words in every language the engine knows.</summary>
    public static IReadOnlyList<Label> Standard { get; } =
        [.. Words.SelectMany(w => new[] { new Label(w.Name, "en", w.English), new Label(w.Name, "ur", w.Urdu) })];

    /// <summary>The engine name of a payment method.</summary>
    /// <param name="method">The method.</param>
    /// <returns>For example "PaymentMethod.Cash".</returns>
    public static string Of(PaymentMethod method) => $"{nameof(PaymentMethod)}.{method}";

    /// <summary>The engine name of a tax status.</summary>
    /// <param name="status">The status.</param>
    /// <returns>For example "TaxStatus.Pending".</returns>
    public static string Of(TaxStatus status) => $"{nameof(TaxStatus)}.{status}";
}
