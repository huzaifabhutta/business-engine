using System.IO.Compression;
using System.Security.Cryptography;
using App.Release;
using App.Updates.Packages;

namespace App.Updates.Tests;

public sealed class PackageTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("packages-");
    private readonly string _privateFile;
    private readonly string _publicKey;

    public PackageTests()
    {
        _privateFile = In("private.pem");
        PackageWriter.CreateKey(_privateFile, In("public.pem"));
        _publicKey = File.ReadAllText(In("public.pem"));
        Directory.CreateDirectory(In("built/words"));
        File.WriteAllText(In("built/BusinessEngine.dll"), "the program");
        File.WriteAllText(In("built/words/ur.json"), "چائے");
    }

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public void A_signed_package_is_unpacked_with_everything_in_it()
    {
        var (signed, file) = Pack("1.10.0", "x64");
        new PackageReader(_publicKey, "x64", ThisProgram.First).Unpack(signed, file, "1.9.0", In("new"));
        Assert.Equal(("the program", "چائے"), (File.ReadAllText(In("new/BusinessEngine.dll")), File.ReadAllText(In("new/words/ur.json"))));
        Assert.Equal("BusinessEngine-1.10.0-x64.zip", Path.GetFileName(file));
    }

    [Fact]
    public void Nothing_is_accepted_from_anybody_else()
    {
        PackageWriter.CreateKey(In("stranger.pem"), In("stranger-public.pem"));
        var (_, file) = Pack("1.1.0", "x64");
        var info = SignedPackage.Parse(File.ReadAllText(Path.ChangeExtension(file, ".json"))).ReadUnchecked();
        Refuses("not signed by us", PackageWriter.Sign(info, File.ReadAllText(In("stranger.pem"))), file);
        Refuses("not signed by us", new SignedPackage(PackageWriter.Sign(info, File.ReadAllText(_privateFile)).Content, string.Empty), file);
        Refuses("not signed by us", new SignedPackage(PackageWriter.Sign(info, File.ReadAllText(_privateFile)).Content, "no signature!"), file);
        var refusal = Assert.Throws<PackageException>(() => new PackageReader(null, "x64", ThisProgram.First).Check(PackageWriter.Sign(info, File.ReadAllText(_privateFile)), "1.0.0"));
        Assert.Contains("built without a key", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Whatever_is_changed_afterwards_is_noticed()
    {
        var (signed, file) = Pack("1.1.0", "x64");
        Refuses("not signed by us", signed with { Content = signed.Content.Replace("1.1.0", "1.2.0", StringComparison.Ordinal) }, file);

        // One changed byte in the middle, then one more at the end.
        var bytes = File.ReadAllBytes(file);
        bytes[bytes.Length / 2] ^= 1;
        File.WriteAllBytes(file, bytes);
        Refuses("damaged", signed, file);
        bytes[bytes.Length / 2] ^= 1;
        File.WriteAllBytes(file, [.. bytes, 0]);
        Refuses("damaged", signed, file);
        File.WriteAllBytes(file, bytes);
        new PackageReader(_publicKey, "x64", ThisProgram.First).Unpack(signed, file, "1.0.0", In("good"));
    }

    [Theory]
    [InlineData("1.0.0", "x64", "1.0.0 is already used")]
    [InlineData("0.9.9", "x64", "1.0.0 is already used")]
    [InlineData("1.1.0", "arm64", "for arm64")]
    public void An_old_version_and_one_for_another_kind_of_computer_are_refused(string version, string kind, string reason)
    {
        var (signed, file) = Pack(version, kind);
        Refuses(reason, signed, file);
    }

    [Fact]
    public void An_update_of_another_program_is_refused_and_one_without_a_name_is_for_the_first_program()
    {
        var file = PackageWriter.Pack(In("built"), "1.1.0", "x64", _privateFile, In("out"), "KioskEngine");
        Assert.Equal("KioskEngine-1.1.0-x64.zip", Path.GetFileName(file));
        var other = SignedPackage.Parse(File.ReadAllText(Path.ChangeExtension(file, ".json")));
        Refuses("The update is for KioskEngine, and this is BusinessEngine.", other, file);
        Assert.Equal("KioskEngine", new PackageReader(_publicKey, "x64", "KioskEngine").Check(other, "1.0.0").Program);

        // As it was written before there were several programs.
        using var key = ECDsa.Create();
        key.ImportFromPem(File.ReadAllText(_privateFile));
        const string Content = """{"version":"1.1.0","kind":"x64","size":1,"sha256":"00"}""";
        var old = new SignedPackage(Content, Convert.ToBase64String(key.SignData(System.Text.Encoding.UTF8.GetBytes(Content), HashAlgorithmName.SHA256)));
        Assert.Equal("BusinessEngine-1.1.0-x64.zip", new PackageReader(_publicKey, "x64", ThisProgram.First).Check(old, "1.0.0").FileName());
        Assert.Throws<PackageException>(() => new PackageReader(_publicKey, "x64", "KioskEngine").Check(old, "1.0.0"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("../Engine")]
    [InlineData("Engine 2")]
    public void The_name_of_a_program_has_only_letters_because_it_names_a_file(string program) =>
        Assert.Throws<PackageException>(() => PackageWriter.Sign(new PackageInfo("1.0.0", "x64", 1, "00", program), File.ReadAllText(_privateFile)).ReadUnchecked());

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("words/../../outside.txt")]
    [InlineData("/outside.txt")]
    public void A_path_that_leaves_the_folder_writes_nothing_there(string path)
    {
        var file = In("bad.zip");
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Create)) zip.CreateEntry(path).Open().Dispose();
        var info = new PackageInfo("1.1.0", "x64", new FileInfo(file).Length, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))));
        Refuses("cannot be unpacked", PackageWriter.Sign(info, File.ReadAllText(_privateFile)), file);
        Assert.False(File.Exists(In("outside.txt")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("<html>Sign in to this Wi-Fi</html>")]
    public void Something_else_in_the_place_of_the_signed_text_is_refused(string text) => Assert.Throws<PackageException>(() => SignedPackage.Parse(text));

    [Theory]
    [InlineData("../..")]
    [InlineData("1.2")]
    [InlineData("1.2.0.4")]
    [InlineData("01.2.0")]
    [InlineData("")]
    public void A_version_is_always_three_numbers_because_it_names_a_folder(string version) =>
        Assert.Throws<PackageException>(() => PackageWriter.Sign(new PackageInfo(version, "x64", 1, "00"), File.ReadAllText(_privateFile)).ReadUnchecked());

    [Fact]
    public void A_key_is_never_replaced_and_only_its_owner_can_read_it()
    {
        var before = File.ReadAllText(_privateFile);
        Assert.Throws<IOException>(() => PackageWriter.CreateKey(_privateFile, In("public.pem")));
        Assert.Equal((before, _publicKey), (File.ReadAllText(_privateFile), File.ReadAllText(In("public.pem"))));
        Assert.DoesNotContain("PRIVATE", _publicKey, StringComparison.Ordinal);
        if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(_privateFile));
    }

    private string In(string path) => Path.Combine(_root.FullName, path);

    private (SignedPackage Signed, string File) Pack(string version, string kind)
    {
        var file = PackageWriter.Pack(In("built"), version, kind, _privateFile, In("out"));
        return (SignedPackage.Parse(File.ReadAllText(Path.ChangeExtension(file, ".json"))), file);
    }

    private void Refuses(string reason, SignedPackage signed, string file)
    {
        var refusal = Assert.Throws<PackageException>(() => new PackageReader(_publicKey, "x64", ThisProgram.First).Unpack(signed, file, "1.0.0", In("refused")));
        Assert.Contains(reason, refusal.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.Exists(In("refused")) ? Directory.GetFiles(In("refused")) : []);
    }
}
