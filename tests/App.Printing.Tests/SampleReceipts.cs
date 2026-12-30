using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Runtime.Labels;

namespace App.Printing.Tests;

/// <summary>Receipts of an invented restaurant.</summary>
internal static class SampleReceipts
{
    public static TimeZoneInfo Lahore { get; } = TimeZoneInfo.FindSystemTimeZoneById("Asia/Karachi");

    public static Dictionary<string, string> English { get; } = new() { ["Table"] = "Table" };

    public static Dictionary<string, string> Urdu { get; } = new() { ["Table"] = "میز" };

    public static Dictionary<string, string> WordsOf(Receipt receipt) => receipt.Language == "ur" ? Urdu : English;

    public static ReceiptLook LookOf(Receipt receipt, PaperSize paper, Logo? logo = null) => new(paper, Lahore, WordsOf(receipt), logo);

    public static Receipt Sale(string language) => new(
        Guid.Parse("0193f0a0-0000-7000-8000-000000000001"), DocumentKind.Sale, "LHR-1-000123", new DateTimeOffset(2026, 12, 29, 15, 5, 0, TimeSpan.Zero),
        language == "ur"
            ? new ReceiptHeader("لاہوری دسترخوان", "گلبرگ برانچ", "۱۲ مین بلیوارڈ، گلبرگ، لاہور", "3520112345671", "ثنا")
            : new ReceiptHeader("Lahori Dastarkhwan", "Gulberg", "12 Main Boulevard, Gulberg, Lahore", "3520112345671", "Sana"),
        language == "ur"
            ?
            [
                new ReceiptLine("چکن کڑاہی (فل)", 1, 2_400, 200, 16, 352, 2_552) { SecondName = "Chicken Karahi" }, new ReceiptLine("تندوری نان", 6, 40, 0, 16, 38.40m, 278.40m),
                new ReceiptLine("مٹن بریانی اسپیشل رائتہ اور سلاد کے ساتھ", 2.5m, 650, 0, 5, 81.25m, 1_706.25m),
            ]
            :
            [
                new ReceiptLine("Chicken Karahi (full)", 1, 2_400, 200, 16, 352, 2_552) { SecondName = "چکن کڑاہی" }, new ReceiptLine("Tandoori naan", 6, 40, 0, 16, 38.40m, 278.40m),
                new ReceiptLine("Special mutton biryani with raita and fresh salad", 2.5m, 650, 0, 5, 81.25m, 1_706.25m),
            ],
        200, 4_065, 471.65m, 4_536.65m, [new Payment(PaymentMethod.Cash, 4_000, null), new Payment(PaymentMethod.Raast, 536.65m, "R-1")],
        new TaxResult(TaxStatus.Issued, "7000071234567891", "7000071234567891", null), [new ReceiptNote("Table", "12")], 1,
        new DateTimeOffset(2026, 12, 29, 15, 5, 0, TimeSpan.Zero), language == "ur" ? "ثنا" : "Sana", false, language, LabelBook.Standard.ForReceipt(language));

    /// <summary>Everything that must be marked at the same time.</summary>
    public static Receipt MarkedReturn(string language) => Sale(language) with
    {
        Kind = DocumentKind.CreditNote,
        CopyNumber = 3,
        IssuedAt = new DateTimeOffset(2026, 12, 30, 6, 30, 0, TimeSpan.Zero),
        IsTestMode = true,
        TaxResult = new TaxResult(TaxStatus.Pending, null, null, null),
    };
}
