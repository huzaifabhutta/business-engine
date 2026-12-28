using Engine.Contracts.Modules;
using Engine.Contracts.Sales;

namespace Modules.Clothing.Sample;

/// <summary>An item that has sizes can only be sold in one of them.</summary>
internal sealed class VariantCheck : ISaleCheck
{
    public async ValueTask<string?> CheckAsync(SaleDraft sale, ModuleContext context, CancellationToken cancel)
    {
        foreach (var line in sale.Lines)
        {
            var variants = await VariantTable.ReadAsync(context.Tables, line.ItemId, cancel).ConfigureAwait(false);
            if (variants.Count > 0 && variants.All(v => v.VariantId != line.VariantId)) return $"Please choose a size for {line.Name}.";
        }

        return null;
    }
}
