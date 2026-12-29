using App.Site.Logs;
using Engine.Contracts.Tax;
using Engine.Runtime;
using Engine.Runtime.Commands;
using Engine.Runtime.Modules;
using Engine.Runtime.Security;
using Engine.Storage;

namespace App.Site;

/// <summary>Puts the engine together for one site.</summary>
internal static class SiteEngine
{
    /// <summary>The engine on a database.</summary>
    public static CommandEngine Create(SqliteDatabase database, SiteNodeOptions options, ModuleHost modules, LoggedNotices notices) =>
        new(database, options.Time, modules, CreateHandlers(new SystemIdSource(options.Time), notices, modules, options.Time, options.Connectors));

    /// <summary>Everything that a site can carry out.</summary>
    public static IReadOnlyList<ICommandHandler> CreateHandlers(
        IIdSource ids, LoggedNotices notices, ModuleHost modules, TimeProvider time, IReadOnlyList<ITaxConnector> connectors)
    {
        var secrets = new SystemSecretSource();
        return EngineHandlers.CreateAll(ids, secrets, new PinHasher(secrets), notices, modules, time, connectors);
    }
}
