namespace App.Site.Demonstration;

/// <summary>
/// An invented menu. All prices are multiples of 25, so with 16% and 8% tax every bill is in whole rupees, as guests are used to.
/// </summary>
internal static class DemoMenu
{
    /// <summary>The kitchen that became slower.</summary>
    public const string MainKitchen = "Main kitchen";

    /// <summary>The place that became faster.</summary>
    public const string Bar = "Bar";

    /// <summary>The kitchens, and the parts of the menu that they make.</summary>
    public static IReadOnlyList<(string Name, string[] Groups)> Places { get; } =
    [
        (MainKitchen, ["Karahi & Handi", "Rice", "Starters"]), ("BBQ & Tandoor", ["BBQ", "Tandoor"]), (Bar, ["Drinks", "Desserts"]),
    ];

    /// <summary>The parts of the menu in their order, with a number that says how often guests choose from each.</summary>
    public static IReadOnlyList<(string Name, int Weight, DemoDish[] Dishes)> Groups { get; } =
    [
        ("Karahi & Handi", 5,
        [
            new("Chicken Karahi", ("Half", 950), ("Full", 1_800)), new("Mutton Karahi", ("Half", 1_750), ("Full", 3_400)) { CostPercent = 64 },
            new("White Karahi", ("Half", 1_050), ("Full", 1_950)) { Early = 170, Late = 40 }, new("Chicken Handi", ("Half", 1_100), ("Full", 2_050)),
            new("Paneer Handi", ("Half", 900), ("Full", 1_650)), new("Daal Makhani", 475), new("Palak Paneer", 650),
        ]),
        ("BBQ", 5,
        [
            new("Chicken Tikka", 450), new("Malai Boti", 750) { Late = 260 }, new("Seekh Kebab", 700), new("Reshmi Kebab", 775), new("Beef Bihari Boti", 950),
            new("Mutton Chops", 1_650) { CostPercent = 56 }, new("BBQ Platter", ("Two", 2_400), ("Four", 4_500)),
        ]),
        ("Rice", 3, [new("Chicken Biryani", 450), new("Mutton Pulao", 850), new("Egg Fried Rice", 525) { Early = 0, Late = 0 }, new("Plain Rice", 250)]),
        ("Starters", 2, [new("Finger Fish", 975), new("Chicken Corn Soup", 350), new("Fries", 300), new("Fresh Salad", 200), new("Raita", 125)]),
        ("Tandoor", 6, [new("Naan", 50), new("Roghni Naan", 100), new("Garlic Naan", 125), new("Tandoori Roti", 25), new("Cheese Naan", 350)]),
        ("Drinks", 5,
        [
            new("Mint Margarita", 300), new("Sweet Lassi", 275), new("Soft Drink", 125), new("Mineral Water", ("Small", 75), ("Large", 125)),
            new("Doodh Patti", 150), new("Kashmiri Chai", 250),
        ]),
        ("Desserts", 1, [new("Kheer", 250), new("Gulab Jamun", 200), new("Kulfa Falooda", 400) { CostPercent = 110 }]),
    ];

    /// <summary>What can be added to a dish of a part of the menu.</summary>
    public static IReadOnlyList<(string Name, decimal Price, string Group)> Extras { get; } =
        [("Butter", 125, "Karahi & Handi"), ("Boneless", 250, "Karahi & Handi"), ("Extra Raita", 50, "Rice"), ("Extra Chutney", 25, "BBQ")];
}
