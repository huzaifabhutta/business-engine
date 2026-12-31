using System.Text.Json;
using App.Printing.Printers;
using Engine.Contracts.Cash;
using Engine.Contracts.Commands;
using Engine.Contracts.Customers;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Runtime.Json;
using Microsoft.Extensions.Logging;

namespace App.Site.Printing;

/// <summary>Prints jobs and receipts of the site, and opens drawers. All of it happens after the engine has saved its work, and never holds it up.</summary>
internal sealed partial class SitePrinting : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly Lock _guard = new();
    private readonly Dictionary<string, (PrinterQueue Queue, Task Work)> _queues = new(StringComparer.Ordinal);
    private readonly RecentCommands _seen = new();
    private readonly TaskCompletionSource<Task<PrintSource>> _source = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly DataFolder _folder;
    private readonly DataFolder? _real;
    private readonly TimeProvider _time;
    private readonly DateTimeOffset _startedAt;
    private readonly Func<string, PrinterQueue> _create;
    private readonly ILogger _log;
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Reads the links of this computer. Nothing is printed before <see cref="Start"/>.</summary>
    /// <param name="folder">Where the links are.</param>
    /// <param name="options">How to reach printers, and how long to wait.</param>
    /// <param name="log">Where to write what went wrong.</param>
    public SitePrinting(DataFolder folder, SiteNodeOptions options, ILogger<SitePrinting> log)
    {
        (_folder, _log, _time, _startedAt) = (folder, log, options.Time, options.Time.GetUtcNow());
        _create = name => new PrinterQueue(name, () => Settings, printer => options.ConnectPrinter(printer, options.Spooler), _source.Task.Unwrap(), NextSettingsAsync, options.PrintTimes, log);
        _real = options.RealFolder is { } real ? DataFolder.LookInto(real, options.Protection) : null;
        Use(_real is null ? Read(folder) : PrinterSettings.None);
    }

    /// <summary>Whether this is the sandbox. Its printers are those of the real one, so nobody changes them here.</summary>
    public bool IsSandbox => _real is not null;

    /// <summary>Lets the sandbox use the printers of the real one, or not. Its orders from before are left alone, and no drawer opens.</summary>
    /// <param name="isAllowed">Whether it may print.</param>
    public void Allow(bool isAllowed)
    {
        var real = isAllowed && _real is not null ? Read(_real) : PrinterSettings.None;
        Use(new PrinterSettings(
            real.Printers, [.. real.Destinations.Select(d => d with { Since = _time.GetUtcNow() })], [.. real.Stations.Select(s => s with { HasDrawer = false })]));
    }

    /// <summary>Begins to print.</summary>
    /// <param name="find">Finds what is to be printed, when the site is set up.</param>
    public void Start(Func<CancellationToken, Task<PrintSource>> find) => _source.SetResult(Task.Run(() => find(_stop.Token)));

    /// <summary>The printers of this computer.</summary>
    public PrinterSettings Settings { get; private set; } = PrinterSettings.None;

    /// <summary>The printers that need help, by name, and what is wrong with them.</summary>
    public IReadOnlyDictionary<string, PrinterProblem> Problems
    {
        get
        {
            lock (_guard)
            {
                return Settings.Printers.Select(p => (p.Name, _queues[p.Name].Queue.Problem)).Where(p => p.Problem is not null)
                    .ToDictionary(p => p.Name, p => p.Problem!.Value, StringComparer.Ordinal);
            }
        }
    }

    /// <summary>Changes the printers.</summary>
    /// <param name="settings">All of them.</param>
    public void Save(PrinterSettings settings)
    {
        _folder.SavePrinters(JsonSerializer.Serialize(settings, EngineJson.Options));
        Use(settings);
    }

    /// <summary>Hears of each command that was carried out. It only puts things in a queue.</summary>
    /// <param name="context">Who sent it, and from where.</param>
    /// <param name="command">The command.</param>
    /// <param name="result">Its result.</param>
    public void Note(CommandContext context, object command, object? result)
    {
        if (Find(context, command, result) is not var (printer, print)) return;

        // A browser that got no answer sends the same command again, and the engine gives the same answer.
        if (!_seen.Add(context.CommandId)) return;
        lock (_guard)
        {
            if (_queues.TryGetValue(printer, out var found)) found.Queue.Add(print);
        }
    }

    private (string Printer, CounterPrint Print)? Find(CommandContext context, object command, object? result)
    {
        // A phone has no printer. What was paid there comes out at a counter, and no drawer opens, because somebody else holds the cash.
        var counter = (result as Receipt)?.CounterId;
        var station = Settings.Stations.FirstOrDefault(s => s.DeviceId == (counter ?? context.DeviceId));
        if (counter is not null) station = station is null ? null : station with { HasDrawer = false };
        return (command, result) switch
        {
            (PrintTestPage test, _) => (test.Printer, new CounterPrint(null, OpensDrawer: false, IsTest: true, Now)),

            // A receipt from before the start was already printed, or somebody saw that it was not.
            (IssueReceipt issue, Receipt receipt) when station is not null && receipt.IssuedAt >= _startedAt => (station.Printer, new CounterPrint(
                issue.Medium == ReceiptMedium.Paper ? receipt : null,
                station.HasDrawer && !receipt.IsDuplicate && receipt.Due is null && receipt.Payments.Any(p => p.Method == PaymentMethod.Cash), IsTest: false, Now)),
            (IssuePaymentSlip issue, PaymentSlip slip) when station is not null && slip.IssuedAt >= _startedAt => (station.Printer, new CounterPrint(
                null, station.HasDrawer && !slip.IsDuplicate && slip.Method == PaymentMethod.Cash, IsTest: false, Now)
            { Slip = issue.Medium == ReceiptMedium.Paper ? slip : null }),

            // If another invoice took the place of the printed one, its first receipt opens the drawer.
            (ReceiveInvoicePayment paid, CompletedSale sale) when station is { HasDrawer: true } && sale.SaleId == paid.SaleId
                && paid.Payments.Any(p => p.Method == PaymentMethod.Cash) => (station.Printer, new CounterPrint(null, OpensDrawer: true, IsTest: false, Now)),
            (OpenDrawer, _) when station is { HasDrawer: true } => (station.Printer, new CounterPrint(null, OpensDrawer: true, IsTest: false, Now)),
            _ => null,
        };
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        Task[] work;
        lock (_guard) work = [.. _queues.Values.Select(q => q.Work)];
        await Task.WhenAll(work).ConfigureAwait(false);

        // It reads the records. Whoever closes them next must not find them still in use. Why it ended does not matter any more.
        Task finding = _source.Task.IsCompleted ? _source.Task.Unwrap() : Task.CompletedTask;
        await finding.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        _stop.Dispose();
    }

    private static long Now => TimeProvider.System.GetTimestamp();

    private Task NextSettingsAsync()
    {
        lock (_guard) return _changed.Task;
    }

    private void Use(PrinterSettings settings)
    {
        lock (_guard)
        {
            Settings = settings;
            foreach (var printer in settings.Printers.Where(p => !_queues.ContainsKey(p.Name)))
            {
                var queue = _create(printer.Name);
                _queues.Add(printer.Name, (queue, Task.Run(() => queue.RunAsync(_stop.Token))));
            }

            var before = _changed;
            _changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            before.SetResult();
        }
    }

    /// <summary>A shop that cannot print still sells. So a file that nobody can read is no reason not to start.</summary>
    private PrinterSettings Read(DataFolder folder)
    {
        try
        {
            return File.Exists(folder.Printers)
                ? JsonSerializer.Deserialize<PrinterSettings>(File.ReadAllText(folder.Printers), EngineJson.Options) ?? PrinterSettings.None : PrinterSettings.None;
        }
        catch (Exception problem) when (problem is JsonException or IOException or UnauthorizedAccessException)
        {
            LogUnreadable(problem, folder.Printers);
            return PrinterSettings.None;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The printers in {File} cannot be read, so nothing is printed. Set them up again")]
    private partial void LogUnreadable(Exception problem, string file);
}
