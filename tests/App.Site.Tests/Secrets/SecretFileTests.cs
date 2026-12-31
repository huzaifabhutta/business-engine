using App.Site.Secrets;
using Engine.Contracts.Security;
using Engine.Sync;

namespace App.Site.Tests.Secrets;

public sealed class SecretFileTests : IDisposable
{
    private const string Key = "0123456789abcdef0123456789abcdef0123456789abcdef";
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("engine-secrets");
    private readonly ComputerProtection _computer = new();

    [Fact]
    public async Task A_cloud_key_that_a_person_put_there_is_encrypted_at_the_first_start()
    {
        await using var node = await TestNode.StartAsync();
        await node.Node.DisposeAsync();
        await File.WriteAllTextAsync(Path.Combine(node.Folder, "cloud-key"), $" {Key}\n", TestContext.Current.CancellationToken);

        // Nobody answers there, and that is not needed.
        var options = node.Options() with { Cloud = new Uri("http://127.0.0.1:9"), Protection = _computer };
        await using (await SiteNode.StartAsync(options, TestContext.Current.CancellationToken)) AssertNothingIsReadable(node.Folder);
        using var folder = DataFolder.Open(node.Folder, _computer);
        Assert.Equal(Key, folder.FindCloudKey()!.Reveal());
    }

    [Fact]
    public void Every_secret_is_encrypted_from_the_beginning_and_comes_back()
    {
        using var folder = DataFolder.Open(_folder.FullName, _computer);
        var code = new ReplacementCode(Guid.NewGuid(), Guid.NewGuid(), new SecretText(Key));
        var node = Guid.NewGuid();
        folder.SaveCloudKey(new SecretText(Key));
        folder.PrepareKey(new SecretText(Key), node);
        folder.SaveReplacement(code, node);
        new SecretFiles(_computer, true).Save(In("tax-key"), new SecretText(Key));

        AssertNothingIsReadable(_folder.FullName);
        Assert.Equal(Key, folder.FindCloudKey()!.Reveal());
        Assert.Equal((code.Text.Reveal(), node), (folder.FindReplacement()!.Value.Code.Text.Reveal(), folder.FindReplacement()!.Value.NodeId));
        Assert.Equal(Key, new SecretFiles(_computer, true).Read(In("tax-key")).Reveal());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_key_of_a_registered_site_is_only_used_when_that_site_was_set_up(bool isProtected)
    {
        using var folder = DataFolder.Open(_folder.FullName, isProtected ? _computer : null);
        var site = Guid.NewGuid();
        foreach (var known in new Guid?[] { null, Guid.NewGuid() })
        {
            folder.PrepareKey(new SecretText(Key), known);
            Assert.Equal(Key, folder.FindPreparedKey()!.Reveal());
            folder.UsePreparedKey(site);
            Assert.Null(folder.FindPreparedKey());
            Assert.Null(folder.FindCloudKey());
        }

        folder.PrepareKey(new SecretText(Key), site);
        folder.UsePreparedKey(site);
        Assert.Equal(Key, folder.FindCloudKey()!.Reveal());
        Assert.False(File.Exists(In("cloud-key-prepared")));
    }

    [Fact]
    public void A_file_from_another_computer_or_a_damaged_one_is_refused_with_advice()
    {
        var files = new SecretFiles(_computer, true);
        files.Save(In("cloud-key"), new SecretText(Key));
        var problem = Assert.Throws<IOException>(() => new SecretFiles(new ComputerProtection(), true).Read(In("cloud-key")));
        Assert.Contains("Ask support for a new key", problem.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Key, problem.ToString(), StringComparison.Ordinal);

        File.WriteAllText(In("cloud-key"), "protected:nonsense");
        Assert.Throws<IOException>(() => files.Read(In("cloud-key")));
    }

    [Fact]
    public void A_program_on_windows_without_protection_keeps_and_uses_no_secret()
    {
        var files = new SecretFiles(null, true);
        Assert.Contains("Windows app", Assert.Throws<IOException>(() => files.Save(In("new"), new SecretText(Key))).Message, StringComparison.Ordinal);
        Assert.Empty(_folder.GetFiles());

        File.WriteAllText(In("cloud-key"), Key);
        Assert.Throws<IOException>(() => files.Read(In("cloud-key")));
    }

    [Fact]
    public void Without_windows_only_the_person_who_runs_the_program_can_open_the_file()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows encrypts it instead.");
        File.WriteAllText(In("cloud-key"), Key);
        var files = new SecretFiles(null, false);
        Assert.Equal(Key, files.Read(In("cloud-key")).Reveal());
        files.Save(In("tax-key"), new SecretText(Key));
        Assert.All(_folder.GetFiles(), f => Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, f.UnixFileMode));
    }

    public void Dispose() => _folder.Delete(recursive: true);

    private string In(string name) => Path.Combine(_folder.FullName, name);

    private static void AssertNothingIsReadable(string folder)
    {
        foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Where(f => Path.GetFileName(f) != "in-use"))
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream, System.Text.Encoding.Latin1);
            Assert.DoesNotContain(Key, reader.ReadToEnd(), StringComparison.Ordinal);
        }
    }
}
