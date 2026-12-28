using Engine.Contracts.Commands;
using Engine.Contracts.Events;
using Engine.Runtime.Commands;
using Engine.Runtime.Storage;

namespace Engine.Storage.Tests;

/// <summary>An engine with one site, on a new database.</summary>
internal sealed class TestSite : IAsyncDisposable
{
    private readonly PostgresDatabase? _postgres;

    private TestSite(RawDatabase raw, IEngineDatabase database, PostgresDatabase? postgres, ManualTime time, IEnumerable<ICommandHandler> handlers)
    {
        (Raw, Database, _postgres, Time) = (raw, database, postgres, time);
        Engine = new CommandEngine(database, handlers);
    }

    public Guid Business { get; } = Guid.NewGuid();

    public Guid Site { get; } = Guid.NewGuid();

    public RawDatabase Raw { get; }

    public IEngineDatabase Database { get; }

    public ManualTime Time { get; }

    public IEngine Engine { get; private set; }

    public static async Task<TestSite> CreateAsync(DatabaseKind kind, PostgresServer server, params ICommandHandler[] handlers) =>
        On(await RawDatabase.CreateAsync(kind, server), handlers);

    /// <summary>An engine on a database that a test has prepared.</summary>
    public static TestSite On(RawDatabase raw, params ICommandHandler[] handlers)
    {
        var time = new ManualTime(new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero));
        var ids = new SystemIdSource(time);
        var postgres = raw.Kind == DatabaseKind.Postgres ? new PostgresDatabase(raw.AppConnection, Guid.NewGuid(), time, ids) : null;
        IEngineDatabase database = postgres is null ? new SqliteDatabase(raw.AppConnection, Guid.NewGuid(), time, ids) : postgres;
        return new TestSite(raw, database, postgres, time, handlers);
    }

    /// <summary>Changes what the engine can carry out.</summary>
    public void Use(params ICommandHandler[] handlers) => Engine = new CommandEngine(Database, handlers);

    public CommandContext Context(Guid? commandId = null) => new(commandId ?? Guid.NewGuid(), Business, Site, Guid.NewGuid(), Guid.NewGuid(), Time.Now);

    public Task<TResult> SendAsync<TResult>(ICommand<TResult> command, Guid? commandId = null) =>
        Engine.ExecuteAsync(command, Context(commandId), TestContext.Current.CancellationToken);

    public async Task<IReadOnlyList<EventEnvelope>> EventsAsync()
    {
        await using var transaction = await Database.BeginAsync(Business, Site, CancellationToken.None);
        return await transaction.Events.ReadAsync(0, 10_000, CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        if (_postgres is not null) await _postgres.DisposeAsync();
        await Raw.DisposeAsync();
    }
}
