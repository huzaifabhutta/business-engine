using Engine.Contracts.Sales;
using Engine.Contracts.Tax;

namespace Engine.Runtime.Labels;

/// <summary>The engine's own words for receipts. Modules can replace them.</summary>
public static class ReceiptLabels
{
    /// <summary>The last line, in the words of the business. There is no standard one.</summary>
    public const string Closing = "Closing";

    private static readonly (string Name, string English, string Urdu)[] Words =
    [
        ("Sale", "Receipt", "رسید"),
        ("CreditNote", "Refund", "ریفنڈ"),
        ("Duplicate", "DUPLICATE", "نقل"),
        ("TestMode", "TEST - NOT A VALID RECEIPT", "آزمائشی - کارآمد رسید نہیں"),
        ("InvoiceNumber", "Invoice no.", "انوائس نمبر"),
        ("TaxNumber", "Tax invoice no.", "ٹیکس انوائس نمبر"),
        ("TaxRegistration", "Tax registration", "ٹیکس رجسٹریشن"),
        ("CompletedAt", "Date", "تاریخ"),
        ("Operator", "Served by", "عملہ"),
        ("Item", "Item", "آئٹم"),
        ("Quantity", "Qty", "تعداد"),
        ("UnitPrice", "Price", "قیمت"),
        ("Discount", "Discount", "رعایت"),
        ("Net", "Net amount", "خالص رقم"),
        ("Tax", "Tax", "ٹیکس"),
        ("Total", "Total", "کل"),
        ("Due", "To be paid", "قابلِ ادائیگی"),
        ("Customer", "Customer", "گاہک"),
        ("AccountPayment", "Payment received", "وصول شدہ ادائیگی"),
        ("Balance", "Balance due", "بقایا رقم"),
        ("Reference", "Reference", "حوالہ نمبر"),
        (Of(PaymentMethod.Cash), "Cash", "نقد"),
        (Of(PaymentMethod.Card), "Card", "کارڈ"),
        (Of(PaymentMethod.Raast), "Raast", "راست"),
        (Of(PaymentMethod.Wallet), "Mobile wallet", "موبائل والٹ"),
        (Of(PaymentMethod.BankTransfer), "Bank transfer", "بینک ٹرانسفر"),
        (Of(PaymentMethod.Cheque), "Cheque", "چیک"),
        (Of(PaymentMethod.CustomerCredit), "Customer credit", "گاہک کا ادھار"),
        (Of(TaxStatus.NotRequired), "This is not a tax invoice", "یہ ٹیکس انوائس نہیں ہے"),
        (Of(TaxStatus.Pending), "Tax number not received yet", "ٹیکس نمبر ابھی موصول نہیں ہوا"),
        (Of(TaxStatus.Issued), "Tax invoice", "ٹیکس انوائس"),
        (Of(TaxStatus.Rejected), "Rejected by the tax authority", "ٹیکس ادارے نے مسترد کر دیا"),
        (Of(TaxStatus.Uncertain), "Sent to the tax authority, no response yet", "ٹیکس ادارے کو بھیجا گیا، جواب موصول نہیں ہوا"),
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
