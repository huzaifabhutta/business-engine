using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace App.Site.Tests.Taxes;

/// <summary>
/// Behaves like the program of the Punjab tax authority on the computer of a site, on a free port. It was written from the published
/// document and checks each invoice against it. How the real one behaves beyond that document is not known.
/// </summary>
internal sealed class PunjabSimulator : IAsyncDisposable
{
    private readonly ConcurrentQueue<string> _received = new();
    private readonly WebApplication _web;
    private long _lastNumber = 9_000_052_011_142_444_900;

    private PunjabSimulator(WebApplication web) => _web = web;

    /// <summary>What the simulator does with an invoice after it has received it.</summary>
    public enum Behaviour
    {
        /// <summary>Gives a number.</summary>
        Accept,

        /// <summary>Refuses it, with a reason.</summary>
        Refuse,

        /// <summary>Never answers.</summary>
        Hang,

        /// <summary>Closes the connection without an answer.</summary>
        HangUp,

        /// <summary>Answers something else.</summary>
        Babble,
    }

    public Uri Address => new(_web.Urls.First());

    public Behaviour Next { get; set; } = Behaviour.Accept;

    /// <summary>What it says instead of an answer.</summary>
    public string Nonsense { get; set; } = "<html>Internal error</html>";

    /// <summary>How long it takes for each answer.</summary>
    public TimeSpan Delay { get; set; }

    /// <summary>Whether it says that it works.</summary>
    public bool IsWorking { get; set; } = true;

    /// <summary>What it says when it works.</summary>
    public string Greeting { get; set; } = "Service is responding";

    /// <summary>Every invoice that arrived, also those without an answer.</summary>
    public string[] Received => [.. _received];

    /// <param name="address">A certain port, or any free one.</param>
    public static async Task<PunjabSimulator> StartAsync(Uri? address = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls(address?.ToString() ?? "http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var web = builder.Build();
        var simulator = new PunjabSimulator(web);
        web.MapGet("/api/IMSFiscal/get", () => simulator.IsWorking ? Results.Json(new[] { simulator.Greeting }) : Results.StatusCode(503));
        web.MapPost("/api/IMSFiscal/GetInvoiceNumberByModel", simulator.AnswerAsync);
        await web.StartAsync();
        return simulator;
    }

    /// <summary>Finds what in an invoice is not as in the published document.</summary>
    public static string? FindMistake(string json)
    {
        using var document = JsonDocument.Parse(json);
        var invoice = document.RootElement;
        var type = Number(invoice, "InvoiceType");
        var items = invoice.GetProperty("Items").EnumerateArray().ToArray();
        if (invoice.GetProperty("InvoiceNumber").GetString() != string.Empty) return "InvoiceNumber must be blank";
        if (Number(invoice, "POSID") <= 0) return "POSID";
        if (invoice.GetProperty("USIN").GetString() is not { Length: > 0 and <= 50 } own) return "USIN";
        if (!DateTime.TryParseExact(invoice.GetProperty("DateTime").GetString(), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) return "DateTime";
        if (Number(invoice, "PaymentMode") is < 1 or > 6) return "PaymentMode";
        if (type is not (1 or 2 or 3)) return "InvoiceType";
        if (type == 3 != (invoice.GetProperty("RefUSIN").GetString() is { Length: > 0 } reference && reference != own)) return "RefUSIN";
        if (items.Length == 0) return "Items";

        foreach (var item in items)
        {
            if (item.GetProperty("ItemCode").GetString() is not { Length: > 0 and <= 50 }) return "ItemCode";
            if (item.GetProperty("ItemName").GetString() is not { Length: > 0 and <= 150 }) return "ItemName";
            if (item.GetProperty("PCTCode").GetString() is not { Length: 8 }) return "PCTCode";
            if (Number(item, "InvoiceType") != type) return "InvoiceType of an item";
            if (item.GetProperty("RefUSIN").GetString() != invoice.GetProperty("RefUSIN").GetString()) return "RefUSIN of an item";
            if (Number(item, "Quantity") <= 0) return "Quantity";
            if (Number(item, "SaleValue") - Number(item, "Discount") + Number(item, "TaxCharged") + Number(item, "FurtherTax") != Number(item, "TotalAmount")) return "TotalAmount";
            if (Math.Abs(((Number(item, "SaleValue") - Number(item, "Discount")) * Number(item, "TaxRate") / 100) - Number(item, "TaxCharged")) > 0.01m) return "TaxCharged";
        }

        (string Total, string Part)[] sums =
        [
            ("TotalSaleValue", "SaleValue"), ("TotalTaxCharged", "TaxCharged"), ("TotalQuantity", "Quantity"), ("Discount", "Discount"),
            ("FurtherTax", "FurtherTax"), ("TotalBillAmount", "TotalAmount"),
        ];
        return sums.Where(s => Number(invoice, s.Total) != items.Sum(i => Number(i, s.Part))).Select(s => s.Total).FirstOrDefault();
    }

    public async ValueTask DisposeAsync()
    {
        using var now = new CancellationTokenSource(TimeSpan.Zero);
        await _web.StopAsync(now.Token);
        await _web.DisposeAsync();
    }

    private static decimal Number(JsonElement element, string name) => element.GetProperty(name).GetDecimal();

    private async Task AnswerAsync(HttpContext http)
    {
        using var reader = new StreamReader(http.Request.Body);
        var json = await reader.ReadToEndAsync(http.RequestAborted);
        var behaviour = Next;
        _received.Enqueue(json);
        await Task.Delay(behaviour == Behaviour.Hang ? Timeout.InfiniteTimeSpan : Delay, http.RequestAborted);

        var mistake = FindMistake(json);
        switch (behaviour)
        {
            case Behaviour.HangUp: http.Abort(); break;
            case Behaviour.Babble: await http.Response.WriteAsync(Nonsense, http.RequestAborted); break;
            case Behaviour.Accept when mistake is null:
                await http.Response.WriteAsJsonAsync(
                    new Dictionary<string, object?>
                    {
                        ["InvoiceNumber"] = $"{Interlocked.Increment(ref _lastNumber)}",
                        ["Code"] = "100",
                        ["Response"] = "Fiscal Invoice Number generated successfully.",
                        ["Errors"] = null,
                    },
                    http.RequestAborted);
                break;
            default:
                await http.Response.WriteAsJsonAsync(
                    new Dictionary<string, object?> { ["InvoiceNumber"] = "Not Available", ["Code"] = "401", ["Response"] = $"Wrong {mistake ?? "POSID"}", ["Errors"] = null }, http.RequestAborted);
                break;
        }
    }
}
