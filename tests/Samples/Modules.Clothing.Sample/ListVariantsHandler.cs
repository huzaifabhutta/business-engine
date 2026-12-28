using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Clothing.Sample;

internal sealed class ListVariantsHandler : IModuleQueryHandler<ListVariants, IReadOnlyList<Variant>>
{
    public string Permission => EnginePermissions.Sell;

    public Task<IReadOnlyList<Variant>> HandleAsync(ListVariants query, ModuleContext context, CancellationToken cancel) =>
        VariantTable.ReadAsync(context.Tables, query.ItemId, cancel);
}
