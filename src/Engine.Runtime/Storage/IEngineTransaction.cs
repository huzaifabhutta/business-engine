using Engine.Contracts.Modules;
using Engine.Runtime.Modules;

namespace Engine.Runtime.Storage;

/// <summary>One unit of work. All of it is saved, or none.</summary>
public interface IEngineTransaction : IAsyncDisposable
{
    /// <summary>The commands that were carried out.</summary>
    ICommandLog Commands { get; }

    /// <summary>Who did what. Every command must add to it.</summary>
    IAuditLog Audit { get; }

    /// <summary>What the site knows about itself.</summary>
    ISettingsStore Settings { get; }

    /// <summary>The devices of the site.</summary>
    IDeviceStore Devices { get; }

    /// <summary>PINs, locks and who is signed in.</summary>
    IStaffStore Staff { get; }

    /// <summary>Numbers without gaps.</summary>
    ICounterStore Counters { get; }

    /// <summary>What customers want, until it is sold.</summary>
    IOrderStore Orders { get; }

    /// <summary>Finished sales and credit notes.</summary>
    IDocumentStore Documents { get; }

    /// <summary>Invoices that were made before their money was there.</summary>
    IInvoiceStore Invoices { get; }

    /// <summary>What goes to the tax authority.</summary>
    ITaxStore Tax { get; }

    /// <summary>Records as reports see them, and what an owner should notice.</summary>
    IReportStore Reports { get; }

    /// <summary>Copies of receipts.</summary>
    IReceiptStore Receipts { get; }

    /// <summary>Work jobs that wait for a printer.</summary>
    IJobStore Jobs { get; }

    /// <summary>Movements of cash.</summary>
    ICashStore Cash { get; }

    /// <summary>The business days that were closed.</summary>
    IClosingStore Closings { get; }

    /// <summary>Movements of stock.</summary>
    IStockStore Stock { get; }

    /// <summary>Contacts, and what they owe.</summary>
    ICustomerStore Customers { get; }

    /// <summary>Everything the business sells.</summary>
    IItemStore Items { get; }

    /// <summary>What happened.</summary>
    IEventLog Events { get; }

    /// <summary>How sending to the cloud goes.</summary>
    ISyncStateStore SyncState { get; }

    /// <summary>What the program saw of its computer.</summary>
    IHealthStore Health { get; }

    /// <summary>Records that another computer of the site had not sent.</summary>
    IRecoveryStore Recovery { get; }

    /// <summary>Who may sign in over the internet. Only the cloud uses it.</summary>
    IOnlineStore Online { get; }

    /// <summary>Orders that customers asked for over the internet. Only the cloud uses it.</summary>
    IRequestStore Requests { get; }

    /// <summary>Orders from the internet that the site has not taken over yet. Only a site uses it.</summary>
    IWaitingStore Waiting { get; }

    /// <summary>Customers who called the staff.</summary>
    ICallStore Calls { get; }

    /// <summary>Discounts above the limit that someone allowed.</summary>
    IDiscountStore Discounts { get; }

    /// <summary>What the staff put to the owners.</summary>
    IQuestionStore Questions { get; }

    /// <summary>The licence of this computer.</summary>
    ILicenceStore Licence { get; }

    /// <summary>Money received from banks and wallets. Only the cloud uses it.</summary>
    ISettlementStore Settlements { get; }

    /// <summary>How people arranged their pages.</summary>
    IPageStore Pages { get; }

    /// <summary>Saves everything.</summary>
    /// <returns>A task that ends when the disk has it.</returns>
    Task CommitAsync();

    /// <summary>Opens the own tables of a module.</summary>
    /// <param name="owner">The module's structure.</param>
    /// <returns>Its tables, and no others.</returns>
    IModuleTables OpenTables(ModuleStructure owner);
}
