using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using App.Shipped;
using App.Site;
using Engine.Contracts.Security;
using Engine.Storage.Sync;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sync;
using Engine.Sync;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace App.Cloud.Tests;

public sealed class CloudNodeTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_site_program_sends_a_sale_to_the_cloud_program_within_ten_seconds()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(TestCloud.Options(pair) with { Time = TimeProvider.System }, Cancel);
        var key = await CloudNode.AllowAsync(TestCloud.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        await pair.Till.Site.BecomeLiveAsync(Sample.Submission with { Mode = Engine.Core.Taxes.OperatingMode.Live, Registrations = new Dictionary<string, string> { ["1"] = "700001" } });

        var folder = pair.Till.Site.Raw.Folder;
        await File.WriteAllTextAsync(Path.Combine(folder, "node-id"), $"{Guid.NewGuid()}", Cancel);
        var options = new SiteNodeOptions(folder) { Address = "http://127.0.0.1:0", Cloud = cloud.Address };

        // A computer that nobody connected yet works alone.
        await using (await SiteNode.StartAsync(options, Cancel)) { }
        Assert.Equal(0, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM documents"));

        await File.WriteAllTextAsync(Path.Combine(folder, "cloud-key"), "short", Cancel);
        var damaged = await Assert.ThrowsAsync<IOException>(() => SiteNode.StartAsync(options, Cancel));
        Assert.Contains("cloud-key", damaged.Message, StringComparison.Ordinal);

        await File.WriteAllTextAsync(Path.Combine(folder, "cloud-key"), $" {key.Reveal()}\n", Cancel);
        await using (var node = await SiteNode.StartAsync(options, Cancel))
        {
            var till = pair.Till;
            var sale = till.Example(Engine.Storage.Tests.Sales.Till.Pay(Engine.Contracts.Sales.PaymentMethod.Cash, 2_204));
            await node.Engine.ExecuteAsync(new Engine.Contracts.Sales.CompleteSale(sale), till.Site.Context(), Cancel);
            var isThere = false;
            for (var i = 0; i < 100 && !isThere; i++)
            {
                await Task.Delay(100, Cancel);
                isThere = await pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM documents WHERE document_id = '{sale.SaleId}'") == 1;
            }

            Assert.True(isThere, "The sale did not reach the cloud within 10 seconds.");
        }

        // The file only opens for the person who runs the program, and the key is in no other one.
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(folder, "cloud-key")));
        Assert.DoesNotContain(key.Reveal(), (await pair.Till.Site.Raw.ReadEverythingAsync()).Replace($" {key.Reveal()}\n", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Broken_and_hostile_messages_are_refused_and_the_cloud_goes_on()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(TestCloud.Options(pair), Cancel);
        using var http = new HttpClient { BaseAddress = cloud.Address };
        var bomb = Zip(new byte[SyncMessage.MaxUnpackedBytes + 1]);
        Assert.InRange(bomb.Length, 1, 100_000);

        foreach (var (status, code, body) in new[]
        {
            (400, "request.invalid", "not zipped"u8.ToArray()),
            (400, "request.invalid", Zip("not json"u8.ToArray())),
            (400, "request.invalid", Zip("{}"u8.ToArray())),
            (400, "request.invalid", Zip("""{"first":1,"previous":"","startsCopy":true,"isComplete":true,"entries":[{"table":"items","row":[1]}]}"""u8.ToArray())),
            (400, "request.invalid", Zip("""{"first":-5,"previous":"","startsCopy":true,"isComplete":true,"entries":[]}"""u8.ToArray())),
            (413, "sync.too-large", bomb),
        })
        {
            Assert.Equal((status, code), await PostAsync(http, body, pair.Sender));
        }

        // Without the right key, nobody reads the message at all.
        Assert.Equal((401, "sync.unknown-site"), await PostAsync(http, bomb, pair.Sender with { Key = new SecretText(new string('x', 64)) }));
        using var nameless = await http.PostAsync(new Uri(SyncHeaders.BatchPath, UriKind.Relative), new ByteArrayContent(bomb), Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, nameless.StatusCode);

        using var connection = new CloudConnection(cloud.Address, pair.Sender);
        await TestCloud.Sender(pair, connection).SendAllAsync(sayHello: false, Cancel);
        await pair.CheckSameAsync();
    }

    [Fact]
    public async Task A_cloud_with_a_certificate_that_nobody_vouches_for_gets_nothing()
    {
        using var secret = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", secret, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var own = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var certificate = X509CertificateLoader.LoadPkcs12(own.Export(X509ContentType.Pfx), null);
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseKestrelHttpsConfiguration().ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 0, l => l.UseHttps(certificate)));
        builder.Logging.ClearProviders();
        await using var web = builder.Build();
        var requests = 0;
        web.MapPost(SyncHeaders.BatchPath, () => ++requests);
        await web.StartAsync(Cancel);

        using var connection = new CloudConnection(
            new Uri(web.Urls.Single().Replace("127.0.0.1", "localhost", StringComparison.Ordinal)),
            new SyncIdentity(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new SecretText("key")));
        var problem = await Assert.ThrowsAsync<HttpRequestException>(() => connection.SendAsync(new SyncBatch(1, "", true, true, []), Cancel));
        Assert.IsType<AuthenticationException>(problem.InnerException);
        Assert.Equal(0, requests);
    }

    [Fact]
    public async Task The_key_does_not_follow_when_the_cloud_points_elsewhere()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        await using var web = builder.Build();
        var stolen = 0;
        web.MapPost(SyncHeaders.BatchPath, () => Results.Redirect("/elsewhere", preserveMethod: true));
        web.MapPost("/elsewhere", () => ++stolen);
        await web.StartAsync(Cancel);
        using var connection = new CloudConnection(
            new Uri(web.Urls.Single()), new SyncIdentity(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new SecretText("key")));
        await Assert.ThrowsAsync<HttpRequestException>(() => connection.SendAsync(new SyncBatch(1, "", true, true, []), Cancel));
        Assert.Equal(0, stolen);
    }

    [Fact]
    public void Passwords_take_as_long_to_try_out_as_the_advice_says() => Assert.Equal(600_000, new CloudNodeOptions("").PasswordRounds);

    [Fact]
    public void The_cloud_knows_the_same_modules_as_the_site_program() =>
        Assert.Equal(ShippedModules.All.Select(m => m.GetType()), new CloudNodeOptions("").Modules.Select(m => m.GetType()));

    private static byte[] Zip(byte[] content)
    {
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.Optimal)) gzip.Write(content);
        return packed.ToArray();
    }

    private static async Task<(int Status, string? Code)> PostAsync(HttpClient http, byte[] body, SyncIdentity sender)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, SyncHeaders.BatchPath) { Content = new ByteArrayContent(body) };
        request.Headers.Add(SyncHeaders.BusinessId, $"{sender.BusinessId}");
        request.Headers.Add(SyncHeaders.SiteId, $"{sender.SiteId}");
        request.Headers.Add(SyncHeaders.NodeId, $"{sender.NodeId}");
        request.Headers.Add(SyncHeaders.SiteKey, sender.Key.Reveal());
        using var answer = await http.SendAsync(request, Cancel);
        return ((int)answer.StatusCode, (await answer.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("code").GetString());
    }
}
