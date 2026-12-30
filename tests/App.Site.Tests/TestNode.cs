using System.Collections.Concurrent;
using Connectors.Punjab;
using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Modules;
using Engine.Contracts.Security;
using Engine.Core.Taxes;
using Engine.Runtime.Items;
using Engine.Runtime.Modules;
using Engine.Runtime.Settings;
using Engine.Runtime.Taxes;
using Engine.Storage;
using Engine.Storage.Tests;
using Microsoft.Data.Sqlite;

namespace App.Site.Tests;

/// <summary>A real site node on a free port, with a database of its own and one counter.</summary>
internal sealed class TestNode : IAsyncDisposable
{
    public static readonly SecretText OwnerPin = new("48291537");
    public static readonly SecretText OperatorPin = new("73164208");

    // Creating all tables takes much longer than copying them. The demonstration still begins without any file.
    private static readonly ConcurrentDictionary<string, Lazy<Task<byte[]>>> Prepared = [];
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("engine-node");
    private readonly List<Screen> _screens = [];
    private RunningSite _running = null!;

    private TestNode()
    {
    }

    public Guid Business { get; } = Guid.NewGuid();

    public Guid Site { get; } = Guid.NewGuid();

    public string Folder => _folder.FullName;

    public IReadOnlyDictionary<StaffRole, Guid> Staff { get; } = Enum.GetValues<StaffRole>().ToDictionary(r => r, _ => Guid.NewGuid());

    /// <summary>The node that works at present. After going live, it is another one.</summary>
    public SiteNode Node => _running.Node;

    /// <summary>The counter, where the owner is signed in.</summary>
    public Screen Counter { get; private set; } = null!;

    /// <summary>Where a simulated tax authority listens, or null if the site sends no invoices.</summary>
    public Uri? TaxService { get; private init; }

    /// <summary>How long to wait for it.</summary>
    public TaxSenderTimes TaxTimes { get; set; } = new() { Pause = TimeSpan.FromMilliseconds(200) };

    public Item Tea { get; } = Sample.Item("1", "Tea", 100);

    public static Task<TestNode> StartAsync(params IModule[] modules) => StartAsync(null, modules);

    private static async Task<TestNode> StartAsync(Uri? taxService, IModule[] modules, Func<SiteNodeOptions, SiteNodeOptions>? change = null)
    {
        var node = new TestNode { TaxService = taxService };
        if (change is not null) node.Change = change;
        await File.WriteAllBytesAsync(Path.Combine(node.Folder, "site.db"), await Prepared.GetOrAdd(string.Join(',', modules.Select(m => m.Name)), _ => new(() => PrepareAsync(modules))).Value);
        await File.WriteAllTextAsync(Path.Combine(node.Folder, "node-id"), $"{Guid.NewGuid()}");
        await node.RunAsync(node.Options(modules));
        return node;
    }

    private static async Task<byte[]> PrepareAsync(IModule[] modules)
    {
        var folder = Directory.CreateTempSubdirectory("engine-node");
        var file = Path.Combine(folder.FullName, "site.db");
        await new SqliteDatabase($"Data Source={file};Pooling=False", Guid.NewGuid(), TimeProvider.System, new SystemIdSource(TimeProvider.System))
            .PrepareAsync(new ModuleHost(modules).Structures, CancellationToken.None);
        var bytes = await File.ReadAllBytesAsync(file);
        folder.Delete(recursive: true);
        return bytes;
    }

    /// <summary>A node whose site is set up, with one item and the owner signed in.</summary>
    public static Task<TestNode> OpenAsync(params IModule[] modules) => OpenAsync(null, modules);

    /// <summary>The same, and its invoices go to a simulated tax authority.</summary>
    public static Task<TestNode> OpenAsync(Uri? taxService, params IModule[] modules) => OpenAsync(taxService, null, modules);

    /// <summary>The same, with something else different from the start.</summary>
    public static async Task<TestNode> OpenAsync(Uri? taxService, Func<SiteNodeOptions, SiteNodeOptions>? change, params IModule[] modules)
    {
        var node = await StartAsync(taxService, modules, change);
        node.Counter = node.AddScreen();
        node.Counter.User = node.Staff[StaffRole.Owner];
        await node.Counter.SendAsync(node.SetUp([.. modules.Select(m => m.Name)]));
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], OwnerPin);
        await node.Counter.SendAsync(new SaveItem(node.Tea));
        return node;
    }

    /// <summary>What is different at the next start.</summary>
    public Func<SiteNodeOptions, SiteNodeOptions> Change { get; set; } = options => options;

    public SiteNodeOptions Options(params IModule[] modules) => Change(new(Folder)
    {
        Address = "http://127.0.0.1:0",
        Modules = modules,
        Connectors = TaxService is null ? [] : [new PunjabConnector(TaxService)],
        TaxTimes = TaxTimes,
        PinRounds = 10,
        SandboxProgram = [DotnetProgram.Path, Path.Combine(AppContext.BaseDirectory, "App.Site.dll")],
        SandboxTimes = new() { Stop = TimeSpan.FromSeconds(2), Notice = TimeSpan.Zero, Look = TimeSpan.FromMilliseconds(500), FirstPause = TimeSpan.FromMilliseconds(100) },
    });

    public SetUpSite SetUp(params string[] modules) =>
        new(CreateSettings() with { Modules = modules }, OwnerPin, "Counter", Counter?.Key ?? new SecretText(new string('k', 40)), "1");

    public SiteSettings CreateSettings()
    {
        var settings = Sample.Settings(Staff);
        return TaxService is null ? settings : settings with
        {
            Authority = new TaxAuthority("PRA", settings.Authority.DiscountBasis),
            TaxRules = [.. settings.TaxRules.Select(r => r with { AuthorityCode = "PRA" })],
            Submission = Sample.Submission,
        };
    }

    /// <summary>A screen that nobody knows yet.</summary>
    public Screen AddScreen()
    {
        var screen = new Screen(Node.Address, Business, Site);
        _screens.Add(screen);
        return screen;
    }

    /// <summary>A tablet that was approved, with an operator signed in.</summary>
    public async Task<Screen> AddTabletAsync()
    {
        var tablet = AddScreen();
        Assert.Equal(DeviceState.Waiting, await tablet.SendAsync(new RequestDevice("Tablet", tablet.Key)));
        await Counter.SendAsync(new ApproveDevice(tablet.Device, null));
        await Counter.SendAsync(new SetPin(Staff[StaffRole.Operator], OperatorPin));
        await tablet.SignInAsync(Staff[StaffRole.Operator], OperatorPin);
        return tablet;
    }

    /// <summary>Sends a command inside the program, as the Windows app does.</summary>
    public Task<TResult> SendInsideAsync<TResult>(ICommand<TResult> command) => Node.Engine.ExecuteAsync(
        command, new CommandContext(Guid.NewGuid(), Business, Site, Counter.Device, Counter.User, DateTimeOffset.UtcNow));

    /// <summary>Stops the node, and starts it again on the same folder and address.</summary>
    public async Task RestartAsync(Func<Task>? whileStopped = null, params IModule[] modules)
    {
        var address = Node.Address;
        await _running.DisposeAsync();
        if (whileStopped is not null) await whileStopped();
        await RunAsync(Options(modules) with { Address = address.ToString() });
    }

    /// <summary>Starts a node that was stopped.</summary>
    public async Task RestartOnNewAddressAsync()
    {
        await _running.DisposeAsync();
        await RunAsync(Options());
    }

    private async Task RunAsync(SiteNodeOptions options) => _running = await RunningSite.StartAsync(options, _ => { }, TestContext.Current.CancellationToken);

    /// <summary>Changes the database behind the engine's back, on a connection of its own. The engine's may be for reading only.</summary>
    public async Task DamageAsync(string sql)
    {
        await using var connection = new SqliteConnection($"Data Source={Path.Combine(Folder, "site.db")};Pooling=False");
        await connection.OpenAsync();
        await using var command = new SqliteCommand($"PRAGMA foreign_keys = OFF; {sql}", connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Reads one text behind the engine's back, or null if there is none.</summary>
    public async Task<string?> ReadTextAsync(string sql, string file = "site.db")
    {
        await using var connection = new SqliteConnection($"Data Source={Path.Combine(Folder, file)};Pooling=False");
        await connection.OpenAsync();
        await using var command = new SqliteCommand(sql, connection);
        return await command.ExecuteScalarAsync() as string;
    }

    /// <summary>Everything in the logs. The node must be stopped, so that all lines are written.</summary>
    public string ReadLogs() => !Directory.Exists(Path.Combine(Folder, "logs")) ? string.Empty : string.Concat(Directory.GetFiles(Path.Combine(Folder, "logs")).Order().Select(ReadShared));

    /// <summary>Waits until a running node has written something into its logs, which it does whenever it has time.</summary>
    public async Task WaitForLogAsync(string text)
    {
        for (var i = 0; !ReadLogs().Contains(text, StringComparison.Ordinal) && i < 500; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
        Assert.Contains(text, ReadLogs(), StringComparison.Ordinal);
    }

    private static string ReadShared(string file)
    {
        using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        return reader.ReadToEnd();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var screen in _screens) screen.Dispose();
        await _running.DisposeAsync();
        if (_folder.Exists) _folder.Delete(recursive: true);
    }
}
