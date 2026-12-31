namespace Engine.Contracts.Security;

/// <summary>The names of the engine's permissions. Modules add their own.</summary>
public static class EnginePermissions
{
    /// <summary>Everyone who works at the site, on an approved device.</summary>
    public const string Everyone = "everyone";

    /// <summary>See what has to be prepared, report what is done, and what is sold out. Displays have only this one.</summary>
    public const string Prepare = "work.prepare";

    /// <summary>Take and change orders, and answer the customers who order themselves.</summary>
    public const string TakeOrders = "orders.take";

    /// <summary>Take payments, issue invoices and today's receipts, move and count cash.</summary>
    public const string Sell = "sales.sell";

    /// <summary>Take the payment of an order on a device without a drawer, and hold the cash until a counter receives it.</summary>
    public const string Collect = "payments.collect";

    /// <summary>Give a discount above the limit of the settings.</summary>
    public const string LargeDiscount = "sales.large-discount";

    /// <summary>Take goods back.</summary>
    public const string Return = "sales.return";

    /// <summary>Cancel an order after the work on it was done.</summary>
    public const string CancelStarted = "orders.cancel-started";

    /// <summary>Issue a receipt of an earlier day.</summary>
    public const string OldReceipts = "receipts.old";

    /// <summary>Change stock by hand.</summary>
    public const string ChangeStock = "stock.change";

    /// <summary>Approve and block devices.</summary>
    public const string ManageDevices = "devices.manage";

    /// <summary>See which invoices have no tax number, and decide what happens to them.</summary>
    public const string ManageTax = "tax.manage";

    /// <summary>Enter the numbers and codes for the tax authority while the site is testing, and see whether its program answers.</summary>
    public const string ConnectTax = "tax.connect";

    /// <summary>Open the test database beside the real one, and make it again.</summary>
    public const string OpenTestDatabase = "testing.open";

    /// <summary>See the reports of the own site.</summary>
    public const string ViewReports = "reports.view";

    /// <summary>See the reports of every site.</summary>
    public const string ViewAllSites = "reports.all-sites";

    /// <summary>Enter money received from banks and wallets, and decide what it belongs to.</summary>
    public const string ManageSettlements = "settlements.manage";

    /// <summary>See who did what.</summary>
    public const string ViewActivity = "activity.view";

    /// <summary>See all customers with what they bought and owe, and decide who may buy on credit.</summary>
    public const string ManageCustomers = "customers.manage";

    /// <summary>Change items, their prices and pictures.</summary>
    public const string ManageItems = "items.manage";

    /// <summary>Change staff and settings, and go live. Only owners have it, and nobody can be given it.</summary>
    public const string ChangeSettings = "settings.change";
}
