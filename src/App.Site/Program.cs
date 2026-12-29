using System.Text.Json;
using App.Site;
using App.Site.Demonstration;
using App.Site.Recovery;
using App.Web.Description;
using App.Web.Json;

if (SiteNodeOptions.Read(args) is not { } options)
{
    await Console.Error.WriteLineAsync(SiteNodeOptions.Usage);
    return 2;
}

if (options.DescriptionFile is { } file)
{
    var json = new JsonSerializerOptions(ApiJson.Options) { WriteIndented = true };
    await File.WriteAllTextAsync(file, ApiDescription.Create(SiteNode.DescribeOperations()).ToJsonString(json) + "\n");
    return 0;
}

try
{
    if (options.RestoreFile is { } backup)
    {
        Console.WriteLine(RecoveryWords.Describe(await SiteRestore.RunAsync(options, backup, () => Ask("Recovery key"), CancellationToken.None)));
        return 0;
    }

    if (options.IsReplacement)
    {
        Console.WriteLine(RecoveryWords.Describe(await new SiteReplacement(options, () => Ask("Code of our support"), Console.WriteLine).RunAsync(CancellationToken.None)));
        return 0;
    }

    if (options.RecoverySource is { } source)
    {
        Console.WriteLine(RecoveryWords.Describe(await SiteRecovery.RunAsync(options, source, () => Ask("Recovery key"), CancellationToken.None)));
        return 0;
    }

    if (options.AccessStation is { } station)
    {
        Console.WriteLine(RecoveryWords.Describe(await SiteAccess.RunAsync(options, station, CancellationToken.None)));
        return 0;
    }

    var demo = options.IsDemonstration ? await Demonstration.PrepareAsync(options, Console.WriteLine) : null;
    await using var node = await SiteNode.StartAsync(options with { Connectors = ShippedConnectors.All });
    if (node.Damage is { } damage) Console.WriteLine($"The database is damaged, so nothing can be sold. The address below shows what to do. {damage}");
    Console.WriteLine($"Ready at {node.Address}");
    if (node.AddressForOthers is { } others) Console.WriteLine($"Tablets and phones in the same network open {others}");
    using var stop = new CancellationTokenSource();
    var welcome = Task.CompletedTask;
    if (demo is not null)
    {
        Console.WriteLine($"Everything here is invented. The PIN of everyone is {DemoRestaurant.Pin}.");
        welcome = Demonstration.WelcomeDevicesAsync(node, demo, stop.Token);
    }

    await node.WaitForStopAsync();
    await stop.CancelAsync();
    await welcome;
    return 0;
}
catch (IOException problem)
{
    await Console.Error.WriteLineAsync(problem.Message);
    return 1;
}

static string? Ask(string what)
{
    Console.Write($"{what}: ");
    return Console.ReadLine();
}
