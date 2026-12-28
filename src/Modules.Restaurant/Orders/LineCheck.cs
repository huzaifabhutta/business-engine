using Engine.Contracts.Modules;
using Engine.Contracts.Sales;
using Modules.Restaurant.Menu;

namespace Modules.Restaurant.Orders;

/// <summary>Compares a line with the menu as it is now.</summary>
internal static class LineCheck
{
    /// <summary>Returns null if the line is right, or the reason why not.</summary>
    public static async Task<string?> CheckAsync(SaleLine line, IModuleTables tables, CancellationToken cancel)
    {
        var chosen = line.Attributes?.GetValueOrDefault(LineAttributes.Extras);
        var prices = await MenuStore.FindPricesAsync(line.ItemId, tables, cancel).ConfigureAwait(false);
        if (prices is null)
            return line.VariantId is null && string.IsNullOrEmpty(chosen) ? null : $"{line.Name} is not on the menu.";
        if (!prices.IsShown) return $"{line.Name} is not on the menu at the moment.";
        if (line.VariantId is not { } size) return $"Please choose a size for {line.Name}.";
        if (!prices.Sizes.TryGetValue(size, out var price)) return $"{line.Name} is no longer sold in this size.";

        foreach (var extra in Split(chosen))
        {
            if (!Guid.TryParse(extra, out var id) || !prices.Extras.TryGetValue(id, out var added)) return $"An extra of {line.Name} is not offered any more.";
            price += added;
        }

        return line.UnitPrice == price ? null : $"The price of {line.Name} is now Rs {price:0.##}. Please add it again.";
    }

    private static IEnumerable<string> Split(string? extras) =>
        string.IsNullOrEmpty(extras) ? [] : extras.Split(',').Distinct(StringComparer.OrdinalIgnoreCase);
}
