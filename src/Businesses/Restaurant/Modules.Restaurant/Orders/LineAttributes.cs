using Engine.Contracts.Catalog;

namespace Modules.Restaurant.Orders;

/// <summary>What this module writes on a line of an order.</summary>
public static class LineAttributes
{
    /// <summary>The IDs of the chosen extras, with a comma between them.</summary>
    public const string Extras = "extras";

    /// <summary>A wish for the kitchen, such as "less spicy".</summary>
    public const string Note = ChoiceAttributes.Note;
}
