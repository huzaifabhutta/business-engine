using System.Diagnostics.CodeAnalysis;
using Engine.Contracts.Commands;
using Engine.Contracts.Events;
using Engine.Contracts.Modules;
using Engine.Contracts.Queries;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;
using Engine.Core.Health;
using Engine.Core.Taxes;
using Engine.Runtime;
using Engine.Runtime.Commands;
using Engine.Runtime.Licences;
using Engine.Runtime.Modules;
using Engine.Runtime.Queries;
using Engine.Runtime.Security;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;
using Engine.Storage.Tests.Documents;
using Engine.Storage.Tests.Taxes;

namespace Engine.Storage.Tests;

/// <summary>An engine with one site, on a new database.</summary>
internal sealed class TestSite : IAsyncDisposable
{
    public static readonly SecretText OwnerPin = new("48291537");
    private static readonly SystemSecretSource Secrets = new();

    // The real number of rounds has its own test. Here it would only make everything slow.
    internal static readonly PinHasher FastHasher = new(Secrets, rounds: 10);
    private readonly List<PostgresDatabase> _postgres = [];

    private TestSite(RawDatabase raw, ManualTime time, IEnumerable<ICommandHandler> handlers)
    {
        (Raw, Time) = (raw, time);
        MoveToNewComputer(handlers);
    }

    public Guid Business { get; private set; } = Guid.NewGuid();

    public Guid Site { get; private set; } = Guid.NewGuid();

    public RawDatabase Raw { get; }

    public IEngineDatabase Database { get; private set; }

    public ManualTime Time { get; }

    /// <summary>The modules of the program. Set up the site with their names to switch them on.</summary>
    public ModuleHost Modules { get; private set; } = ModuleHost.None;

    /// <summary>The tax authorities that the engine knows. They exist only in tests.</summary>
    public static IReadOnlyList<ITaxConnector> Connectors { get; } = [new FakeAuthority()];

    /// <summary>Set it before setting up, for a site that sends its invoices to a tax authority.</summary>
    public TaxSubmission? Submission { get; set; }

    public NoticeList Notices { get; } = new();

    /// <summary>Notes who goes live.</summary>
    public NotedStart Live { get; } = new();

    /// <summary>Asks for a licence from now on. Call <see cref="Use"/> after it.</summary>
    public LicenceGuard? Licences { get; set; }

    /// <summary>One person for each role.</summary>
    public IReadOnlyDictionary<StaffRole, Guid> Staff { get; private set; } = Enum.GetValues<StaffRole>().ToDictionary(r => r, _ => Guid.NewGuid());

    /// <summary>The role of the person who sends the next commands.</summary>
    public StaffRole Role { get; set; } = StaffRole.Owner;

    public Guid User => Staff[Role];

    /// <summary>The device that sends every command.</summary>
    public Guid Device { get; set; } = Guid.NewGuid();

    /// <summary>The key of that device.</summary>
    public SecretText DeviceKey { get; } = new(new string('k', 40));

    public IEngine Engine { get; private set; }

    public QueryEngine Queries => new(Database, Time, Modules, EngineHandlers.CreateQueries(Modules, Connectors));

    public Task<TResult> AskAsync<TResult>(IQuery<TResult> query) =>
        Queries.AskAsync(query, new QueryContext(Business, Site, Device, User), TestContext.Current.CancellationToken);

    /// <summary>The code of the refusal.</summary>
    public async Task<string> RefusalAsync<TResult>(ICommand<TResult> command) =>
        (await Assert.ThrowsAsync<CommandRefusedException>(() => SendAsync(command))).Code;

    public static async Task<TestSite> CreateAsync(DatabaseKind kind, PostgresServer server, params ICommandHandler[] handlers) =>
        On(await RawDatabase.CreateAsync(kind, server), handlers);

    /// <summary>A site whose program has some modules from the start.</summary>
    public static async Task<TestSite> CreateAsync(DatabaseKind kind, PostgresServer server, IModule[] modules)
    {
        var site = On(await RawDatabase.CreateAsync(kind, server, modules: new ModuleHost(modules).Structures));
        await site.InstallAsync(modules);
        return site;
    }

    /// <summary>An engine on a database that a test has prepared.</summary>
    public static TestSite On(RawDatabase raw, params ICommandHandler[] handlers)
    {
        var time = new ManualTime(new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero));
        return new TestSite(raw, time, handlers);
    }

    /// <summary>Goes on with the same records on a computer with another ID.</summary>
    public void MoveToNewComputer() => MoveToNewComputer([]);

    [MemberNotNull(nameof(Engine), nameof(Database))]
    private void MoveToNewComputer(IEnumerable<ICommandHandler> handlers)
    {
        var ids = new SystemIdSource(Time);
        if (Raw.Kind == DatabaseKind.Postgres) _postgres.Add(new PostgresDatabase(Raw.AppConnection, Guid.NewGuid(), Time, ids));
        Database = Raw.Kind == DatabaseKind.Postgres ? _postgres[^1] : new SqliteDatabase(Raw.AppConnection, Guid.NewGuid(), Time, ids);
        Use([.. handlers]);
    }

    /// <summary>Works for another business on the same database from now on.</summary>
    public void SwitchTo(Guid business) => (Business, Site) = (business, business);

    /// <summary>Works for the same site, with the same people and devices, on a copy of its database.</summary>
    public void ActAs(TestSite other)
    {
        (Business, Site, Staff, Device, Role) = (other.Business, other.Site, other.Staff, other.Device, other.Role);
        Time.Now = other.Time.Now;
    }

    /// <summary>Adds commands that only exist in tests to the engine's own.</summary>
    [MemberNotNull(nameof(Engine))]
    public void Use(params ICommandHandler[] handlers) => Engine = new CommandEngine(
        Database, Time, Modules,
        [
            .. EngineHandlers.CreateAll(new SystemIdSource(Time), Secrets, FastHasher, Notices, Modules, Time, Connectors, Live, Licences), .. handlers,
        ]);

    /// <summary>Starts a program with these modules on the same database, and creates their tables.</summary>
    public async Task InstallAsync(params IModule[] modules)
    {
        Modules = new ModuleHost(modules);
        if (Raw.Kind == DatabaseKind.Sqlite) await ((SqliteDatabase)Database).PrepareAsync(Modules.Structures, CancellationToken.None);
        else if (Raw.PreparedFor.Length == 0 || Raw.PreparedFor != RawDatabase.KeyOf(Modules.Structures)) await PostgresDatabase.PrepareAsync(Raw.OwnerConnection, Modules.Structures, CancellationToken.None);
        Use();
    }

    /// <summary>Sets the site up, as an owner does on the first day.</summary>
    public Task SetUpAsync(params string[] modules) =>
        SendAsync(new SetUpSite(Sample.Settings(Staff) with { Modules = modules, Submission = Submission }, OwnerPin, "Counter", DeviceKey, "1"));

    /// <summary>Takes the place of the real database that the program of a site makes when an owner goes live.</summary>
    /// <param name="submission">The connection to the tax authority, or null if there is none.</param>
    public async Task BecomeLiveAsync(TaxSubmission? submission)
    {
        await using var transaction = await Database.BeginAsync(Business, Site, CancellationToken.None);
        var settings = (await transaction.Settings.FindLatestAsync(CancellationToken.None))!;
        var confirmed = new TaxConfirmation("Ayesha", new DateOnly(2026, 12, 1));
        await transaction.Settings.AddAsync(
            settings with { Mode = OperatingMode.Live, TaxRules = [.. settings.TaxRules.Select(r => r with { Confirmation = confirmed })], Submission = submission }, CancellationToken.None);
        if (submission is not null || await transaction.Tax.HasConnectionAsync(CancellationToken.None))
        {
            await transaction.Tax.AddConnectionAsync(
                submission ?? new TaxSubmission(OperatingMode.Live, new Dictionary<string, string>(), new Dictionary<string, string>()), User, CancellationToken.None);
        }

        await transaction.CommitAsync();
    }

    /// <summary>Changes which modules are switched on.</summary>
    public Task SwitchAsync(params string[] modules) => SendAsync(new ApplySettings(Sample.Settings(Staff) with { Modules = modules, Submission = Submission }));

    public CommandContext Context(Guid? commandId = null) => new(commandId ?? Guid.NewGuid(), Business, Site, Device, User, Time.Now);

    public Task<TResult> SendAsync<TResult>(ICommand<TResult> command, Guid? commandId = null) =>
        Engine.ExecuteAsync(command, Context(commandId), TestContext.Current.CancellationToken);

    /// <summary>Notes what the program of a site sees of its computer.</summary>
    public Task NoteComputerAsync(ComputerCondition computer) => ((SqliteDatabase)Database).NoteComputerAsync(Business, Site, computer, CancellationToken.None);

    public async Task<IReadOnlyList<EventEnvelope>> EventsAsync()
    {
        await using var transaction = await Database.BeginAsync(Business, Site, CancellationToken.None);
        return await transaction.Events.ReadAsync(0, 10_000, CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var database in _postgres) await database.DisposeAsync();
        await Raw.DisposeAsync();
    }
}
