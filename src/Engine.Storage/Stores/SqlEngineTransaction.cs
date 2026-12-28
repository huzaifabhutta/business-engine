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
        Settings = new SqlSettingsStore(scope, Counters);
        Devices = new SqlDeviceStore(scope);
        Staff = new SqlStaffStore(scope);
        Orders = new SqlOrderStore(scope);
        Documents = new SqlDocumentStore(scope);
        SaleRecords = new SqlSaleRecordStore(scope);
        Receipts = new SqlReceiptStore(scope);
        Tickets = new SqlTicketStore(scope);
        Cash = new SqlCashStore(scope);
        Closings = new SqlClosingStore(scope);
        Stock = new SqlStockStore(scope);
        Customers = new SqlCustomerStore(scope);
        Items = new SqlItemStore(scope);
        Events = new SqlEventLog(scope, Counters);
    }

    public ICommandLog Commands { get; }

    public IAuditLog Audit { get; }

    public ISettingsStore Settings { get; }

    public ICounterStore Counters { get; }

    public IDeviceStore Devices { get; }

    public IStaffStore Staff { get; }

    public IOrderStore Orders { get; }

    public IDocumentStore Documents { get; }

    public ISaleRecordStore SaleRecords { get; }

    public IReceiptStore Receipts { get; }

    public ITicketStore Tickets { get; }

    public ICashStore Cash { get; }

    public IClosingStore Closings { get; }

    public IStockStore Stock { get; }

    public ICustomerStore Customers { get; }

    public IItemStore Items { get; }

    public IEventLog Events { get; }

    public IModuleTables OpenTables(ModuleStructure owner) => new SqlModuleTables(_scope, owner.Module);

    // From here on it cannot be cancelled. Otherwise nobody would know whether it was saved.
    public Task CommitAsync() => _transaction.CommitAsync(CancellationToken.None);

    public async ValueTask DisposeAsync()
    {
        await _transaction.DisposeAsync().ConfigureAwait(false);
        await _connection.DisposeAsync().ConfigureAwait(false);
    }
}
