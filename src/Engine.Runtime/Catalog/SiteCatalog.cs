using System.Globalization;
using Engine.Contracts.Catalog;
using Engine.Contracts.Sales;
using Engine.Core.Refusals;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Catalog;

/// <summary>What a site offers at one moment, and how it becomes an order.</summary>
internal sealed class SiteCatalog
{
    /// <summary>More than anybody orders at once. Beyond it, somebody only wants to disturb.</summary>
    private const int MostChoices = 50;

    private const decimal LargestQuantity = 100;

    /// <summary>Fits on a printed work slip and on a small screen.</summary>
    private const int LongestNote = 200;

    private readonly IReadOnlyDictionary<Guid, Item> _items;
    private readonly SiteMoment _moment;

    private SiteCatalog(CatalogContent content, IReadOnlyDictionary<Guid, Item> items, SiteMoment moment) => (Content, _items, _moment) = (content, items, moment);

    public CatalogContent Content { get; }

    public static async Task<SiteCatalog> ReadAsync(SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var active = await transaction.Items.ReadActiveAsync(cancel).ConfigureAwait(false);
        var offers = await moment.Modules.ReadCatalogAsync(moment, transaction, cancel).ConfigureAwait(false) ?? new CatalogOffers([], []) { WithOtherItems = true };
        var known = offers.Offers.Select(o => o.ItemId).ToHashSet();
        var others = offers.WithOtherItems ? active.Where(i => !known.Contains(i.ItemId)).Select(i => new CatalogOffer(i.ItemId, null, [new CatalogVariant(null, null, i.Price.Amount)], [])) : [];
        var (items, soldOut) = (active.ToDictionary(i => i.ItemId), await transaction.Items.ReadSoldOutAsync(moment.Time, cancel).ConfigureAwait(false));

        var descriptions = (await transaction.Items.ReadDescriptionsAsync(null, cancel).ConfigureAwait(false)).ToDictionary(d => d.ItemId);

        // A module does not know which items are no longer sold.
        CatalogEntry[] entries =
        [
            .. offers.Offers.Concat(others).Where(o => items.ContainsKey(o.ItemId)).Select(o => new CatalogEntry(
                o.ItemId, items[o.ItemId].Name, o.GroupId, [.. o.Variants.Select(v => v with { IsSoldOut = IsSoldOut(o.ItemId, v.VariantId) })], o.Options)
            {
                SecondName = items[o.ItemId].SecondName,
                Description = descriptions.GetValueOrDefault(o.ItemId)?.Text,
                PictureKey = descriptions.GetValueOrDefault(o.ItemId)?.PictureKey,
            }),
        ];
        var used = entries.Select(e => e.GroupId).ToHashSet();
        return new SiteCatalog(new CatalogContent([.. offers.Groups.Where(g => used.Contains(g.GroupId))], entries), items, moment);

        bool IsSoldOut(Guid itemId, Guid? variantId) => soldOut.Any(s => s.ItemId == itemId && (s.VariantId is null || s.VariantId == variantId));
    }

    /// <summary>Makes the same lines as the staff would, for a customer whom nobody sees.</summary>
    /// <param name="choices">What the customer chose.</param>
    /// <param name="ids">Gives the lines their IDs.</param>
    public IReadOnlyList<SaleLine> CreateLines(IReadOnlyList<CatalogChoice> choices, IIdSource ids)
    {
        if (choices.Count > MostChoices) throw new RefusedException("choice.too-many", "This is too much for one order.");
        if (choices.FirstOrDefault(c => c.Quantity > LargestQuantity || c.Quantity != decimal.Truncate(c.Quantity)) is { } choice)
            throw new RefusedException("choice.quantity-invalid", $"The quantity of {Content.Entries.FirstOrDefault(e => e.ItemId == choice.ItemId)?.Name ?? "something"} is not possible.");
        return [.. choices.Select(c => CreateLine(c, ids.Create()))];
    }

    /// <summary>Makes a line of a sale, with the price of now.</summary>
    /// <param name="choice">What was chosen.</param>
    /// <param name="lineId">The ID of the line.</param>
    public SaleLine CreateLine(CatalogChoice choice, Guid lineId)
    {
        var entry = Content.Entries.FirstOrDefault(e => e.ItemId == choice.ItemId)
            ?? throw new RefusedException("choice.not-offered", "Something in this order is no longer offered.");
        var options = entry.Options.Where(o => choice.OptionIds.Contains(o.OptionId)).ToArray();
        if (entry.Variants.FirstOrDefault(v => v.VariantId == choice.VariantId) is not { } variant || options.Length != choice.OptionIds.Count)
            throw new RefusedException("choice.not-offered", $"{entry.Name} is no longer offered like this.");
        if (choice.Quantity <= 0)
            throw new RefusedException("choice.quantity-invalid", $"The quantity of {entry.Name} is not possible.");
        if (choice.Note?.Length > LongestNote) throw new RefusedException("choice.note-long", $"The note for {entry.Name} is too long.");

        var price = variant.Price + options.Sum(o => o.Price);
        if (choice.Price != price)
            throw new RefusedException("choice.price-changed", string.Create(CultureInfo.InvariantCulture, $"The price of {entry.Name} is now Rs {price:0.##}."));
        var name = string.Join(", ", new[] { entry.Name, variant.Name }.Concat(options.Select(o => o.Name)).Where(part => !string.IsNullOrEmpty(part)));
        var note = string.IsNullOrWhiteSpace(choice.Note) ? null : choice.Note.Trim();
        var attributes = _moment.Modules.DescribeChoice([.. options.Select(o => o.OptionId)], note);
        return new SaleLine(lineId, entry.ItemId, variant.VariantId, null, name, choice.Quantity, price, 0, _items[entry.ItemId].TaxCategory)
        {
            Attributes = attributes.Count > 0 ? attributes : null,
        };
    }
}
