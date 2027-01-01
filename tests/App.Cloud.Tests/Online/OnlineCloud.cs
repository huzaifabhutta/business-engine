using App.Cloud.Online;
using App.Shipped;
using Demo.Kiosk;
using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Engine.Contracts.Security;
using Engine.Runtime;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Storage;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Documents;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;
using Modules.Kiosk;

namespace App.Cloud.Tests.Online;

/// <summary>A running cloud with one site that sends its records, whose business is managed there.</summary>
internal sealed class OnlineCloud(SyncPair pair, CloudNode node) : IAsyncDisposable
{
    public SyncPair Pair { get; } = pair;

    public CloudNode Node { get; } = node;

    /// <summary>The kinds of business that it knows.</summary>
    public IReadOnlyList<Kind> Kinds { get; private init; } = ShippedModules.Kinds;

    public ManualTime Time => Pair.Till.Site.Time;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static async Task<OnlineCloud> StartAsync(PostgresServer server, IReadOnlyList<SupportMember>? support = null, Func<Till, Task>? prepare = null, params IModule[] others)
    {
        var pair = await SyncPair.OpenAsync(server, others);

        // From then on, the cloud owns the menu and takes no more changes of it from the site.
        if (prepare is not null) await prepare(pair.Till);
        await pair.SendAllAsync();
        await CloudNode.ManageAsync(TestCloud.Options(pair), pair.Sender.BusinessId, Cancel);
        return new OnlineCloud(pair, await CloudNode.StartAsync(TestCloud.Options(pair) with { Support = support ?? [] }, Cancel));
    }

    /// <summary>An online service for two kinds of business. The second one exists only for tests.</summary>
    public static async Task<OnlineCloud> StartWithTwoKindsAsync(PostgresServer server)
    {
        var pair = await SyncPair.OpenAsync(server);
        var kinds = new[] { ShippedModules.Kinds.Single(), new Kind("Kiosk Engine", "KioskEngine", new KioskModule(), time => new KioskDemonstration(time)) };
        return new OnlineCloud(pair, await CloudNode.StartAsync(TestCloud.Options(pair) with { Modules = [.. ShippedModules.All, kinds[1].Module], Kinds = kinds }, Cancel)) { Kinds = kinds };
    }

    /// <summary>A browser that nobody has signed in with yet.</summary>
    public OnlineBrowser Open() => new(this);

    /// <summary>The owner of the first business, after joining.</summary>
    public async Task<OnlineBrowser> JoinAsync(string name = "ayesha@example.com")
    {
        var browser = Open();
        await browser.JoinAsync(await InviteAsync(Pair.Sender.BusinessId, Pair.Sender.SiteId), name);
        return browser;
    }

    public Task<string> InviteAsync(Guid business, Guid site) => CloudNode.InviteAsync(TestCloud.Options(Pair), business, site, "Ayesha", Cancel);

    /// <summary>Adds a site with its own staff to the cloud. The person in the first site is an owner there too if it is the same business.</summary>
    public async Task<Guid> AddSiteAsync(Guid business, string name)
    {
        var site = Pair.Till.Site;
        var staff = business == Pair.Sender.BusinessId ? site.Staff : Enum.GetValues<StaffRole>().ToDictionary(r => r, _ => Guid.NewGuid());
        await CloudNode.ManageAsync(TestCloud.Options(Pair), business, Cancel);
        var context = new CommandContext(Guid.NewGuid(), business, Guid.NewGuid(), Guid.NewGuid(), staff[StaffRole.Owner], Time.Now);
        await new CommandEngine(
            Pair.CloudDatabase, Time, site.Modules,
            EngineHandlers.CreateAll(new SystemIdSource(Time), new SystemSecretSource(), TestSite.FastHasher, new NoticeList(), site.Modules, Time))
            .ExecuteAsync(
                new SetUpSite(Sample.Settings(staff) with { SiteName = name, Modules = ["restaurant"] }, TestSite.OwnerPin, "Counter", new SecretText(new string('k', 40)), "1"),
                context, Cancel);
        return context.SiteId;
    }

    /// <summary>Makes somebody else the owner of a site. The person keeps the role that is given, or does not work there any more.</summary>
    public async Task GiveAwayAsync(Guid site, Guid user, StaffRole? role)
    {
        await using var transaction = await Pair.CloudDatabase.BeginAsync(Pair.Sender.BusinessId, site, Cancel);
        var settings = (await transaction.Settings.FindLatestAsync(Cancel))!;
        var others = settings.Staff.Where(s => s.UserId != user).Append(new StaffMember(Guid.NewGuid(), "Bilal", StaffRole.Owner));
        await transaction.Settings.AddAsync(settings with { Staff = [.. others, .. role is { } kept ? [new StaffMember(user, "Ayesha", kept)] : Array.Empty<StaffMember>()] }, Cancel);
        await transaction.CommitAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await Node.DisposeAsync();
        await Pair.DisposeAsync();
    }
}
