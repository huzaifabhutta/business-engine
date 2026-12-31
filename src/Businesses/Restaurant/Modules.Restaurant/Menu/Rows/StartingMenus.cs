using System.Globalization;

namespace Modules.Restaurant.Menu.Rows;

/// <summary>Three usual menus. A restaurant changes the prices and whatever else is different there.</summary>
internal static class StartingMenus
{
    public static IReadOnlyList<StartingMenu> All { get; } =
    [
        Menu("karahi",
            Category("Karahi", "کڑاہی",
                Dish("Chicken Karahi", "چکن کڑاہی", ("Half", 1_100), ("Full", 2_100)), Dish("Chicken White Karahi", "چکن وائٹ کڑاہی", ("Half", 1_250), ("Full", 2_400)),
                Dish("Mutton Karahi", "مٹن کڑاہی", ("Half", 1_900), ("Full", 3_600)), Dish("Chicken Handi", "چکن ہانڈی", ("Half", 1_200), ("Full", 2_300))),
            Category("BBQ", "بی بی کیو",
                Dish("Chicken Tikka", "چکن تکہ", ("Leg", 420), ("Chest", 450)), Dish("Seekh Kebab", "سیخ کباب", ("4 pieces", 600), ("8 pieces", 1_150)),
                Dish("Malai Boti", "ملائی بوٹی", 750), Dish("Reshmi Kebab", "ریشمی کباب", 700), Dish("Beef Boti", "بیف بوٹی", 850), Dish("BBQ Platter", "بی بی کیو پلیٹر", 2_800)),
            Category("Rice", "چاول",
                Dish("Chicken Biryani", "چکن بریانی", ("Single", 420), ("Double", 780)), Dish("Mutton Pulao", "مٹن پلاؤ", 850), Dish("Plain Rice", "سادہ چاول", 250)),
            Category("Vegetables and lentils", "سبزی اور دال",
                Dish("Daal Mash", "دال ماش", 380), Dish("Daal Chana", "دال چنا", 350), Dish("Mixed Vegetables", "مکس سبزی", 380), Dish("Palak Paneer", "پالک پنیر", 550)),
            Category("Tandoor", "تندور",
                Dish("Roti", "روٹی", 25), Dish("Naan", "نان", 40), Dish("Roghni Naan", "روغنی نان", 80), Dish("Garlic Naan", "گارلک نان", 110)),
            Category("Salads and raita", "سلاد اور رائتہ",
                Dish("Fresh Salad", "تازہ سلاد", 180), Dish("Mint Raita", "پودینہ رائتہ", 120)),
            Category("Drinks", "مشروبات",
                Dish("Mineral Water", "منرل واٹر", ("Small", 70), ("Large", 130)), Dish("Soft Drink", "سافٹ ڈرنک", ("Can", 130), ("1.5 litres", 260)),
                Dish("Fresh Lime", "فریش لائم", 220), Dish("Lassi", "لسی", 250), Dish("Tea", "چائے", 120)),
            Category("Desserts", "میٹھا",
                Dish("Kheer", "کھیر", 250), Dish("Gulab Jamun", "گلاب جامن", 220))),
        Menu("fast-food",
            Category("Burgers", "برگر",
                Dish("Zinger Burger", "زنگر برگر", 550), Dish("Chicken Burger", "چکن برگر", 420), Dish("Beef Burger", "بیف برگر", 650), Dish("Double Zinger", "ڈبل زنگر", 850)),
            Category("Pizza", "پیزا",
                Dish("Chicken Tikka Pizza", "چکن تکہ پیزا", ("Small", 750), ("Medium", 1_350), ("Large", 1_850)),
                Dish("Fajita Pizza", "فجیتا پیزا", ("Small", 750), ("Medium", 1_350), ("Large", 1_850)),
                Dish("Cheese Pizza", "چیز پیزا", ("Small", 650), ("Medium", 1_200), ("Large", 1_650))),
            Category("Rolls and shawarma", "رول اور شوارما",
                Dish("Chicken Shawarma", "چکن شوارما", 320), Dish("Zinger Shawarma", "زنگر شوارما", 420), Dish("Chicken Paratha Roll", "چکن پراٹھا رول", 380), Dish("Kebab Roll", "کباب رول", 350)),
            Category("Fried chicken", "فرائیڈ چکن",
                Dish("Fried Chicken", "فرائیڈ چکن", ("1 piece", 320), ("3 pieces", 900)), Dish("Hot Wings", "ہاٹ ونگز", ("6 pieces", 480), ("12 pieces", 900)), Dish("Nuggets", "نگٹس", 450)),
            Category("Sides", "سائیڈز",
                Dish("Fries", "فرائز", ("Regular", 220), ("Large", 350)), Dish("Loaded Fries", "لوڈڈ فرائز", 550), Dish("Coleslaw", "کول سلا", 150), Dish("Dip Sauce", "ڈپ ساس", 60)),
            Category("Deals", "ڈیلز",
                Dish("Zinger Deal", "زنگر ڈیل", 850), Dish("Family Deal", "فیملی ڈیل", 3_200)),
            Category("Drinks", "مشروبات",
                Dish("Soft Drink", "سافٹ ڈرنک", ("Can", 130), ("1.5 litres", 260)), Dish("Mineral Water", "منرل واٹر", 70), Dish("Mint Margarita", "منٹ مارگریٹا", 320))),
        Menu("cafe",
            Category("Hot drinks", "گرم مشروبات",
                Dish("Tea", "چائے", 180), Dish("Green Tea", "سبز چائے", 180), Dish("Espresso", "ایسپریسو", 380), Dish("Cappuccino", "کیپوچینو", ("Regular", 550), ("Large", 650)),
                Dish("Latte", "لاتے", ("Regular", 580), ("Large", 680)), Dish("Hot Chocolate", "ہاٹ چاکلیٹ", 620)),
            Category("Cold drinks", "ٹھنڈے مشروبات",
                Dish("Iced Latte", "آئسڈ لاتے", 680), Dish("Frappe", "فراپے", 750), Dish("Fresh Lime", "فریش لائم", 320), Dish("Chocolate Shake", "چاکلیٹ شیک", 650), Dish("Mineral Water", "منرل واٹر", 80)),
            Category("Breakfast", "ناشتہ",
                Dish("Omelette and Toast", "آملیٹ اور ٹوسٹ", 550), Dish("French Toast", "فرنچ ٹوسٹ", 650), Dish("Pancakes", "پین کیکس", 750), Dish("Halwa Puri", "حلوہ پوری", 450)),
            Category("Sandwiches", "سینڈوچ",
                Dish("Club Sandwich", "کلب سینڈوچ", 750), Dish("Grilled Chicken Sandwich", "گرلڈ چکن سینڈوچ", 780), Dish("Cheese Sandwich", "چیز سینڈوچ", 480)),
            Category("Cakes and pastries", "کیک اور پیسٹری",
                Dish("Chocolate Cake", "چاکلیٹ کیک", ("Slice", 420), ("1 kg", 2_400)), Dish("Cheesecake", "چیز کیک", 650), Dish("Croissant", "کروسانٹ", 380), Dish("Brownie", "براؤنی", 350),
                Dish("Chicken Patty", "چکن پیٹیز", 160)),
            Category("Bread and biscuits", "بریڈ اور بسکٹ",
                Dish("Milk Bread", "ملک بریڈ", 220), Dish("Cake Rusk", "کیک رسک", 350), Dish("Assorted Biscuits", "مکس بسکٹ", ("Half kg", 550), ("1 kg", 1_050)))),
    ];

    private static StartingMenu Menu(string name, params IEnumerable<MenuRow>[] categories) =>
        new(name, [.. categories.SelectMany(c => c).Select((row, i) => row with { Number = i + 1 })]);

    private static IEnumerable<MenuRow> Category(string name, string secondName, params IEnumerable<MenuRow>[] dishes) =>
        dishes.SelectMany(d => d).Select(row => row with { Category = name, CategorySecondName = secondName });

    private static MenuRow[] Dish(string name, string secondName, int price) => [new(0) { Name = name, SecondName = secondName, Price = Text(price) }];

    private static MenuRow[] Dish(string name, string secondName, params (string Size, int Price)[] sizes) =>
        [.. sizes.Select(s => new MenuRow(0) { Name = name, SecondName = secondName, Size = s.Size, Price = Text(s.Price) })];

    private static string Text(int price) => price.ToString(CultureInfo.InvariantCulture);
}
