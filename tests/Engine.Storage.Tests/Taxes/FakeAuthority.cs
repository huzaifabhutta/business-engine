using System.Collections.Concurrent;
using Engine.Contracts.Tax;

namespace Engine.Storage.Tests.Taxes;

/// <summary>A tax authority that exists only here. Each test decides how it answers.</summary>
internal sealed class FakeAuthority : ITaxConnector
{
    private readonly ConcurrentQueue<TaxDocument> _received = new();
    private int _atWork;

    public string Authority => "SAMPLE";

    /// <summary>What arrived, in this order.</summary>
    public TaxDocument[] Received => [.. _received];

    public string[] Numbers => [.. _received.Select(d => d.InvoiceNumber)];

    /// <summary>The most invoices of one registration that were ever on their way together.</summary>
    public int MostAtOnce { get; private set; }

    public bool IsOn { get; set; } = true;

    public string? Gap { get; set; }

    /// <summary>What it answers. The first is a number.</summary>
    public Func<TaxDocument, CancellationToken, Task<TaxReply>> Answer { get; set; } = (document, _) => Task.FromResult(Accept(document));

    /// <summary>Every request in the order of writing. The request itself is only the position here.</summary>
    private List<TaxDocument> Written { get; } = [];

    public static TaxReply Accept(TaxDocument document) =>
        new(new TaxResult(TaxStatus.Issued, $"T-{document.InvoiceNumber}", $"qr:{document.InvoiceNumber}", null), "accepted");

    public string? FindGap(TaxDocument document) => Gap;

    public bool IsRegistration(string registration) => registration.All(char.IsAsciiDigit);

    public bool IsClassification(string classification) => classification.Length == 8 && classification.All(char.IsAsciiDigit);

    public TaxResult? Recognise(string taxNumber) =>
        taxNumber.StartsWith("T-", StringComparison.Ordinal) ? new TaxResult(TaxStatus.Issued, taxNumber, $"qr:{taxNumber}", null) : null;

    public Task<bool> IsReadyAsync(CancellationToken cancel) => Task.FromResult(IsOn);

    public string Write(TaxDocument document)
    {
        lock (Written)
        {
            Written.Add(document);
            return $"{Written.Count - 1}";
        }
    }

    public async Task<TaxReply> SendAsync(string request, CancellationToken cancel)
    {
        TaxDocument document;
        lock (Written) document = Written[int.Parse(request, System.Globalization.CultureInfo.InvariantCulture)];
        MostAtOnce = Math.Max(MostAtOnce, Interlocked.Increment(ref _atWork));
        _received.Enqueue(document);
        try
        {
            return await Answer(document, cancel);
        }
        finally
        {
            Interlocked.Decrement(ref _atWork);
        }
    }
}
