using Engine.Contracts.Modules;
using Engine.Contracts.Security;
using Modules.Restaurant.Costs;
using Modules.Restaurant.Findings;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Reports;
using Modules.Restaurant.Tables;

namespace Modules.Restaurant;

/// <summary>Restaurants, cafes and fast food: tables, a menu with sizes and extras, and orders for them.</summary>
public sealed class RestaurantModule : IModule
{
    /// <summary>The name in the settings of a business.</summary>
    public const string ModuleName = "restaurant";

    /// <summary>Change dishes, sizes, extras and their prices.</summary>
    public const string ManageMenu = "restaurant.manage-menu";

    /// <summary>Change areas, tables, kitchens and bars.</summary>
    public const string ManageTables = "restaurant.manage-tables";

    /// <summary>See and change what dishes cost, and what they earn.</summary>
    public const string ManageCosts = "restaurant.manage-costs";

    /// <inheritdoc/>
    public string Name => ModuleName;

    /// <inheritdoc/>
    public int Version => 1;

    /// <inheritdoc/>
    public EngineVersionRange Engine { get; } = new(1, 1);

    /// <inheritdoc/>
    public void Register(IModuleRegistry registry)
    {
        registry.AddStructureStep("tables", TableStore.Structure);
        registry.AddStructureStep("menu", MenuStore.Structure);
        registry.AddStructureStep("places", PlaceStore.Structure);
        registry.AddStructureStep("tickets", TicketStore.Structure);
        registry.AddStructureStep("sent", SentStore.Structure);
        registry.AddStructureStep("paid", PaidOrderStore.Structure);
        registry.AddStructureStep("ticket-dates", TicketStore.Dates);
        registry.AddStructureStep("dish-dates", MenuStore.Dates);
        registry.AddStructureStep("costs", CostStore.Structure);
        registry.AddStructureStep("rooms", TableStore.Rooms);
        registry.AddStructureStep("menu-looks", MenuStore.Looks);
        registry.AddStructureStep("invoiced", InvoicedOrderStore.Structure);
        registry.AddSettings(
            "restaurant_areas", "restaurant_tables", "restaurant_menu_groups", "restaurant_dishes", "restaurant_sizes", "restaurant_extras",
            "restaurant_extra_groups", "restaurant_places", "restaurant_place_groups", "restaurant_costs",
            "restaurant_room_parts");

        registry.AddPermission(ManageMenu, "Change the menu and its prices", StaffRole.Owner);
        registry.AddPermission(ManageTables, "Change areas, tables and kitchen stations", StaffRole.Manager);

        registry.AddPermission(ManageCosts, "View and change item costs and profitability", StaffRole.Owner);
        registry.AddCommand(new SaveCostsHandler());
        registry.AddQuery(new ReadCostsHandler());
        registry.AddCommand(new SaveAreaHandler());
        registry.AddCommand(new SaveTableHandler());
        registry.AddCommand(new ArrangeAreaHandler());
        registry.AddCommand(new SaveMenuGroupHandler());
        registry.AddCommand(new SaveDishHandler());
        registry.AddCommand(new SaveExtraHandler());
        registry.AddCommand(new SavePlaceHandler());
        registry.AddCommand(new FinishKitchenTicketHandler());
        registry.AddQuery(new ListTablesHandler());
        registry.AddQuery(new ReadMenuHandler());
        registry.AddQuery(new ListPlacesHandler());
        registry.AddQuery(new ListKitchenTicketsHandler());

        registry.AddAttribute(new AttributeDefinition(OrderAttributes.Table, AttributeKind.Text, null));
        registry.AddAttribute(new AttributeDefinition(OrderAttributes.Waiter, AttributeKind.Text, null));
        registry.AddAttribute(new AttributeDefinition(OrderAttributes.Customer, AttributeKind.Text, null));
        registry.AddAttribute(new AttributeDefinition(OrderAttributes.Guests, AttributeKind.Number, null));
        registry.AddAttribute(new AttributeDefinition(LineAttributes.Extras, AttributeKind.Text, null));
        registry.AddAttribute(new AttributeDefinition(LineAttributes.Note, AttributeKind.Text, null));
        registry.AddCatalog(new MenuCatalog());
        registry.AddOrderCheck(new DishOrderCheck());
        registry.AddSaleCheck(new DishSaleCheck());
        registry.AddStartedWork(new SentWork());
        foreach (var type in KitchenSender.Events) registry.AddEventReaction(type, new KitchenSender());
        registry.AddEventReaction("order.split", new SplitReaction());
        registry.AddEventReaction("order.paid", new PaidOrderReaction());
        registry.AddEventReaction("order.invoiced", new PaidOrderReaction());
        registry.AddReceiptNotes(new TableNote());
        registry.AddReport(SalesByOrderReport.ByTable);
        registry.AddReport(SalesByOrderReport.ByWaiter);
        registry.AddReport(new SalesByDishReport());
        registry.AddReport(new KitchenTimesReport());
        registry.AddReport(new CancelledByWaiterReport());
        registry.AddReport(new ProfitByDishReport());
        registry.AddFindings(new ProfitFindings());
        registry.AddFindings(new KitchenFindings());
        registry.AddFindings(new DishFindings());
        registry.AddFindings(new WaiterFindings());

        foreach (var (name, english, urdu) in Words)
        {
            registry.AddLabel(name, "en", english);
            registry.AddLabel(name, "ur", urdu);
        }
    }

    /// <summary>What guests and staff call the engine's things.</summary>
    private static (string Name, string English, string Urdu)[] Words =>
    [
        ("Operator", "Cashier", "کیشیئر"),
        ("Station", "Counter", "کاؤنٹر"),
        ("Site", "Branch", "برانچ"),
        ("Contact", "Customer", "گاہک"),
        ("Table", "Table", "میز"),
    ];
}
