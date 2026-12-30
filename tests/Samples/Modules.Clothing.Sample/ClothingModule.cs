using Engine.Contracts.Modules;
using Engine.Contracts.Security;

namespace Modules.Clothing.Sample;

/// <summary>Sizes and colours for clothes. Only for tests: it shows that a new kind of business needs no change to the engine.</summary>
public sealed class ClothingModule : IModule
{
    public const string ModuleName = "clothing";
    public const string ManageVariants = "clothing.manage-variants";

    public string Name => ModuleName;

    public int Version => 1;

    public EngineVersionRange Engine { get; } = new(1, 1);

    public void Register(IModuleRegistry registry)
    {
        registry.AddStructureStep(
            "variants",
            """
            CREATE TABLE clothing_variants (
              business_id {id} NOT NULL,
              variant_id {id} NOT NULL,
              item_id {id} NOT NULL,
              size TEXT NOT NULL,
              colour TEXT NOT NULL,
              price_paisa BIGINT NOT NULL,
              sold_thousandths BIGINT NOT NULL,
              PRIMARY KEY (business_id, variant_id),
              UNIQUE (business_id, item_id, size, colour)
            );
            --@ open clothing_variants
            """);
        registry.AddPermission(ManageVariants, "Change sizes and colours", StaffRole.Manager);
        registry.AddCommand(new SaveVariantHandler());
        registry.AddQuery(new ListVariantsHandler());
        registry.AddCatalog(new VariantCatalog());
        registry.AddSaleCheck(new VariantCheck());
        registry.AddEventReaction("sale.completed", new SoldCounter(1));
        registry.AddEventReaction("sale.returned", new SoldCounter(-1));
        registry.AddAttribute(new AttributeDefinition("season", AttributeKind.Choice, ["Summer", "Winter"]));
        registry.AddLabel("Item", "en", "Article");
        registry.AddReceiptNotes(new ExchangeNote());
        registry.AddReport(new SalesBySizeReport());
    }
}
