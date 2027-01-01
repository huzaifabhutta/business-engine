using App.Site;
using Engine.Contracts.Security;
using Engine.Sync;

namespace App.Admin.Tests;

/// <summary>The power fails while the records of the computer before take the place of the empty database.</summary>
public sealed class InterruptedReplacementTests : IDisposable
{
    private static readonly string[] Old = ["node-id", "site.db-wal", "site.db-shm", "site.db"];
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("interrupted-");

    public void Dispose() => _root.Delete(recursive: true);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void After_a_power_cut_at_any_step_the_next_start_has_all_records(int moved)
    {
        var (node, code) = (Guid.NewGuid(), new ReplacementCode(Guid.NewGuid(), Guid.NewGuid(), new SecretText(new string('k', 64))));
        foreach (var file in Old) File.WriteAllText(In(file), "empty");
        using (var folder = DataFolder.Open(_root.FullName, null))
        {
            folder.SaveReplacement(code, node);
            using var download = folder.CreateDownload();
            File.WriteAllText(download.File, "all records");
            folder.BeginReplaced(code, download, node, DateTimeOffset.UnixEpoch);
        }

        const string Aside = "before-19700101T000000Z";
        if (moved > 0) Directory.CreateDirectory(In(Aside));
        foreach (var file in Old.Take(moved)) File.Move(In(file), In($"{Aside}/{file}"));
        if (moved > Old.Length) File.Move(In("site.db.real"), In("site.db"));

        using var after = DataFolder.Open(_root.FullName, null);
        Assert.Equal(("all records", $"{node}"), (File.ReadAllText(after.Database), File.ReadAllText(In("node-id"))));
        Assert.Equal(code.Key.Reveal(), after.FindCloudKey()?.Reveal());
        Assert.False(after.WentLive);
        Assert.Null(after.FindReplacement());
        foreach (var file in Old) Assert.Equal("empty", File.ReadAllText(In($"{Aside}/{file}")));
        foreach (var file in new[] { "going-live", "site.db.real", "site.db.download", "site.db-wal" }) Assert.False(File.Exists(In(file)), $"{file} is still there.");
    }

    private string In(string file) => Path.Combine(_root.FullName, file);
}
