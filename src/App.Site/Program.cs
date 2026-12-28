using System.Text.Json;
using App.Site;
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
    await using var node = await SiteNode.StartAsync(options);
    Console.WriteLine($"Ready at {node.Address}");
    await node.WaitForStopAsync();
    return 0;
}
catch (IOException problem)
{
    await Console.Error.WriteLineAsync(problem.Message);
    return 1;
}
