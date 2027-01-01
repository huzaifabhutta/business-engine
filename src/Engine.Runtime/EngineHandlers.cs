using Engine.Contracts.Notices;
using Engine.Contracts.Tax;
using Engine.Runtime.Approvals;
using Engine.Runtime.Audit;
using Engine.Runtime.Calls;
using Engine.Runtime.Cash;
using Engine.Runtime.Catalog;
using Engine.Runtime.Changes;
using Engine.Runtime.Commands;
using Engine.Runtime.Customers;
using Engine.Runtime.Devices;
using Engine.Runtime.Documents;
using Engine.Runtime.Findings;
using Engine.Runtime.Health;
using Engine.Runtime.Items;
using Engine.Runtime.Items.Presentation;
using Engine.Runtime.Jobs;
using Engine.Runtime.Licences;
using Engine.Runtime.Modules;
using Engine.Runtime.Online;
using Engine.Runtime.Orders;
using Engine.Runtime.Pages;
using Engine.Runtime.Queries;
using Engine.Runtime.Receipts;
using Engine.Runtime.Recovery;
using Engine.Runtime.Reports;
using Engine.Runtime.Requests;
using Engine.Runtime.Returns;
using Engine.Runtime.Sales;
using Engine.Runtime.Security;
using Engine.Runtime.Settings;
using Engine.Runtime.Settlements;
using Engine.Runtime.Stock;
using Engine.Runtime.Sync;
using Engine.Runtime.Taxes;

namespace Engine.Runtime;

/// <summary>Everything the engine itself can carry out.</summary>
public static class EngineHandlers
{
    /// <summary>Creates one handler for each command.</summary>
    /// <param name="ids">Gives new IDs.</param>
    /// <param name="secrets">Gives random keys.</param>
    /// <param name="hasher">Makes the hashes of PINs.</param>
    /// <param name="notices">Where warnings go.</param>
    /// <param name="modules">The modules that can be switched on.</param>
    /// <param name="time">The clock.</param>
    /// <param name="connectors">The tax authorities that the program can send to.</param>
    /// <param name="live">Begins the real records of a site, or null where no site can go live.</param>
    /// <param name="licences">Checks whether something new may begin, or null if this program asks for no licence.</param>
    /// <returns>All handlers.</returns>
    public static IReadOnlyList<ICommandHandler> CreateAll(IIdSource ids, ISecretSource secrets, PinHasher hasher, INoticeReceiver notices, ModuleHost modules, TimeProvider time,
        IReadOnlyList<ITaxConnector>? connectors = null, ILiveStart? live = null, LicenceGuard? licences = null)
    {
        var recorder = new DocumentRecorder(notices);
        return
        [
            new SetUpSiteHandler(hasher, modules), new RequestDeviceHandler(), new ApproveDeviceHandler(), new BlockDeviceHandler(),
            new SignInHandler(secrets), new SignOutHandler(), new SetPinHandler(hasher),
            new ApplySettingsHandler(modules), new SwitchModuleHandler(modules), new SwitchPartHandler(modules), new SaveSiteProfileHandler(), new SaveReceiptDesignHandler(), new SavePageLayoutHandler(), new ChangeTaxRatesHandler(), new ReceiveSettingsHandler(time, modules), new ContinueSiteHandler(time), new RenewAccessHandler(hasher), new RecoverRecordsHandler(time), new SaveStaffMemberHandler(), new ChangePermissionsHandler(), new RemoveStaffMemberHandler(), new SaveItemHandler(), new DescribeItemHandler(), new ChangePictureHandler(), new ChangeAvailabilityHandler(), new SaveContactHandler(), new SetCreditLimitHandler(), new IssuePaymentSlipHandler(),
            new PlaceOrderHandler(licences), new ChangeOrderHandler(), new JoinOrdersHandler(), new SplitOrderHandler(), new ChangeFulfilmentHandler(),
            new AnswerRequestHandler(licences), new ReceiveRequestsHandler(licences), new ReceiveLicenceHandler(licences), new EndCallHandler(),
            new ApproveDiscountHandler(), new AskOwnersHandler(), new WithdrawQuestionHandler(), new CompleteSaleHandler(ids, recorder, licences), new ReturnGoodsHandler(ids, recorder),
            new IssueInvoiceHandler(ids, recorder), new ReceiveInvoicePaymentHandler(ids, recorder), new CancelInvoiceHandler(ids, recorder),
            new MoveCashHandler(), new OpenDrawerHandler(), new ChangeStockHandler(), new ReceiveCustomerPaymentHandler(), new CloseDayHandler(), new OfferCashHandler(), new ReceiveCashHandler(),
            new StartTaxRequestHandler(), new RecordTaxResultHandler(time), new SendInvoiceAgainHandler(), new EnterTaxNumberHandler(connectors ?? []),
            new SaveTaxConnectionHandler(connectors ?? []), new GoLiveHandler(connectors ?? [], live, licences),
            new IssueReceiptHandler(), new QueueJobHandler(), new MarkJobHandler(), new RecordJobStateHandler(time),
        ];
    }

    /// <summary>What is only possible over the internet, in the cloud.</summary>
    /// <param name="ids">Creates new IDs.</param>
    /// <param name="secrets">Gives chance.</param>
    /// <param name="hasher">Turns passwords into slow hashes.</param>
    /// <param name="box">Encrypts the secrets of the second step.</param>
    /// <param name="time">The clock.</param>
    /// <returns>One handler for each command.</returns>
    public static IReadOnlyList<ICommandHandler> CreateOnline(IIdSource ids, ISecretSource secrets, PinHasher hasher, SecretBox box, TimeProvider time)
    {
        var maker = new InvitationMaker(secrets, box, time);
        return
        [
            new RegisterBusinessHandler(maker), new ConnectComputerHandler(time), new ChangeLicenceHandler(time),
            new AddSiteHandler(secrets, time), new GiveConnectionCodeHandler(secrets, time),
            new InviteFirstOwnerHandler(maker), new InviteOwnerHandler(maker), new JoinOnlineHandler(secrets, hasher, box, time),
            new SignInOnlineHandler(secrets, box, time), new CopyReceiptHandler(),
            new AllowSupportHandler(secrets, ids), new EndSupportHandler(), new VisitBusinessHandler(secrets, time),
            new EnterSettlementHandler(), new ImportSettlementsHandler(), new SaveSettlementTermsHandler(),
            new MatchSettlementHandler(), new UndoSettlementMatchHandler(), new SetSettlementAsideHandler(), new BringSettlementBackHandler(),
            new RequestOrderHandler(ids), new RequestChoicesHandler(ids), new WithdrawRequestHandler(), new AnswerRequestsHandler(),
            new CallStaffHandler(), new EndCallsHandler(), new AnswerOwnerQuestionHandler(),
        ];
    }

    /// <summary>Creates one handler for each query.</summary>
    /// <param name="modules">The modules that can be switched on.</param>
    /// <param name="connectors">The tax authorities that the program can send to.</param>
    /// <param name="licences">Knows the licence, or null if this program asks for none.</param>
    /// <returns>All handlers.</returns>
    public static IReadOnlyList<IQueryHandler> CreateQueries(
        ModuleHost modules, IReadOnlyList<ITaxConnector>? connectors = null, LicenceGuard? licences = null) =>
    [
        new ReadClosingHandler(), new ListDevicesHandler(),
        new RunReportHandler(), new ListReportsHandler(), new ReadDashboardHandler(), new ReadFindingsHandler(), new PriceSaleHandler(), new PriceInvoiceHandler(), new PriceReturnHandler(), new ListSalesHandler(), new ReadOpenDayHandler(), new ReadOwnCashHandler(),
        new FindItemsHandler(), new ListItemsHandler(), new ListSoldOutHandler(), new ReadCatalogHandler(), new PrepareLinesHandler(), new ReadItemDescriptionHandler(), new FindContactsHandler(), new ListCustomersHandler(), new ReadCustomerHandler(), new ListOpenOrdersHandler(), new ListRequestsHandler(), new ListCallsHandler(), new ReadOwnerQuestionHandler(), new ListWaitingJobsHandler(), new ListChangesHandler(),
        new ReadSyncStateHandler(), new ReadSiteProfileHandler(), new ReadReceiptDesignHandler(), new ReadPageLayoutHandler(), new ListStaffNamesHandler(), new ReadHealthHandler(licences), new ReadTaxResultHandler(), new ReadTaxBacklogHandler(),
        new ReadTaxConnectionHandler(connectors ?? []), new CheckTaxServiceHandler(connectors ?? []), new ReadPartsHandler(modules), new ReadPermissionsHandler(), new SearchActivityHandler(modules),
    ];

    /// <summary>What can only be asked over the internet, in the cloud.</summary>
    /// <returns>One handler for each query.</returns>
    public static IReadOnlyList<IQueryHandler> CreateOnlineQueries() =>
    [
        new ListSitesHandler(), new CompareSitesHandler(), new ListOwnerQuestionsHandler(), new ReadSampleReceiptHandler(), new ReadNightHandler(), new ReadSupportHandler(), new ReadConnectionHandler(), new ReadStatementHandler(),
        new ReadSettlementsHandler(), new ReadMissingMoneyHandler(),
    ];
}
