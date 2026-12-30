using App.Site.Demonstration;
using Demo = App.Site.Demonstration.Demonstration;

namespace App.Site.Tests;

/// <summary>The whole demonstration, as it is after its command. It takes a while, so it is made once.</summary>
public sealed class EightWeeks : IAsyncLifetime
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("engine-demo");

    /// <summary>Nine in the evening in Lahore, when the hall is busy.</summary>
    internal static DateTimeOffset Evening { get; } = new(2026, 12, 28, 21, 0, 0, TimeSpan.FromHours(5));

    internal DemoClock Clock { get; } = new(Evening);

    internal SiteNode Node { get; private set; } = null!;

    internal DemoSite Site { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        var options = new SiteNodeOptions(_folder.FullName) { Address = "http://127.0.0.1:0", Time = Clock };
        Site = await Demo.PrepareAsync(options, _ => { });
        Node = await SiteNode.StartAsync(options);
    }

    public async ValueTask DisposeAsync()
    {
        await Node.DisposeAsync();
        _folder.Delete(recursive: true);
    }
}
