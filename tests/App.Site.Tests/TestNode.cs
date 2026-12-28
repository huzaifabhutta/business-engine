using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Modules;
using Engine.Contracts.Security;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;
using Engine.Storage.Tests;
using Microsoft.Data.Sqlite;

namespace App.Site.Tests;

/// <summary>A real site node on a free port, with a database of its own and one counter.</summary>
internal sealed class TestNode : IAsyncDisposable
{
    public static readonly SecretText OwnerPin = new("48291537");
    public static readonly SecretText OperatorPin = new("73164208");
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("engine-node");
    private readonly List<Screen> _screens = [];

    private TestNode()
    {
    }

    public Guid Business { get; } = Guid.NewGuid();

    public Guid Site { get; } = Guid.NewGuid();

    public string Folder => _folder.FullName;

    public IReadOnlyDictionary<StaffRole, Guid> Staff { get; } = Enum.GetValues<StaffRole>().ToDictionary(r => r, _ => Guid.NewGuid());

    public SiteNode Node { get; private set; } = null!;

    /// <summary>The counter, where the owner is signed in.</summary>
    public Screen Counter { get; private set; } = null!;

    public Item Tea { get; } = Sample.Item("1", "Tea", 100);

    public static async Task<TestNode> StartAsync(params IModule[] modules)
    {
        var node = new TestNode();
        node.Node = await SiteNode.StartAsync(node.Options(modules), TestContext.Current.CancellationToken);
        return node;
    }

    /// <summary>A node whose site is set up, with one item and the owner signed in.</summary>
    public static async Task<TestNode> OpenAsync(params IModule[] modules)
    {
        var node = await StartAsync(modules);
        node.Counter = node.AddScreen();
        node.Counter.User = node.Staff[StaffRole.Owner];
        await node.Counter.SendAsync(node.SetUp([.. modules.Select(m => m.Name)]));
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], OwnerPin);
        await node.Counter.SendAsync(new SaveItem(node.Tea));
        return node;
    }

    public SiteNodeOptions Options(params IModule[] modules) => new(Folder) { Address = "http://127.0.0.1:0", Modules = modules };

    public SetUpSite SetUp(params string[] modules) =>
        new(Sample.Settings(Staff) with { Modules = modules }, OwnerPin, "Counter", Counter?.Key ?? new SecretText(new string('k', 40)), "1");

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
    public async Task RestartAsync()
    {
        var address = Node.Address;
        await Node.DisposeAsync();
        Node = await SiteNode.StartAsync(Options() with { Address = address.ToString() }, TestContext.Current.CancellationToken);
    }

    /// <summary>Changes the database behind the engine's back.</summary>
    public async Task DamageAsync(string sql)
    {
        await using var connection = new SqliteConnection($"Data Source={Path.Combine(Folder, "site.db")}");
        await connection.OpenAsync();
        await using var command = new SqliteCommand($"PRAGMA foreign_keys = OFF; {sql}", connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Everything in the logs. The node must be stopped, so that all lines are written.</summary>
    public string ReadLogs() => string.Concat(Directory.GetFiles(Path.Combine(Folder, "logs")).Order().Select(File.ReadAllText));

    public async ValueTask DisposeAsync()
    {
        foreach (var screen in _screens) screen.Dispose();
        await Node.DisposeAsync();
        if (_folder.Exists) _folder.Delete(recursive: true);
    }
}
