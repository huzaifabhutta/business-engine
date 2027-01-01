using System.Data.Common;
using App.Admin;
using App.Cloud;
using App.Cloud.Releases;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;

static string? Read(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;

if (Read("ENGINE_DATABASE") is not { } database || Read("ENGINE_DATABASE_OWNER") is not { } owner || Read("ENGINE_SECRET_KEY") is not { } key || (args.Length > 0 && args[0] is not ("--address" or "--invite")))
{
    await Console.Error.WriteLineAsync(AdminOptions.Usage);
    return 2;
}

try
{
    var cloud = new CloudNodeOptions(database) { SecretKey = new SecretText(key), Releases = Read("ENGINE_RELEASES") is { } folder ? new ReleaseShelf(folder) : null };
    var options = new AdminOptions(cloud, owner) { Online = Read("ENGINE_ONLINE_ADDRESS") is { } online ? new Uri(online) : null };
    switch (args)
    {
        case ["--invite", var signInName, var name]:
            var link = await AdminNode.InviteAsync(options, name, signInName);
            Console.WriteLine($"Send this link only to {name}, with the address of this program in front. It works once, for 7 days:");
            Console.WriteLine(link);
            return 0;
        case [] or ["--address", _]:
            await using (var node = await AdminNode.StartAsync(args.Length == 0 ? options : options with { Address = args[1] }))
            {
                Console.WriteLine($"Ready at {node.Address}");
                await node.WaitForStopAsync();
            }

            return 0;
        default:
            await Console.Error.WriteLineAsync(AdminOptions.Usage);
            return 2;
    }
}
catch (Exception problem) when (problem is CommandRefusedException or DbException or ArgumentException or FormatException or IOException)
{
    // Whoever is at the server needs to know what to change, and not where in the program it was noticed.
    await Console.Error.WriteLineAsync(problem.Message);
    return 1;
}
