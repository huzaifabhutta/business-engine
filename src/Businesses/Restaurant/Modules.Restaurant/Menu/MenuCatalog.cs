using Engine.Contracts.Catalog;
using Engine.Contracts.Modules;
using Modules.Restaurant.Orders;

namespace Modules.Restaurant.Menu;

/// <summary>Shows the menu to customers: sizes to choose from, and extras to add.</summary>
internal sealed class MenuCatalog : ICatalogSource
{
    public async ValueTask<CatalogOffers> ReadAsync(ModuleContext context, CancellationToken cancel)
    {
        var groups = (await MenuStore.ReadGroupsAsync(context.Tables, cancel).ConfigureAwait(false)).Where(g => g.IsActive).ToArray();
        var dishes = await MenuStore.ReadDishesAsync(context.Tables, cancel).ConfigureAwait(false);
        var extras = (await MenuStore.ReadExtrasAsync(context.Tables, cancel).ConfigureAwait(false)).Where(e => e.IsActive).ToArray();
        return new CatalogOffers(
            [.. groups.Select(g => new CatalogGroup(g.GroupId, g.Name) { SecondName = g.SecondName, Color = g.Color })],
            [
                .. from g in groups
                   from d in dishes
                   where d.GroupId == g.GroupId && d.IsActive && d.Sizes.Count > 0
                   select new CatalogOffer(
                       d.ItemId, g.GroupId, [.. d.Sizes.Select(s => new CatalogVariant(s.SizeId, s.Name, s.Price))],
                       [.. extras.Where(e => e.GroupIds.Contains(g.GroupId)).Select(e => new CatalogOption(e.ExtraId, e.Name, e.Price))]),
            ]);
    }

    public IReadOnlyDictionary<string, string> Describe(IReadOnlyList<Guid> optionIds, string? note)
    {
        var attributes = new Dictionary<string, string>();
        if (optionIds.Count > 0) attributes[LineAttributes.Extras] = string.Join(',', optionIds);
        if (note is not null) attributes[LineAttributes.Note] = note;
        return attributes;
    }
}
