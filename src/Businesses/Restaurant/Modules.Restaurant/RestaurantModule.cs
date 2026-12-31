using Engine.Contracts.Modules;
using Engine.Contracts.Security;
using Modules.Restaurant.Costs;
using Modules.Restaurant.Findings;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Menu.Rows;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Reports;
using Modules.Restaurant.Tables;

namespace Modules.Restaurant;

/// <summary>Restaurants, cafes and fast food: tables, a menu with sizes and extras, and orders for them.</summary>
public sealed class RestaurantModule : IModule
{
    /// <summary>The name in the settings of a business.</summary>
    public const string ModuleName = "restaurant";

    /// <summary>The part with rooms and tables. Without it, orders have no table.</summary>
    public const string TableService = "restaurant.tables";

    /// <summary>The part with the screens of the kitchens. Without it, tickets are printed only.</summary>
    public const string KitchenDisplay = "restaurant.display";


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
        registry.AddStructureStep("serving", TicketStore.Serving);
        registry.AddStructureStep("paid-tables", PaidTableStore.Structure);
        registry.AddSettings(
            "restaurant_areas", "restaurant_tables", "restaurant_menu_groups", "restaurant_dishes", "restaurant_sizes", "restaurant_extras",
            "restaurant_extra_groups", "restaurant_places", "restaurant_place_groups", "restaurant_costs",
            "restaurant_room_parts");

        registry.AddPermission(ManageTables, "Change areas, tables and kitchen stations", StaffRole.Manager);

        registry.AddPermission(ManageCosts, "View and change item costs and profitability", StaffRole.Owner);
        registry.AddCommand(new SaveCostsHandler());
        registry.AddQuery(new ReadCostsHandler());
        registry.AddCommand(new SaveMenuGroupHandler());
        registry.AddCommand(new SaveDishHandler());
        registry.AddCommand(new SaveExtraHandler());
        registry.AddCommand(new ImportMenuHandler());
        registry.AddQuery(new CheckMenuRowsHandler());
        registry.AddQuery(new ListStartingMenusHandler());
        registry.AddCommand(new SavePlaceHandler());
        registry.AddQuery(new ReadMenuHandler());
        registry.AddQuery(new ListPlacesHandler());
        registry.AddQuery(new ListPrintPlacesHandler());
        registry.AddQuery(new ListPaidTablesHandler());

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
        registry.AddReceiptNotes(new CustomerNote());
        registry.AddReport(SalesByOrderReport.ByWaiter);
        registry.AddReport(new SalesByDishReport());
        registry.AddReport(new ProfitByDishReport());
        registry.AddFindings(new ProfitFindings());
        registry.AddFindings(new DishFindings());
        RegisterTables(registry.AddPart("tables"));
        RegisterDisplay(registry.AddPart("display"));

        foreach (var (name, english, urdu) in Words)
        {
            registry.AddLabel(name, "en", english);
            registry.AddLabel(name, "ur", urdu);
        }
    }

    private static void RegisterTables(IModuleRegistry part)
    {
        part.AddCommand(new SaveAreaHandler());
        part.AddCommand(new SaveTableHandler());
        part.AddCommand(new ArrangeAreaHandler());
        part.AddQuery(new ListTablesHandler());
        part.AddCommand(new FreeTableHandler());
        part.AddAttribute(new AttributeDefinition(OrderAttributes.Table, AttributeKind.Text, null));
        part.AddOrderCheck(new TableCheck());
        part.AddReceiptNotes(new TableNote());
        part.AddReport(SalesByOrderReport.ByTable);
        part.AddOpenWork(new OccupiedTables());
    }

    private static void RegisterDisplay(IModuleRegistry part)
    {
        part.AddCommand(new FinishKitchenTicketHandler());
        part.AddCommand(new ServeTicketsHandler());
        part.AddQuery(new ListKitchenTicketsHandler());
        part.AddQuery(new ListUnservedTicketsHandler());
        part.AddReport(new KitchenTimesReport());
        part.AddReport(new CancelledByWaiterReport());
        part.AddFindings(new KitchenFindings());
        part.AddFindings(new WaiterFindings());
        part.AddOpenWork(new UnfinishedTickets());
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
