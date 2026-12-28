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
            INSERT INTO clothing_variants (business_id, variant_id, item_id, size, colour, sold_thousandths)
            VALUES (@business, @variant, @item, @size, @colour, 0)
            ON CONFLICT (business_id, variant_id) DO UPDATE SET size = excluded.size, colour = excluded.colour
            """,
            cancel, ("variant", command.VariantId), ("item", command.ItemId), ("size", command.Size), ("colour", command.Colour)).ConfigureAwait(false);
        return command.VariantId;
    }
}
