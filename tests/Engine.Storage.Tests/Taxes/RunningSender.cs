using Engine.Contracts.Commands;
using Engine.Contracts.Tax;
using Engine.Runtime.Taxes;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Taxes;

/// <summary>A sender at work. Disposing it is what happens when the program stops.</summary>
internal sealed class RunningSender : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly Till _till;
    private readonly Task _work;

    public RunningSender(Till till, params ITaxConnector[] connectors)
        : this(till, till.Site.Engine, TimeSpan.FromSeconds(20), connectors)
    {
    }

    public RunningSender(Till till, TimeSpan answer, params ITaxConnector[] connectors)
        : this(till, till.Site.Engine, answer, connectors)
    {
    }

    public RunningSender(Till till, IEngine engine, params ITaxConnector[] connectors)
        : this(till, engine, TimeSpan.FromSeconds(20), connectors)
    {
    }

    private RunningSender(Till till, IEngine engine, TimeSpan answer, ITaxConnector[] connectors)
    {
        _till = till;
        var times = new TaxSenderTimes
        {
            Answer = answer,
            Ready = TimeSpan.FromMilliseconds(200),
            Pause = TimeSpan.FromMilliseconds(20),
            Stop = TimeSpan.FromMilliseconds(100),
        };
        var site = new TaxSenderSite(till.Site.Business, till.Site.Site, Guid.NewGuid(), new SystemIdSource(TimeProvider.System));
        _work = new TaxSender(till.Site.Database, engine, connectors, site, TimeProvider.System, times, Problems.Add)
            .RunAsync(() => Task.Delay(Timeout.Infinite, _stop.Token), _stop.Token);
    }

    public List<Exception> Problems { get; } = [];

    /// <summary>Waits until a document has a status, or a reason.</summary>
    public async Task<TaxResult> WaitAsync(Guid documentId, TaxStatus status, string? reason = null)
    {
        for (var i = 0; ; i++)
        {
            var result = await TaxedTill.ResultAsync(_till, documentId);
            if (result.Status == status && (reason is null || result.Message == reason)) return result;
            Assert.True(i < 500, $"It is still {result}. {string.Join(' ', Problems)}");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _work;
        _stop.Dispose();
    }
}
