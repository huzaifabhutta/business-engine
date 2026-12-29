using System.Net;
using System.Net.Sockets;

namespace App.Printing.Tests.Printers;

/// <summary>A network printer that behaves as badly as real ones do.</summary>
internal sealed class SimulatedPrinter : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _work;

    /// <summary>Switches the printer on.</summary>
    /// <param name="port">Where it was before, or 0 for a new place.</param>
    public SimulatedPrinter(int port = 0)
    {
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _work = Task.Run(WorkAsync);
    }

    public int Port { get; }

    public PrintedPaper Paper { get; } = new();

    /// <summary>Old and cheap ones never say anything.</summary>
    public bool Answers { get; init; } = true;

    /// <summary>Some do not know the question that is answered after printing.</summary>
    public bool KnowsWhenDone { get; init; } = true;

    public bool IsOpen { get; set; }

    public bool IsBroken { get; set; }

    /// <summary>How many bytes it prints until the paper is used up.</summary>
    public int PaperLeft { get; set; } = int.MaxValue;

    /// <summary>After how many bytes the cable is pulled out.</summary>
    public int CutsOffAfter { get; set; } = int.MaxValue;

    /// <summary>After how many bytes it stops reading but stays connected.</summary>
    public int HangsAfter { get; set; } = int.MaxValue;

    /// <summary>How many bytes came that were no questions.</summary>
    public int Received { get; private set; }

    /// <summary>Switches it off. Doing it twice does no harm.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_stop.IsCancellationRequested) return;
        await _stop.CancelAsync();
        await _work;
        _listener.Stop();
    }

    private async Task WorkAsync()
    {
        try
        {
            while (true)
            {
                using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                client.ReceiveBufferSize = 4_096;
                await ServeAsync(client);
            }
        }
        catch (OperationCanceledException)
        {
            // The test is over.
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        var stream = client.GetStream();
        var part = new byte[1_024];
        var last = new List<byte>();
        try
        {
            while (await stream.ReadAsync(part, _stop.Token) is > 0 and var length)
            {
                var bytes = part.AsMemory(0, length);
                last = [.. last.Concat(part[..length]).TakeLast(6)];
                var asksNow = last.SequenceEqual<byte>([0x10, 0x04, 2, 0x10, 0x04, 4]);
                var asksWhenDone = last.TakeLast(3).SequenceEqual<byte>([0x1D, 0x72, 1]);
                Received += length - (asksNow ? 6 : asksWhenDone ? 3 : 0);
                if (Received >= CutsOffAfter)
                {
                    // Without any farewell. Closing in the usual way would say goodbye first.
                    client.Client.Close(0);
                    return;
                }

                if (Received >= HangsAfter) await Task.Delay(Timeout.Infinite, _stop.Token);
                if (asksNow && Answers) await stream.WriteAsync(DescribeNow(), _stop.Token);

                // Without paper it still takes a little and answers questions, but prints nothing more.
                var printed = asksNow ? 0 : Math.Clamp(PaperLeft, 0, length);
                PaperLeft -= printed;
                Paper.Feed(bytes.Span[..printed]);
                if (asksWhenDone && Answers && KnowsWhenDone && PaperLeft > 0) await stream.WriteAsync(new byte[] { 0 }, _stop.Token);
            }
        }
        catch (IOException)
        {
            // The other side hung up.
        }
    }

    private byte[] DescribeNow()
    {
        var state = 0x12 | (IsOpen ? 0x04 : 0) | (PaperLeft <= 0 ? 0x20 : 0) | (IsBroken ? 0x40 : 0);
        return [(byte)state, (byte)(0x12 | (PaperLeft <= 0 ? 0x60 : 0))];
    }
}
