using System.Text.Json;
using App.Cloud.Releases;
using App.Cloud.Tests.Online;
using App.Release;
using App.Updates;
using Engine.Storage.Tests;

namespace App.Admin.Tests;

/// <summary>New versions go to a few branches first, and then to all.</summary>
public sealed class UpdateTests(PostgresServer server) : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("offered-");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task An_admin_offers_a_version_to_one_branch_then_to_all_and_takes_it_back()
    {
        PackageWriter.CreateKey(In("private.pem"), In("public.pem"));
        Directory.CreateDirectory(In("built"));
        await File.WriteAllTextAsync(In("built/BusinessEngine"), "A program", Cancel);
        var shelf = new ReleaseShelf(In("shelf"));
        foreach (var version in new[] { "1.9.0", "1.10.0" }) shelf.Add(PackageWriter.Pack(In("built"), version, "x64", In("private.pem"), In("out"), ThisProgram.First));

        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud, o => o with { Cloud = o.Cloud with { Releases = shelf } });
        var site = Guid.NewGuid();
        Assert.Equal(["1.10.0", "1.9.0"], (await admin.DoAsync("ListUpdates")).EnumerateArray().Select(u => u.GetProperty("release").GetString()));
        await admin.DoAsync("OfferUpdate", new { release = "1.10.0", toEveryone = false, sites = new[] { site } });
        Assert.Equal((false, site), Read(await admin.DoAsync("ListUpdates")));
        await admin.DoAsync("OfferUpdate", new { release = "1.10.0", toEveryone = true, sites = Array.Empty<Guid>() });
        Assert.Equal((true, site), Read(await admin.DoAsync("ListUpdates")));
        await admin.DoAsync("WithdrawUpdate", new { release = "1.10.0" });
        Assert.Equal((false, Guid.Empty), Read(await admin.DoAsync("ListUpdates")));

        Assert.Equal("request.invalid", await admin.RefusalAsync("OfferUpdate", new { release = "1.10.0", toEveryone = false, sites = Array.Empty<Guid>() }));
        foreach (var unknown in new[] { "2.0.0", "../../etc", "" }) Assert.Equal("update.unknown", await admin.RefusalAsync("OfferUpdate", new { release = unknown, toEveryone = true, sites = Array.Empty<Guid>() }));
        Assert.Equal(["update.withdrawn", "update.offered", "update.offered"], (await admin.DoAsync("ListActions")).EnumerateArray().Take(3).Select(a => a.GetProperty("action").GetString()));

        static (bool, Guid) Read(JsonElement updates) =>
            (updates[0].GetProperty("toEveryone").GetBoolean(), updates[0].GetProperty("sites").EnumerateArray().Select(s => s.GetGuid()).FirstOrDefault());
    }

    [Fact]
    public async Task Without_a_shelf_there_is_nothing_to_offer()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        Assert.Equal(0, (await admin.DoAsync("ListUpdates")).GetArrayLength());
        Assert.Equal("update.unknown", await admin.RefusalAsync("WithdrawUpdate", new { release = "1.0.0" }));
    }

    private string In(string file) => Path.Combine(_root.FullName, file);
}
