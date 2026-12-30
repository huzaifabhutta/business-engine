using Engine.Contracts.Commands;
using Engine.Contracts.Modules;

namespace Modules.Clothing.Sample;

internal sealed class SaveVariantHandler : IModuleCommandHandler<SaveVariant, Guid>
{
    public string Permission => ClothingModule.ManageVariants;

    public async Task<Guid> HandleAsync(SaveVariant command, ModuleContext context, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(command.Size)) throw new CommandRefusedException("clothing.size-missing", "Please give a size.");
        await context.Tables.ExecuteAsync(
            """
            INSERT INTO clothing_variants (business_id, variant_id, item_id, size, colour, price_paisa, sold_thousandths)
            VALUES (@business, @variant, @item, @size, @colour, @price, 0)
            ON CONFLICT (business_id, variant_id) DO UPDATE SET size = excluded.size, colour = excluded.colour, price_paisa = excluded.price_paisa
            """,
            cancel, ("variant", command.VariantId), ("item", command.ItemId), ("size", command.Size), ("colour", command.Colour), ("price", (long)(command.Price * 100))).ConfigureAwait(false);
        return command.VariantId;
    }
}
