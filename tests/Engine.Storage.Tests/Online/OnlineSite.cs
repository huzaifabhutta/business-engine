using Engine.Contracts.Commands;
using Engine.Contracts.Queries;
using Engine.Contracts.Security;
using Engine.Runtime;
using Engine.Runtime.Commands;
using Engine.Runtime.Online;
using Engine.Runtime.Queries;

namespace Engine.Storage.Tests.Online;

/// <summary>The cloud's side of one site, and an owner with a browser and an authenticator app.</summary>
internal sealed class OnlineSite(TestSite site)
{
    public const string Name = "ayesha@example.com";
    public static readonly SecretText Password = new("correct horse battery");
    private static readonly SystemSecretSource Secrets = new();
    internal static readonly SecretBox Box = new(new SecretText(new string('A', 64)), Secrets);

    public TestSite Site { get; } = site;

    /// <summary>What the authenticator app keeps.</summary>
    public SecretText Secret { get; private set; } = new("");

    public OnlineReader Reader => new(Site.Database, Box, Site.Time);

    public OnlineAddress Address => new(Site.Business, Site.Site, Site.User);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static async Task<OnlineSite> OpenAsync(PostgresServer server)
    {
        var site = await TestSite.CreateAsync(DatabaseKind.Postgres, server);
        await site.SetUpAsync();
        return new OnlineSite(site);
    }

    /// <summary>The next code of the app. Time goes on, because each works once.</summary>
    public SecretText NextCode()
    {
        Site.Time.Now += TimeSpan.FromSeconds(30);
        return new SecretText(SecondStep.Show(Secret, Site.Time.Now));
    }

    public Task<TResult> SendAsync<TResult>(ICommand<TResult> command, Guid? browser = null, Guid? commandId = null) => new CommandEngine(
        Site.Database, Site.Time, Site.Modules,
        [
            .. EngineHandlers.CreateAll(new SystemIdSource(Site.Time), Secrets, TestSite.FastHasher, Site.Notices, Site.Modules, Site.Time),
            .. EngineHandlers.CreateOnline(new SystemIdSource(Site.Time), Secrets, TestSite.FastHasher, Box, Site.Time),
        ],
        isOnline: true).ExecuteAsync(command, Site.Context(commandId) with { DeviceId = browser ?? Guid.NewGuid() }, Cancel);

    public Task<TResult> AskAsync<TResult>(IQuery<TResult> query) =>
        new QueryEngine(Site.Database, Site.Time, Site.Modules, EngineHandlers.CreateQueries(Site.Modules), isOnline: true)
            .AskAsync(query, new QueryContext(Site.Business, Site.Site, Guid.NewGuid(), Site.User), Cancel);

    public async Task<string> RefusalAsync<TResult>(ICommand<TResult> command) =>
        (await Assert.ThrowsAsync<CommandRefusedException>(() => SendAsync(command))).Code;

    public async Task<InvitationCode> InviteAsync()
    {
        var invitation = await SendAsync(new InviteFirstOwner(Site.User));
        Secret = (await Reader.ReadInvitationAsync(Address, invitation.Code, Cancel)).Secret;
        return invitation;
    }

    /// <summary>Invites the owner, who joins.</summary>
    public async Task<SignInResult> JoinAsync() => await SendAsync(new JoinOnline((await InviteAsync()).Code, Name, Password, NextCode()));

    public Task<SignInResult> SignInAsync(SecretText? password = null, SecretText? code = null) =>
        SendAsync(new SignInOnline(password ?? Password, code ?? NextCode()));

    public Task<OnlinePerson> FindPersonAsync(SecretText code) => Reader.FindPersonAsync(Site.Business, code, Cancel);
}
