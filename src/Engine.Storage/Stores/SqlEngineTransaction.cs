using System.Data.Common;
using Engine.Contracts.Modules;
using Engine.Runtime.Modules;
using Engine.Runtime.Storage;

namespace Engine.Storage.Stores;

/// <summary>One transaction on either database. Leaving it without a commit undoes everything.</summary>
internal sealed class SqlEngineTransaction : IEngineTransaction
{
    private readonly DbConnection _connection;
    private readonly DbTransaction _transaction;
    private readonly SqlScope _scope;

    public SqlEngineTransaction(DbConnection connection, DbTransaction transaction, SqlScope scope)
    {
        _connection = connection;
        _transaction = transaction;
        _scope = scope;
        Commands = new SqlCommandLog(scope);
        Counters = new SqlCounterStore(scope);
        Audit = new SqlAuditLog(scope);
        Settings = new SqlSettingsStore(scope);
        Devices = new SqlDeviceStore(scope);
        Staff = new SqlStaffStore(scope);
        Orders = new SqlOrderStore(scope);
        Documents = new SqlDocumentStore(scope);
        Invoices = new SqlInvoiceStore(scope);
        Tax = new SqlTaxStore(scope);
        Reports = new SqlReportStore(scope);
        Receipts = new SqlReceiptStore(scope);
        Jobs = new SqlJobStore(scope);
        Cash = new SqlCashStore(scope);
        Closings = new SqlClosingStore(scope);
        Stock = new SqlStockStore(scope);
        Customers = new SqlCustomerStore(scope);
        Items = new SqlItemStore(scope);
        Events = new SqlEventLog(scope, Counters);
        SyncState = new SqlSyncStateStore(scope);
        Health = new SqlHealthStore(scope);
        Recovery = new SqlRecoveryStore(scope);
        Online = new SqlOnlineStore(scope);
        Settlements = new SqlSettlementStore(scope);
        Requests = new SqlRequestStore(scope);
        Waiting = new SqlWaitingStore(scope);
        Calls = new SqlCallStore(scope);
        Discounts = new SqlDiscountStore(scope);
        Questions = new SqlQuestionStore(scope);
        Licence = new SqlLicenceStore(scope);
        Pages = new SqlPageStore(scope);
    }

    /// <summary>Work that belongs to saving on this kind of database.</summary>
    public Func<Task>? BeforeCommit { get; init; }

    public ICommandLog Commands { get; }

    public IAuditLog Audit { get; }

    public ISettingsStore Settings { get; }

    public ICounterStore Counters { get; }

    public IDeviceStore Devices { get; }

    public IStaffStore Staff { get; }

    public IOrderStore Orders { get; }

    public IRequestStore Requests { get; }

    public IWaitingStore Waiting { get; }

    public ICallStore Calls { get; }

    public IDiscountStore Discounts { get; }

    public IQuestionStore Questions { get; }

    /// <inheritdoc/>
    public ILicenceStore Licence { get; }

    public IDocumentStore Documents { get; }

    public IInvoiceStore Invoices { get; }

    public ITaxStore Tax { get; }

    public IReportStore Reports { get; }

    public IReceiptStore Receipts { get; }

    public IJobStore Jobs { get; }

    public ICashStore Cash { get; }

    public IClosingStore Closings { get; }

    public IStockStore Stock { get; }

    public ICustomerStore Customers { get; }

    public IItemStore Items { get; }

    public IEventLog Events { get; }

    public ISyncStateStore SyncState { get; }

    public IHealthStore Health { get; }

    public IRecoveryStore Recovery { get; }

    public IOnlineStore Online { get; }

    public ISettlementStore Settlements { get; }

    /// <inheritdoc/>
    public IPageStore Pages { get; }

    public IModuleTables OpenTables(ModuleStructure owner) => new SqlModuleTables(_scope, owner.Module);

    // From here on it cannot be cancelled. Otherwise nobody would know whether it was saved.
    public async Task CommitAsync()
    {
        if (BeforeCommit is not null) await BeforeCommit().ConfigureAwait(false);
        await _transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await _transaction.DisposeAsync().ConfigureAwait(false);
        await _connection.DisposeAsync().ConfigureAwait(false);
    }
}
