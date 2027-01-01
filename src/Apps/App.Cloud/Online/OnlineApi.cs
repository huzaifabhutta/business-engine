using App.Web;
using App.Web.Operations;
using Engine.Contracts.Commands;
using Engine.Core.Licences;
using Engine.Runtime;
using Engine.Runtime.Commands;
using Engine.Runtime.Modules;
using Engine.Runtime.Online;
using Engine.Runtime.Queries;
using Engine.Runtime.Security;
using Engine.Storage;
using Microsoft.Extensions.Logging;

namespace App.Cloud.Online;

/// <summary>Puts the engine of the cloud together: the same rules as at a site, for owners over the internet.</summary>
internal static class OnlineApi
{
    public static EngineApi Create(CloudNodeOptions options, PostgresDatabase database, ILogger<EngineApi> log)
    {
        var (modules, box, secrets) = (new ModuleHost(options.Modules), CreateBox(options), new SystemSecretSource());
        var (hasher, reader) = (new PinHasher(secrets, options.PasswordRounds), new OnlineReader(database, box, options.Time));
        var queries = new QueryEngine(
            database, options.Time, modules, [.. EngineHandlers.CreateQueries(modules), .. EngineHandlers.CreateOnlineQueries()], isOnline: true);
        return new EngineApi(
            CreateEngine(options, database, modules, hasher, box, log), queries, database, modules, options.Time, log,
            new OnlineAccess(new OnlineIdentifier(reader, options.Time), new OnlineDoors(reader, hasher, options.Support).Create));
    }

    /// <summary>What exists only over the internet. The description of the API of a site has everything else.</summary>
    internal static IReadOnlyList<Operation> DescribeOperations()
    {
        var (secrets, ids) = (new SystemSecretSource(), new SystemIdSource(TimeProvider.System));
        var hasher = new PinHasher(secrets);
        var commands = EngineHandlers.CreateOnline(ids, secrets, hasher, null!, TimeProvider.System);
        var queries = new QueryEngine(null!, TimeProvider.System, new ModuleHost([]), EngineHandlers.CreateOnlineQueries(), isOnline: true);
        return OperationList.CreateOnline(commands, queries, null!, new OnlineDoors(null!, hasher, []).Create(null!));
    }

    /// <summary>Invites the first owner, for whoever runs the cloud.</summary>
    public static async Task<InvitationLink> InviteAsync(
        CloudNodeOptions options, PostgresDatabase database, Guid businessId, Guid siteId, string ownerName, ILogger log, CancellationToken cancel)
    {
        var owner = await FindOwnerAsync(database, businessId, siteId, ownerName, cancel).ConfigureAwait(false);
        var modules = new ModuleHost(options.Modules);
        var engine = CreateEngine(options, database, modules, new PinHasher(new SystemSecretSource(), options.PasswordRounds), CreateBox(options), log);

        // Nobody of the business sends this, so the audit entry has no person.
        var context = new CommandContext(Guid.NewGuid(), businessId, siteId, CloudNode.NodeId, Guid.Empty, options.Time.GetUtcNow());
        return InvitationLink.Create(businessId, siteId, await engine.ExecuteAsync(new InviteFirstOwner(owner), context, cancel).ConfigureAwait(false));
    }

    /// <summary>Notes what was agreed about the licence of a site, for whoever runs the cloud.</summary>
    public static Task<LicenceTerms> ChangeLicenceAsync(
        CloudNodeOptions options, PostgresDatabase database, Guid businessId, Guid siteId, ChangeLicence change, ILogger log, CancellationToken cancel)
    {
        var engine = CreateEngine(options, database, new ModuleHost(options.Modules), new PinHasher(new SystemSecretSource(), options.PasswordRounds), CreateBox(options), log);
        return engine.ExecuteAsync(change, new CommandContext(Guid.NewGuid(), businessId, siteId, CloudNode.NodeId, Guid.Empty, options.Time.GetUtcNow()), cancel);
    }

    private static async Task<Guid> FindOwnerAsync(PostgresDatabase database, Guid businessId, Guid siteId, string name, CancellationToken cancel)
    {
        var transaction = await database.BeginReadAsync(businessId, siteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
                ?? throw new CommandRefusedException("settings.missing", "This site has sent nothing yet.");
            var owners = settings.Staff.Where(s => settings.IsOwner(s.UserId)).ToArray();
            return owners.FirstOrDefault(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase))?.UserId
                ?? throw new CommandRefusedException("online.owners-only", $"The owners of this site are: {string.Join(", ", owners.Select(o => o.Name))}.");
        }
    }

    /// <summary>The engine for whoever runs the cloud.</summary>
    internal static CommandEngine CreateEngine(CloudNodeOptions options, PostgresDatabase database, ILogger log) =>
        CreateEngine(options, database, new ModuleHost(options.Modules), new PinHasher(new SystemSecretSource(), options.PasswordRounds), CreateBox(options), log);

    private static CommandEngine CreateEngine(
        CloudNodeOptions options, PostgresDatabase database, ModuleHost modules, PinHasher hasher, SecretBox box, ILogger log)
    {
        var secrets = new SystemSecretSource();
        return new CommandEngine(
            database, options.Time, modules,
            [
                .. EngineHandlers.CreateAll(new SystemIdSource(options.Time), secrets, hasher, new OnlineNotices(log), modules, options.Time),
                .. EngineHandlers.CreateOnline(new SystemIdSource(options.Time), secrets, hasher, box, options.Time),
            ],
            isOnline: true);
    }

    /// <summary>Finds businesses for somebody who is not signed in.</summary>
    /// <param name="options">The settings of the program.</param>
    /// <param name="database">The database.</param>
    /// <returns>The reader.</returns>
    public static OnlineReader CreateReader(CloudNodeOptions options, PostgresDatabase database) => new(database, CreateBox(options), options.Time);

    internal static SecretBox CreateBox(CloudNodeOptions options) => new(
        options.SecretKey ?? throw new InvalidOperationException("ENGINE_SECRET_KEY is missing. Without it, nobody can sign in."), new SystemSecretSource());
}
