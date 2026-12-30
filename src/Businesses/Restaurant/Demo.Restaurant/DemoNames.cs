using Engine.Contracts.Catalog;

namespace Demo.Restaurant;

/// <summary>The Urdu names of the invented menu, and the colours of its parts.</summary>
internal static class DemoNames
{
    /// <summary>The parts of the menu.</summary>
    public static IReadOnlyDictionary<string, (string Name, GroupColor? Color)> Groups { get; } = new Dictionary<string, (string, GroupColor?)>
    {
        ["Karahi & Handi"] = ("کڑاہی اور ہانڈی", GroupColor.Red),
        ["BBQ"] = ("باربی کیو", GroupColor.Gray),
        ["Rice"] = ("چاول", GroupColor.Green),
        ["Starters"] = ("اسٹارٹرز", null),
        ["Tandoor"] = ("تندور", GroupColor.Yellow),
        ["Drinks"] = ("مشروبات", GroupColor.Teal),
        ["Desserts"] = ("میٹھا", GroupColor.Pink),
    };

    /// <summary>The dishes.</summary>
    public static IReadOnlyDictionary<string, string> Dishes { get; } = new Dictionary<string, string>
    {
        ["Chicken Karahi"] = "چکن کڑاہی",
        ["Mutton Karahi"] = "مٹن کڑاہی",
        ["White Karahi"] = "وائٹ کڑاہی",
        ["Chicken Handi"] = "چکن ہانڈی",
        ["Paneer Handi"] = "پنیر ہانڈی",
        ["Daal Makhani"] = "دال مکھنی",
        ["Palak Paneer"] = "پالک پنیر",
        ["Chicken Tikka"] = "چکن تکہ",
        ["Malai Boti"] = "ملائی بوٹی",
        ["Seekh Kebab"] = "سیخ کباب",
        ["Reshmi Kebab"] = "ریشمی کباب",
        ["Beef Bihari Boti"] = "بیف بہاری بوٹی",
        ["Mutton Chops"] = "مٹن چانپ",
        ["BBQ Platter"] = "باربی کیو پلیٹر",
        ["Chicken Biryani"] = "چکن بریانی",
        ["Mutton Pulao"] = "مٹن پلاؤ",
        ["Egg Fried Rice"] = "ایگ فرائیڈ رائس",
        ["Plain Rice"] = "سادہ چاول",
        ["Finger Fish"] = "فنگر فش",
        ["Chicken Corn Soup"] = "چکن کارن سوپ",
        ["Fries"] = "فرائز",
        ["Fresh Salad"] = "تازہ سلاد",
        ["Raita"] = "رائتہ",
        ["Naan"] = "نان",
        ["Roghni Naan"] = "روغنی نان",
        ["Garlic Naan"] = "گارلک نان",
        ["Tandoori Roti"] = "تندوری روٹی",
        ["Cheese Naan"] = "چیز نان",
        ["Mint Margarita"] = "منٹ مارگریٹا",
        ["Sweet Lassi"] = "میٹھی لسی",
        ["Soft Drink"] = "سافٹ ڈرنک",
        ["Mineral Water"] = "منرل واٹر",
        ["Doodh Patti"] = "دودھ پتی",
        ["Kashmiri Chai"] = "کشمیری چائے",
        ["Kheer"] = "کھیر",
        ["Gulab Jamun"] = "گلاب جامن",
        ["Kulfa Falooda"] = "قلفہ فالودہ",
    };
}
