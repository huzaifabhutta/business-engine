using System.Net;
using System.Security.Cryptography;
using App.Cloud.Releases;
using App.Release;
using App.Site;
using App.Site.Updates;
using App.Updates;
using App.Updates.Exchange;
using App.Updates.Packages;
using App.Updates.Programs;
using Engine.Storage.Sync;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sync;
using Engine.Sync;

namespace App.Cloud.Tests.Releases;

/// <summary>The real site program gets versions from the real cloud program.</summary>
public sealed class UpdateDownloadTests(PostgresServer server) : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("download-");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task A_site_gets_what_it_is_offered_and_forgets_what_is_taken_back()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var (shelf, options, _) = await PrepareAsync(pair);
        await using var cloud = await CloudNode.StartAsync(TestCloud.Options(pair) with { Releases = shelf }, Cancel);
        await using var node = await SiteNode.StartAsync(options with { Cloud = cloud.Address }, Cancel);
        var updates = new UpdateFolder(options.DataFolder);
        shelf.Add(Pack("1.1.0"));
        shelf.Offer("1.1.0", Guid.NewGuid());
        await Task.Delay(400, Cancel);
        Assert.Null(updates.Find());

        shelf.Offer("1.1.0", pair.Sender.SiteId);
        await WaitAsync(() => updates.Find() is not null);
        var (package, file) = updates.Find()!.Value;
        new PackageReader(await File.ReadAllTextAsync(In("public.pem"), Cancel), "x64", ThisProgram.Name).Unpack(package, file, "1.0.0", In("unpacked"));
        Assert.Equal(await File.ReadAllBytesAsync(In("built/BusinessEngine"), Cancel), await File.ReadAllBytesAsync(In("unpacked/BusinessEngine"), Cancel));

        // It is not downloaded again and again.
        var written = File.GetLastWriteTimeUtc(file);
        await Task.Delay(300, Cancel);
        Assert.Equal(written, File.GetLastWriteTimeUtc(file));
        shelf.Withdraw("1.1.0");
        await WaitAsync(() => updates.Find() is null);
    }

    [Fact]
    public async Task A_version_that_failed_here_or_is_not_newer_is_not_downloaded()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var (shelf, options, _) = await PrepareAsync(pair);
        options.Programs!.Write(new ProgramState("1.0.0") { Failed = ["1.1.0"] });
        shelf.Add(Pack("1.1.0"));
        shelf.Add(Pack("1.0.0"));
        shelf.Offer("1.1.0", null);
        await using var cloud = await CloudNode.StartAsync(TestCloud.Options(pair) with { Releases = shelf }, Cancel);
        await using var node = await SiteNode.StartAsync(options with { Cloud = cloud.Address }, Cancel);
        await Task.Delay(300, Cancel);
        Assert.False(Directory.Exists(new UpdateFolder(options.DataFolder).Path));
        shelf.Withdraw("1.1.0");
        shelf.Offer("1.0.0", null);
        await Task.Delay(300, Cancel);
        Assert.False(Directory.Exists(new UpdateFolder(options.DataFolder).Path));
    }

    [Theory]
    [InlineData(200_000)]
    [InlineData(500_000)]
    public async Task A_download_begins_again_if_what_is_here_already_is_wrong(int length)
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var (shelf, options, _) = await PrepareAsync(pair);
        var file = Pack("1.1.0");
        var bytes = await File.ReadAllBytesAsync(file, Cancel);
        shelf.Add(file);
        shelf.Offer("1.1.0", null);
        var updates = new UpdateFolder(options.DataFolder);
        Directory.CreateDirectory(updates.Path);
        var part = Path.Combine(updates.Path, $"{Convert.ToHexString(SHA256.HashData(bytes))}.part");

        await File.WriteAllBytesAsync(part, new byte[length], Cancel);
        await using var cloud = await CloudNode.StartAsync(TestCloud.Options(pair) with { Releases = shelf }, Cancel);
        await using var node = await SiteNode.StartAsync(options with { Cloud = cloud.Address }, Cancel);
        await WaitAsync(() => updates.Find() is not null);

        // The logs are complete when the program has stopped.
        await node.DisposeAsync();

        // It goes on after the first half, and then notices that this was wrong. What is too long cannot be a beginning at all.
        Assert.Equal(length < bytes.Length, ReadLogs(options).Contains("The download is damaged. It begins again.", StringComparison.Ordinal));
        Assert.Equal(bytes, await File.ReadAllBytesAsync(updates.Find()!.Value.File, Cancel));
        Assert.Equal(2, Directory.GetFiles(updates.Path).Length);
    }

    [Fact]
    public async Task Only_the_missing_part_comes_over_the_internet()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var (shelf, _, sender) = await PrepareAsync(pair);
        var bytes = await File.ReadAllBytesAsync(shelf.Add(Pack("1.1.0")) is var info ? In($"shelf/{info.FileName()}") : string.Empty, Cancel);
        shelf.Offer("1.1.0", null);
        await using var cloud = await CloudNode.StartAsync(TestCloud.Options(pair) with { Releases = shelf }, Cancel);
        var wire = new CountingWire();
        using var connection = new CloudConnection(cloud.Address, sender, wire);

        // The connection breaks after a third. What came stays.
        using var file = new MemoryStream();
        wire.BreakAfter = bytes.Length / 3;
        await Assert.ThrowsAsync<HttpRequestException>(() => connection.DownloadUpdateAsync(ThisProgram.Name, "x64", "1.1.0", file, Cancel));
        Assert.Equal(bytes.Length / 3, file.Length);
        wire.BreakAfter = null;
        await connection.DownloadUpdateAsync(ThisProgram.Name, "x64", "1.1.0", file, Cancel);
        Assert.Equal((bytes.Length - (bytes.Length / 3), HttpStatusCode.PartialContent), (wire.Length, wire.Status));
        Assert.Equal(bytes, file.ToArray());

        // Something in between does not know how to send a part.
        file.SetLength(100);
        file.Position = 100;
        wire.ForgetsRange = true;
        await connection.DownloadUpdateAsync(ThisProgram.Name, "x64", "1.1.0", file, Cancel);
        Assert.Equal(bytes, file.ToArray());
        shelf.Withdraw("1.1.0");
        Assert.Equal("update.not-offered", (await Assert.ThrowsAsync<CloudRefusedException>(() => connection.DownloadUpdateAsync(ThisProgram.Name, "x64", "1.1.0", file, Cancel))).Code);
    }

    [Fact]
    public async Task Each_program_is_offered_only_its_own_update_and_an_old_branch_that_does_not_name_its_program_still_gets_one()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var (shelf, _, sender) = await PrepareAsync(pair);
        shelf.Add(Pack("1.1.0"));
        shelf.Add(Pack("2.0.0", "KioskEngine"));
        shelf.Offer("1.1.0", null);
        shelf.Offer("KioskEngine-2.0.0", null);
        await using var cloud = await CloudNode.StartAsync(TestCloud.Options(pair) with { Releases = shelf }, Cancel);
        using var connection = new CloudConnection(cloud.Address, sender, new HttpClientHandler());
        using var old = new CloudConnection(cloud.Address, sender, new OldWire());
        Assert.Equal(("BusinessEngine", "1.1.0"), await FindAsync(connection, ThisProgram.First));
        Assert.Equal(("KioskEngine", "2.0.0"), await FindAsync(connection, "KioskEngine"));
        Assert.Null(await connection.FindUpdateAsync("OtherEngine", "x64", Cancel));
        Assert.Equal(("BusinessEngine", "1.1.0"), await FindAsync(old, ThisProgram.First));
        using var file = new MemoryStream();
        await old.DownloadUpdateAsync(ThisProgram.First, "x64", "1.1.0", file, Cancel);
        Assert.Equal(await File.ReadAllBytesAsync(In("out/BusinessEngine-1.1.0-x64.zip"), Cancel), file.ToArray());

        static async Task<(string, string)> FindAsync(CloudConnection branch, string program)
        {
            var info = SignedPackage.Parse((await branch.FindUpdateAsync(program, "x64", Cancel))!).ReadUnchecked();
            return (info.Program, info.Version);
        }
    }

    private async Task<(ReleaseShelf Shelf, SiteNodeOptions Options, SyncIdentity Sender)> PrepareAsync(SyncPair pair)
    {
        PackageWriter.CreateKey(In("private.pem"), In("public.pem"));
        var folder = pair.Till.Site.Raw.Folder;
        var key = await CloudNode.AllowAsync(TestCloud.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        await File.WriteAllTextAsync(Path.Combine(folder, "node-id"), $"{Guid.NewGuid()}", Cancel);
        await File.WriteAllTextAsync(Path.Combine(folder, "cloud-key"), key.Reveal(), Cancel);
        var programs = new ProgramFolder(In("Business Engine"));
        Directory.CreateDirectory(programs.FolderOf("1.0.0"));
        await File.WriteAllTextAsync(programs.ProgramOf("1.0.0"), "old", Cancel);
        var pause = TimeSpan.FromMilliseconds(50);
        return (new ReleaseShelf(In("shelf")), new SiteNodeOptions(folder)
        {
            Address = "http://127.0.0.1:0",
            EndsWithInput = true,
            Programs = programs,
            ComputerKind = "x64",
            UpdateTimes = new UpdateTimes { Ask = pause, Again = pause, Pause = TimeSpan.FromHours(1) },
        }, pair.Sender with { Key = key });
    }

    private string In(string path) => Path.Combine(_root.FullName, path);

    private string Pack(string version, string program = ThisProgram.First)
    {
        // Chance cannot be compressed, so the file has several pieces.
        Directory.CreateDirectory(In("built"));
        File.WriteAllBytes(In("built/BusinessEngine"), RandomNumberGenerator.GetBytes(400_000));
        return PackageWriter.Pack(In("built"), version, "x64", In("private.pem"), In("out"), program);
    }

    /// <summary>Asks as a branch did before there were several programs.</summary>
    private sealed class OldWire() : DelegatingHandler(new HttpClientHandler())
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var address = $"{request.RequestUri}";
            Assert.Contains("program=BusinessEngine&", address, StringComparison.Ordinal);
            request.RequestUri = new Uri(address.Replace("program=BusinessEngine&", "", StringComparison.Ordinal));
            return base.SendAsync(request, cancellationToken);
        }
    }

    private static string ReadLogs(SiteNodeOptions options) => string.Concat(Directory.GetFiles(Path.Combine(options.DataFolder, "logs")).Select(f =>
    {
        using var reader = new StreamReader(new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        return reader.ReadToEnd();
    }));

    private static async Task WaitAsync(Func<bool> isTrue)
    {
        for (var i = 0; !isTrue() && i < 500; i++) await Task.Delay(20, Cancel);
        Assert.True(isTrue(), "It never happens.");
    }

    /// <summary>The internet, which can break.</summary>
    private sealed class CountingWire() : DelegatingHandler(new SocketsHttpHandler())
    {
        public int? BreakAfter { get; set; }

        public bool ForgetsRange { get; set; }

        public long? Length { get; private set; }

        public HttpStatusCode Status { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (ForgetsRange) request.Headers.Range = null;
            var answer = await base.SendAsync(request, cancellationToken);
            (Length, Status) = (answer.Content.Headers.ContentLength, answer.StatusCode);
            if (BreakAfter is not { } most) return answer;
            var bytes = await answer.Content.ReadAsByteArrayAsync(cancellationToken);
            answer.Content = new StreamContent(new BrokenStream(bytes[..most]));
            return answer;
        }
    }

    /// <summary>Gives what it has, and then breaks instead of ending.</summary>
    private sealed class BrokenStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            await base.ReadAsync(buffer, cancellationToken) is var count and > 0 ? count : throw new IOException("The line is cut.");
    }
}
