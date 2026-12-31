using System.Text.Json;
using Engine.Contracts.Security;
using Engine.Runtime;
using Engine.Runtime.Commands;
using Engine.Runtime.Json;
using Engine.Runtime.Modules;
using Engine.Runtime.Security;
using Engine.Runtime.Settings;
using Engine.Storage.Tests.Documents;
using Modules.Restaurant;
using Modules.SelfOrdering;

namespace Engine.Storage.Tests.Security;

/// <summary>Everything that each role may do, by the name of the command or query. Whoever adds one decides here who gets it.</summary>
public sealed class RoleTests
{
    private const string Everyone =
        "ListReports SetPin SignIn SignOut";

    private const string EveryoneButTechnicians =
        "AnswerRequest AskOwners CancelInvoice ChangeAvailability ChangeFulfilment ChangeOrder CloseDay CompleteSale EndCall FindContacts FindItems "
        + "FinishKitchenTicket FreeTable IssueInvoice IssuePaymentSlip IssueReceipt JoinOrders ListCalls ListChanges ListItems ListKitchenTickets ListOpenOrders ListPaidTables "
        + "ListPlaces ListRequests ListSales ListSoldOut ListStaffNames ListTables ListUnservedTickets ListWaitingJobs MarkJob MoveCash OfferCash OpenDrawer PlaceOrder "
        + "PrepareLines PriceInvoice PriceReturn PriceSale QueueJob ReadCatalog ReadClosing ReadCustomer ReadHealth ReadItemDescription ReadMenu "
        + "ReadOpenDay ReadOwnCash ReadOwnerQuestion ReadReceiptDesign ReadSyncState ReadTaxResult ReceiveCash ReceiveCustomerPayment ReceiveInvoicePayment SaveContact ServeTickets SplitOrder WithdrawQuestion";

    private const string TechniciansAndManagers =
        "ApproveDevice BlockDevice CheckTaxService ListDevices ListPrintPlaces ReadTaxConnection SaveTaxConnection";

    private const string Managers =
        "ApproveDiscount ArrangeArea ChangeStock ChooseAcceptance DrawCodes EnterTaxNumber ListCustomers ListSpots ReadAcceptance ReadDashboard "
        + "ReadFindings ReadPageLayout ReadTaxBacklog ReplaceCode ReturnGoods RunReport SaveArea SavePageLayout SavePlace SaveSpot SaveTable SearchActivity SendInvoiceAgain SetCreditLimit";

    private const string Owners =
        "ApplySettings ChangePermissions ChangePicture ChangeTaxRates CheckMenuRows DescribeItem GoLive ImportMenu ListStartingMenus ReadCosts ReadParts ReadPermissions "
        + "ReadSiteProfile RemoveStaffMember SaveCosts SaveDish SaveExtra SaveItem SaveMenuGroup SaveReceiptDesign SaveSiteProfile "
        + "SaveStaffMember SwitchModule SwitchPart";

    /// <summary>An update must not take anything away from people who already work, or give them more.</summary>
    [Theory]
    [InlineData(StaffRole.Technician, new[] { Everyone, TechniciansAndManagers })]
    [InlineData(StaffRole.Operator, new[] { Everyone, EveryoneButTechnicians })]
    [InlineData(StaffRole.Manager, new[] { Everyone, EveryoneButTechnicians, TechniciansAndManagers, Managers })]
    [InlineData(StaffRole.Owner, new[] { Everyone, EveryoneButTechnicians, TechniciansAndManagers, Managers, Owners })]
    public void The_roles_of_before_may_do_what_is_listed_here(StaffRole role, string[] expected) =>
        Assert.Equal(expected.SelectMany(e => e.Split(' ')).Order(StringComparer.Ordinal), AllowedTo(role));

    [Fact]
    public void An_assistant_takes_orders_and_their_payments_and_nothing_else_of_a_counter() => Assert.Equal(
        [
            "AnswerRequest", "AskOwners", "ChangeAvailability", "ChangeFulfilment", "ChangeOrder", "CompleteSale", "EndCall", "FindContacts", "FindItems", "FinishKitchenTicket", "FreeTable", "IssueInvoice", "IssueReceipt", "JoinOrders", "ListCalls",
            "ListChanges", "ListItems", "ListKitchenTickets", "ListOpenOrders", "ListPaidTables", "ListPlaces", "ListReports", "ListRequests", "ListSoldOut", "ListStaffNames", "ListTables", "ListUnservedTickets", "OfferCash", "PlaceOrder",
            "PrepareLines", "PriceInvoice", "PriceSale", "ReadCatalog", "ReadHealth", "ReadItemDescription", "ReadMenu", "ReadOwnCash", "ReadOwnerQuestion", "ReadSyncState", "ReadTaxResult", "ReceiveInvoicePayment", "SaveContact", "ServeTickets", "SetPin", "SignIn", "SignOut", "SplitOrder", "WithdrawQuestion",
        ],
        AllowedTo(StaffRole.Assistant));

    [Fact]
    public void A_preparer_sees_only_what_has_to_be_prepared() => Assert.Equal(
        [
            "ChangeAvailability", "FinishKitchenTicket", "ListChanges", "ListItems", "ListKitchenTickets", "ListPlaces", "ListReports", "ListSoldOut", "ListStaffNames", "ListUnservedTickets", "ReadMenu", "ServeTickets", "SetPin", "SignIn", "SignOut",
        ],
        AllowedTo(StaffRole.Preparer));

    [Fact]
    public void Staff_that_was_saved_by_an_older_version_has_no_exceptions()
    {
        var staff = JsonSerializer.Deserialize<StaffMember>("""{"userId":"0b7a4a53-7c0e-4b57-8a86-3f8f3b0f7a11","name":"Sana","role":"Operator"}""", EngineJson.Options)!;
        Assert.Equal((StaffRole.Operator, 0, 0), (staff.Role, staff.Given.Count, staff.Taken.Count));
    }

    private static IEnumerable<string> AllowedTo(StaffRole role)
    {
        var modules = new ModuleHost([new RestaurantModule(), new SelfOrderingModule()]);
        var active = modules.For(Sample.Settings(Enum.GetValues<StaffRole>().ToDictionary(r => r, _ => Guid.NewGuid())) with { Modules = [RestaurantModule.ModuleName, SelfOrderingModule.ModuleName] });
        var secrets = new SystemSecretSource();
        var handlers = EngineHandlers.CreateAll(new SystemIdSource(TimeProvider.System), secrets, new PinHasher(secrets), new NoticeList(), modules, TimeProvider.System);
        return new CommandEngine(null!, TimeProvider.System, modules, handlers).Handlers.OfType<ISiteCommandHandler>().Select(h => (h.CommandType, h.Permission, h.OtherPermission))
            .Concat(new Engine.Runtime.Queries.QueryEngine(null!, TimeProvider.System, modules, EngineHandlers.CreateQueries(modules)).Handlers.Select(h => (h.QueryType, h.Permission, h.OtherPermission)))
            .Where(h => new[] { h.Permission, h.OtherPermission }.OfType<string>().Any(p => RolePermissions.Has(role, p) || active.Allows(role, p))).Select(h => h.Item1.Name).Order(StringComparer.Ordinal);
    }
}
