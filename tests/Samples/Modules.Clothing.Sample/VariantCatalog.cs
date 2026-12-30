using Engine.Contracts.Catalog;
using Engine.Contracts.Modules;

namespace Modules.Clothing.Sample;

/// <summary>Offers each item in its sizes and colours. An item without them is offered as it is.</summary>
internal sealed class VariantCatalog : ICatalogSource
{
    public async ValueTask<CatalogOffers> ReadAsync(ModuleContext context, CancellationToken cancel)
    {
        var variants = await VariantTable.ReadAllAsync(context.Tables, cancel).ConfigureAwait(false);
        return new CatalogOffers(
            [], [.. variants.GroupBy(v => v.ItemId).Select(item => new CatalogOffer(item.Key, null, [.. item.Select(v => new CatalogVariant(v.VariantId, $"{v.Size}, {v.Colour}", v.Price))], []))])
        {
            WithOtherItems = true,
        };
    }

    public IReadOnlyDictionary<string, string> Describe(IReadOnlyList<Guid> optionIds, string? note) =>
        note is null ? new Dictionary<string, string>() : new Dictionary<string, string> { [ChoiceAttributes.Note] = note };
}
