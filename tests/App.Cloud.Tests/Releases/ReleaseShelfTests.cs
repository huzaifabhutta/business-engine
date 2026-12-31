using App.Cloud.Releases;
using App.Release;
using App.Updates;
using App.Updates.Packages;

namespace App.Cloud.Tests.Releases;

public sealed class ReleaseShelfTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("shelf-");
    private readonly ReleaseShelf _shelf;
    private readonly Guid _first = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();

    public ReleaseShelfTests()
    {
        PackageWriter.CreateKey(In("private.pem"), In("public.pem"));
        _shelf = new ReleaseShelf(In("shelf"));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task A_version_goes_to_chosen_sites_then_to_all_and_can_be_taken_back()
    {
        _shelf.Add(Pack("1.9.0"));
        _shelf.Add(Pack("1.10.0"));
        Assert.Null(await FindAsync(_first));
        _shelf.Offer("1.9.0", null);
        _shelf.Offer("1.10.0", _first);
        Assert.Equal(("1.10.0", "1.9.0"), (await FindAsync(_first), await FindAsync(_other)));
        _shelf.Offer("1.10.0", _other);
        Assert.Equal(("1.10.0", "1.10.0"), (await FindAsync(_first), await FindAsync(_other)));
        _shelf.Offer("1.10.0", null);
        Assert.Equal("1.10.0", await FindAsync(Guid.NewGuid()));
        Assert.True(_shelf.Withdraw("1.10.0"));
        Assert.False(_shelf.Withdraw("1.10.0"));
        Assert.Equal(("1.9.0", "1.9.0"), (await FindAsync(_first), await FindAsync(_other)));
    }

    [Fact]
    public async Task Each_kind_of_computer_gets_its_own_file_and_only_the_one_that_is_offered()
    {
        _shelf.Add(Pack("1.0.0"));
        _shelf.Add(Pack("1.1.0", "arm64"));
        _shelf.Offer("1.0.0", null);
        _shelf.Offer("1.1.0", null);
        File.Copy(In("shelf/BusinessEngine-1.0.0-x64.json"), In("shelf/BusinessEngine-1.0.0-other.json"));
        Assert.Equal(("1.0.0", "1.1.0", null), (await FindAsync(_first), await FindAsync(_first, "arm64"), await FindAsync(_first, "other")));
        Assert.Equal("BusinessEngine-1.0.0-x64.zip", Path.GetFileName(await _shelf.FindFileAsync(_first, ThisProgram.First, "x64", "1.0.0", Cancel)));
        Assert.Null(await _shelf.FindFileAsync(_first, ThisProgram.First, "x64", "1.1.0", Cancel));
        Assert.Null(await _shelf.FindFileAsync(_first, ThisProgram.First, "x64", "../../etc", Cancel));
    }

    [Fact]
    public async Task Each_program_gets_only_its_own_versions()
    {
        _shelf.Add(Pack("1.0.0"));
        _shelf.Add(Pack("3.0.0", program: "KioskEngine"));
        _shelf.Offer("1.0.0", null);
        Assert.Throws<IOException>(() => _shelf.Offer("3.0.0", null));
        Assert.Null(await FindAsync(_first, program: "KioskEngine"));
        _shelf.Offer("KioskEngine-3.0.0", _first);
        Assert.Equal(("1.0.0", "3.0.0"), (await FindAsync(_first), await FindAsync(_first, program: "KioskEngine")));
        Assert.Null(await FindAsync(_other, program: "KioskEngine"));
        Assert.Null(await _shelf.FindFileAsync(_first, ThisProgram.First, "x64", "3.0.0", Cancel));
        Assert.True(_shelf.Withdraw("KioskEngine-3.0.0"));
        Assert.Equal("1.0.0", await FindAsync(_first));
    }

    [Fact]
    public void Mistakes_are_explained_before_any_site_notices()
    {
        Assert.Contains("--release", Assert.Throws<IOException>(() => _shelf.Offer("1.0.0", null)).Message, StringComparison.Ordinal);
        _shelf.Add(Pack("1.0.0"));

        // The same package twice is fine. Another program under the same version is not.
        _shelf.Add(In("out-1.0.0/BusinessEngine-1.0.0-x64.zip"));
        Assert.Contains("needs a new version", Assert.Throws<IOException>(() => _shelf.Add(Pack("1.0.0", content: "changed"))).Message, StringComparison.Ordinal);
        var damaged = Pack("2.0.0");
        File.AppendAllText(damaged, "x");
        Assert.Throws<PackageException>(() => _shelf.Add(damaged));
        Assert.Throws<IOException>(() => _shelf.Offer("2.0.0", null));
    }

    private string In(string path) => Path.Combine(_root.FullName, path);

    private string Pack(string version, string kind = "x64", string content = "program", string program = ThisProgram.First)
    {
        Directory.CreateDirectory(In("built"));
        File.WriteAllText(In("built/BusinessEngine"), content);
        return PackageWriter.Pack(In("built"), version, kind, In("private.pem"), In($"out-{version}"), program);
    }

    private async Task<string?> FindAsync(Guid site, string kind = "x64", string program = ThisProgram.First) =>
        await _shelf.FindAsync(site, program, kind, Cancel) is { } text ? SignedPackage.Parse(text).ReadUnchecked().Version : null;
}
