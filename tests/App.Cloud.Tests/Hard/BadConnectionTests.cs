using System.Diagnostics;
using System.Net;
using Engine.Contracts.Sales;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;
using Engine.Sync;

namespace App.Cloud.Tests.Hard;

/// <summary>The internet as it often is: gone for days, slow, or cut in the middle of a message.</summary>
[Trait("Speed", "Slow")]
public sealed class BadConnectionTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Seven_busy_days_without_internet_are_sent_within_ten_minutes_and_all_totals_are_the_same()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        await pair.SendAllAsync();
        var first = DateOnly.FromDateTime(pair.Till.Site.Time.Now.UtcDateTime);
        for (var day = 0; day < 7; day++)
        {
            for (var i = 0; i < 2_000 - 2; i++) await SyncSenderTests.SellAsync(pair);
            await MixedWork.DoAsync(pair.Till);
            pair.Till.Site.Time.Now += TimeSpan.FromDays(1);
        }

        Assert.Equal(14_000, await pair.Till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM documents WHERE kind = 'Sale'"));
        var line = new SlowLine();
        using var connection = new CloudConnection(cloud.Address, pair.Sender, line);
        var sender = SyncSenderTests.Sender(pair, connection);
        var start = Stopwatch.GetTimestamp();
        await sender.SendAllAsync(sayHello: false, Cancel);
        var work = Stopwatch.GetElapsedTime(start);
        TestContext.Current.SendDiagnosticMessage(
            $"{line.Bytes / 1_000_000.0:0.0} MB in {line.Requests} messages: {line.Time.TotalSeconds:0} s on the line and {work.TotalSeconds:0} s of work.");
        Assert.True(line.Time + work < TimeSpan.FromMinutes(10), $"It took {line.Time + work}.");

        // A cloud that already has much must not become slower with every message.
        var (early, late) = (line.Answers.Take(10).Sum(a => a.TotalSeconds), line.Answers.SkipLast(1).TakeLast(10).Sum(a => a.TotalSeconds));
        Assert.True(late < early * 2, $"The first 10 messages took {early:0.0} s and the last 10 took {late:0.0} s.");

        Assert.Empty((await sender.CompareIfDueAsync(Cancel))!);
        await pair.CheckSameAsync();
        await MixedWork.CheckReportsAsync(pair, first, first.AddDays(6));
    }

    [Fact]
    public async Task A_connection_that_is_cut_two_hundred_times_loses_and_doubles_nothing()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        var scissors = new Scissors(new Random(200));
        using var connection = new CloudConnection(cloud.Address, pair.Sender, scissors);
        var sender = SyncSenderTests.Sender(pair, connection);
        var sales = new HashSet<Guid>();
        while (scissors.Cuts.Sum() < 200)
        {
            var sale = pair.Till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
            await pair.Till.SendAsync(new CompleteSale(sale));
            sales.Add(sale.SaleId);
            try
            {
                await sender.SendAllAsync(sayHello: true, Cancel);
            }
            catch (HttpRequestException)
            {
                // The next round tries again, as the site does.
            }
        }

        Assert.All(scissors.Cuts, count => Assert.InRange(count, 30, 200));
        scissors.IsSharp = false;
        await sender.SendAllAsync(sayHello: true, Cancel);
        await pair.CheckSameAsync();
        Assert.Equal(sales.Count, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM documents"));
        Assert.Empty((await sender.CompareIfDueAsync(Cancel))!);
    }

    /// <summary>Counts how long everything would take at 2 Mbps with 150 ms for each question and answer, without waiting that long.</summary>
    private sealed class SlowLine() : DelegatingHandler(new SocketsHttpHandler())
    {
        private const int HeaderBytes = 1_000;

        public long Bytes { get; private set; }

        public int Requests => Answers.Count;

        public List<TimeSpan> Answers { get; } = [];

        public TimeSpan Time => TimeSpan.FromSeconds(Bytes * 8 / 2_000_000.0) + (TimeSpan.FromMilliseconds(150) * Requests);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var start = Stopwatch.GetTimestamp();
            var response = await base.SendAsync(request, cancellationToken);
            Answers.Add(Stopwatch.GetElapsedTime(start));
            await response.Content.LoadIntoBufferAsync(cancellationToken);
            Bytes += request.Content!.Headers.ContentLength!.Value + response.Content.Headers.ContentLength!.Value + HeaderBytes;
            return response;
        }
    }

    /// <summary>Cuts the connection before a message, in the middle of it, or before its answer arrives.</summary>
    private sealed class Scissors(Random random) : DelegatingHandler(new SocketsHttpHandler())
    {
        public bool IsSharp { get; set; } = true;

        /// <summary>How often it was cut at each of the three moments.</summary>
        public int[] Cuts { get; } = new int[3];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var moment = IsSharp ? random.Next(4) : 3;
            if (moment < 3) Cuts[moment]++;
            if (moment == 0) throw new HttpRequestException("Cut before the message.");
            if (moment == 1) request.Content = new HalfContent(request.Content!, await request.Content!.ReadAsByteArrayAsync(cancellationToken), random);
            var response = await base.SendAsync(request, cancellationToken);
            if (moment != 2) return response;
            response.Dispose();
            throw new HttpRequestException("Cut before the answer.");
        }
    }

    /// <summary>Promises a whole message, but ends somewhere in it.</summary>
    private sealed class HalfContent : HttpContent
    {
        private readonly byte[] _whole;
        private readonly int _end;

        public HalfContent(HttpContent original, byte[] whole, Random random)
        {
            (_whole, _end) = (whole, random.Next(whole.Length));
            foreach (var (name, values) in original.Headers) Headers.TryAddWithoutValidation(name, values);
        }

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            await stream.WriteAsync(_whole.AsMemory(0, _end));
            await stream.FlushAsync();
            throw new IOException("Cut in the middle.");
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _whole.Length;
            return true;
        }
    }
}
