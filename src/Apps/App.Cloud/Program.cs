using System.Globalization;
using System.Text.Json;
using App.Cloud;
using App.Cloud.Online;
using App.Cloud.Releases;
using App.Updates;
using App.Web.Description;
using App.Web.Json;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Licences;
using Engine.Runtime.Modules;
using Engine.Runtime.Online;
using Engine.Runtime.Security;
using Engine.Storage;

var options = new CloudNodeOptions(Environment.GetEnvironmentVariable("ENGINE_DATABASE") ?? string.Empty)
{
    SecretKey = Environment.GetEnvironmentVariable("ENGINE_SECRET_KEY") is { Length: > 0 } key ? new SecretText(key) : null,
    LicenceKey = Environment.GetEnvironmentVariable("ENGINE_LICENCE_KEY") is { Length: > 0 } licenceKey ? new SecretText(licenceKey) : null,
    Releases = Environment.GetEnvironmentVariable("ENGINE_RELEASES") is { Length: > 0 } folder ? new ReleaseShelf(folder) : null,
    Support = SupportMember.Read(Environment.GetEnvironmentVariable("ENGINE_SUPPORT")),
};
switch (args)
{
    case ["--write-api-file", var target]:
        var json = new JsonSerializerOptions(ApiJson.Options) { WriteIndented = true };
        await File.WriteAllTextAsync(target, ApiDescription.Create(OnlineApi.DescribeOperations()).ToJsonString(json) + "\n");
        return 0;
    case ["--prepare"] when Environment.GetEnvironmentVariable("ENGINE_DATABASE_OWNER") is { Length: > 0 } owner:
        await PostgresDatabase.PrepareAsync(owner, new ModuleHost(options.Modules).Structures, CancellationToken.None);
        return 0;
    case ["--sites"] when Environment.GetEnvironmentVariable("ENGINE_DATABASE_OWNER") is { Length: > 0 } owner:
        Console.WriteLine(await CloudNode.DescribeSitesAsync(options with { Database = owner }));
        return 0;
    case ["--allow", var business, var site] when options.Database.Length > 0 && Guid.TryParse(business, out var businessId) && Guid.TryParse(site, out var siteId):
        Console.WriteLine((await CloudNode.AllowAsync(options, businessId, siteId)).Reveal());
        return 0;
    case ["--replace", var business, var site] when options.Database.Length > 0 && Guid.TryParse(business, out var businessId) && Guid.TryParse(site, out var siteId):
        try
        {
            Console.WriteLine((await CloudNode.ReplaceAsync(options, businessId, siteId)).Text.Reveal());
            return 0;
        }
        catch (RefusedException refusal)
        {
            await Console.Error.WriteLineAsync(refusal.Message);
            return 1;
        }

    case ["--manage", var business] when options.Database.Length > 0 && Guid.TryParse(business, out var businessId):
        Console.WriteLine(await CloudNode.ManageAsync(options, businessId) ? "The settings are managed here now." : "They were already managed here.");
        return 0;
    case ["--paid", var business, var site, var day] when options is { Database.Length: > 0, SecretKey: not null } && Guid.TryParse(business, out var businessId)
        && Guid.TryParse(site, out var siteId) && DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var paid):
        return await ChangeLicenceAsync(businessId, siteId, new ChangeLicence(paid, null));
    case ["--stop-licence" or "--continue-licence", var business, var site] when options is { Database.Length: > 0, SecretKey: not null } && Guid.TryParse(business, out var businessId)
        && Guid.TryParse(site, out var siteId):
        return await ChangeLicenceAsync(businessId, siteId, new ChangeLicence(null, args[0] == "--stop-licence"));
    case ["--new-licence-key"]:
        using (var pair = LicenceKey.Create())
        {
            Console.WriteLine($"For ENGINE_LICENCE_KEY, which nobody else may see: {pair.PrivateKey}");
            Console.WriteLine($"For the file with the public keys, which is built into the programs: {pair.PublicKey}");
        }

        return 0;
    case ["--support", var member] when member.IndexOfAny([';', '=']) < 0:
        var secret = LongSecret.Create(new SystemSecretSource());
        Console.WriteLine($"The key of {member}, which is shown only now: {secret.Reveal()}");
        Console.WriteLine($"Add this to ENGINE_SUPPORT and start the cloud again: {member}={LongSecret.Hash(secret)}");
        return 0;
    case ["--invite", var business, var site, var owner] when options is { Database.Length: > 0, SecretKey: not null }
        && Guid.TryParse(business, out var businessId) && Guid.TryParse(site, out var siteId):
        Console.WriteLine($"Send this link only to {owner}, with the address of the cloud in front. It works once, for 7 days:");
        Console.WriteLine(await CloudNode.InviteAsync(options, businessId, siteId, owner));
        return 0;
    case ["--release", var file] when options.Releases is { } shelf:
        return Try(() =>
        {
            var info = shelf.Add(file);
            var release = info.Program == ThisProgram.First ? info.Version : $"{info.Program}-{info.Version}";
            return $"Version {info.Version} of {info.Program} for {info.Kind} is here. Offer it with --offer {release} SITE-ID.";
        });
    case ["--offer", var version, var who] when options.Releases is { } shelf && (who == "everyone" || Guid.TryParse(who, out _)):
        return Try(() =>
        {
            shelf.Offer(version, Guid.TryParse(who, out var one) ? one : null);
            return $"Version {version} is offered to {who}.";
        });
    case ["--withdraw", var version] when options.Releases is { } shelf:
        return Try(() => shelf.Withdraw(version) ? $"Version {version} is no longer offered." : $"Version {version} was not offered.");
    case [] or ["--address", _] when options is { Database.Length: > 0, SecretKey: not null }:
        await using (var node = await CloudNode.StartAsync(args.Length == 0 ? options : options with { Address = args[1] }))
        {
            Console.WriteLine($"Ready at {node.Address}");
            await node.WaitForStopAsync();
        }

        return 0;
    default:
        await Console.Error.WriteLineAsync(CloudNodeOptions.Usage);
        return 2;
}

async Task<int> ChangeLicenceAsync(Guid business, Guid site, ChangeLicence change)
{
    try
    {
        Console.WriteLine(SiteWords.Describe(await CloudNode.ChangeLicenceAsync(options, business, site, change)));
        return 0;
    }
    catch (CommandRefusedException refusal)
    {
        await Console.Error.WriteLineAsync(refusal.Message);
        return 1;
    }
}

static int Try(Func<string> work)
{
    try
    {
        Console.WriteLine(work());
        return 0;
    }
    catch (IOException problem)
    {
        Console.Error.WriteLine(problem.Message);
        return 1;
    }
}
