using System.Collections.Concurrent;
using Engine.Contracts.Commands;
using Engine.Contracts.Tax;
using Engine.Core.Taxes;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>
/// Sends the waiting invoices of one site to the tax authority, for each registration one after the other. Nothing is ever sent twice
/// by itself: a request is saved before it goes out, and one without an answer is left to a person.
/// </summary>
/// <param name="database">The database of the site. Only read here.</param>
/// <param name="engine">Saves requests and answers.</param>
/// <param name="connectors">One for each authority that the program knows.</param>
/// <param name="site">The site, and the computer that sends.</param>
/// <param name="time">The clock.</param>
/// <param name="times">How long to wait.</param>
/// <param name="report">Writes down what went wrong.</param>
public sealed class TaxSender(
    IEngineDatabase database, IEngine engine, IReadOnlyList<ITaxConnector> connectors, TaxSenderSite site, TimeProvider time, TaxSenderTimes times,
    Action<Exception> report)
{
    private const int SavingAttempts = 5;

    // By registration, with the document that is on its way.
    private readonly ConcurrentDictionary<string, Guid> _sending = new(StringComparer.Ordinal);

    /// <summary>Sends until it is stopped.</summary>
    /// <param name="nextChange">Ends when something at the site changes, so that a new sale is sent at once.</param>
    /// <param name="stop">Stops. A request that is on its way still gets a short time.</param>
    /// <returns>A task that ends after stopping.</returns>
    public async Task RunAsync(Func<Task> nextChange, CancellationToken stop)
    {
        var lanes = new Dictionary<string, Task>(StringComparer.Ordinal);
        while (!stop.IsCancellationRequested)
        {
            // Taken before reading, so that no sale in between is missed.
            var (change, pause) = (nextChange(), Task.Delay(times.Pause, time, stop));
            try
            {
                await SettleAsync(stop).ConfigureAwait(false);
                foreach (var registration in await ReadRegistrationsAsync(stop).ConfigureAwait(false))
                {
                    if (!lanes.TryGetValue(registration, out var lane) || lane.IsCompleted) lanes[registration] = SendAllAsync(registration, stop);
                }
            }
            catch (Exception problem) when (problem is not OperationCanceledException)
            {
                report(problem);
                change = pause;
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                break;
            }

            await Task.WhenAny(change, pause).ConfigureAwait(false);
        }

        await Task.WhenAll(lanes.Values).ConfigureAwait(false);
    }

    /// <summary>Clears up what cannot be sent any more.</summary>
    private async Task SettleAsync(CancellationToken cancel)
    {
        var (unanswered, tests) = await ReadAsync(
            async (transaction, settings) => (
                await transaction.Tax.ReadUnansweredAsync(cancel).ConfigureAwait(false),
                settings.Mode == OperatingMode.Live ? await transaction.Tax.ReadWaitingTestsAsync(cancel).ConfigureAwait(false) : []),
            cancel).ConfigureAwait(false);

        // The program stopped, or failed, between sending and saving the answer.
        foreach (var documentId in unanswered.Where(d => !_sending.Values.Contains(d)))
            await SaveAsync(documentId, new TaxReply(new TaxResult(TaxStatus.Uncertain, null, null, TaxReasons.Interrupted), null)).ConfigureAwait(false);

        // Nobody needs a number for a sale that was only tried out.
        foreach (var documentId in tests.Except(unanswered))
            await SaveAsync(documentId, new TaxReply(new TaxResult(TaxStatus.NotRequired, null, null, null), null)).ConfigureAwait(false);
    }

    /// <summary>Finds the registrations that have something to send, and notes where one is missing.</summary>
    private async Task<IReadOnlyList<string>> ReadRegistrationsAsync(CancellationToken cancel)
    {
        var (submission, waiting) = await ReadAsync(
            async (transaction, settings) => (settings.Submission, await ReadNextAsync(transaction, settings, cancel).ConfigureAwait(false)), cancel).ConfigureAwait(false);
        foreach (var document in waiting.Where(w => submission?.Registrations.ContainsKey(w.StationCode) != true))
            await HoldAsync(document, TaxReasons.RegistrationMissing).ConfigureAwait(false);
        return [.. waiting.Select(w => submission?.Registrations.GetValueOrDefault(w.StationCode)).OfType<string>().Distinct(StringComparer.Ordinal)];
    }

    private async Task SendAllAsync(string registration, CancellationToken stop)
    {
        try
        {
            while (!stop.IsCancellationRequested && await SendNextAsync(registration, stop).ConfigureAwait(false))
            {
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // Nothing was sent yet, or its answer is unknown and cleared up at the next start.
        }
        catch (Exception problem) when (problem is not OperationCanceledException)
        {
            report(problem);
        }
        finally
        {
            _sending.TryRemove(registration, out _);
        }
    }

    /// <summary>Sends the oldest invoice of one registration.</summary>
    /// <returns>True if the next one can follow.</returns>
    private async Task<bool> SendNextAsync(string registration, CancellationToken stop)
    {
        var (next, document, authority) = await ReadAsync(
            async (transaction, settings) =>
            {
                var waiting = await ReadNextAsync(transaction, settings, stop).ConfigureAwait(false);
                var first = waiting.FirstOrDefault(w => settings.Submission?.Registrations.GetValueOrDefault(w.StationCode) == registration);
                return (first, first is null ? null : await TaxDocumentBuilder.BuildAsync(first.DocumentId, registration, settings, settings.Submission!, transaction, stop).ConfigureAwait(false),
                    settings.Authority.Code);
            },
            stop).ConfigureAwait(false);
        if (next is null) return false;

        var connector = connectors.FirstOrDefault(c => c.Authority == authority);
        if (connector is null) return await HoldAsync(next, TaxReasons.ConnectorMissing).ConfigureAwait(false);
        if (connector.FindGap(document!) is { } gap) return await HoldAsync(next, gap).ConfigureAwait(false);
        if (!await IsReadyAsync(connector, stop).ConfigureAwait(false)) return await HoldAsync(next, TaxReasons.ServiceOff).ConfigureAwait(false);

        var request = connector.Write(document!);
        _sending[registration] = next.DocumentId;
        try
        {
            if (!await engine.ExecuteAsync(new StartTaxRequest(next.DocumentId, registration, request), CreateContext(), stop).ConfigureAwait(false)) return false;
        }
        catch (CommandRefusedException refusal)
        {
            return await HoldAsync(next, refusal.Code).ConfigureAwait(false);
        }

        var reply = await SendAsync(connector, request, stop).ConfigureAwait(false);
        await SaveAsync(next.DocumentId, reply).ConfigureAwait(false);
        _sending.TryRemove(registration, out _);
        return reply.Result.Status != TaxStatus.Pending;
    }

    private async Task<bool> IsReadyAsync(ITaxConnector connector, CancellationToken stop)
    {
        using var limit = new CancellationTokenSource(times.Ready, time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, stop);
        try
        {
            return await connector.IsReadyAsync(either.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>From here on the authority may have it, so whatever goes wrong now is uncertain.</summary>
    private async Task<TaxReply> SendAsync(ITaxConnector connector, string request, CancellationToken stop)
    {
        using var limit = new CancellationTokenSource(times.Answer, time);
        using var stopping = stop.Register(() => limit.CancelAfter(times.Stop));
        try
        {
            return await connector.SendAsync(request, limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return new TaxReply(new TaxResult(TaxStatus.Uncertain, null, null, TaxReasons.NoAnswer), null);
        }
        catch (Exception problem)
        {
            report(problem);
            return new TaxReply(new TaxResult(TaxStatus.Uncertain, null, null, TaxReasons.AnswerUnclear), null);
        }
    }

    /// <summary>Notes what prevents sending, once.</summary>
    private async Task<bool> HoldAsync(WaitingDocument document, string reason)
    {
        if (document.Reason != reason)
            await SaveAsync(document.DocumentId, new TaxReply(new TaxResult(TaxStatus.Pending, null, null, reason), null)).ConfigureAwait(false);
        return false;
    }

    /// <summary>Saves an answer, even if the program is stopping. An answer that is lost would leave a person to find out.</summary>
    private async Task SaveAsync(Guid documentId, TaxReply reply)
    {
        var (command, context) = (new RecordTaxResult(documentId, reply.Result, reply.Text), CreateContext());
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await engine.ExecuteAsync(command, context, CancellationToken.None).ConfigureAwait(false);
                return;
            }
            catch (Exception problem) when (problem is not CommandRefusedException && attempt < SavingAttempts)
            {
                report(problem);
                await Task.Delay(TimeSpan.FromSeconds(1), time).ConfigureAwait(false);
            }
        }
    }

    private static Task<IReadOnlyList<WaitingDocument>> ReadNextAsync(IEngineTransaction transaction, SiteSettings settings, CancellationToken cancel) =>
        transaction.Tax.ReadNextAsync(settings.Mode == OperatingMode.Test, cancel);

    private async Task<T> ReadAsync<T>(Func<IEngineTransaction, SiteSettings, Task<T>> read, CancellationToken cancel)
    {
        var transaction = await database.BeginReadAsync(site.BusinessId, site.SiteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
                ?? throw new InvalidOperationException("The site has no settings.");
            return await read(transaction, settings).ConfigureAwait(false);
        }
    }

    // Nobody at the site sends these, so their audit entries have no person.
    private CommandContext CreateContext() => new(site.Ids.Create(), site.BusinessId, site.SiteId, site.NodeId, Guid.Empty, time.GetUtcNow());
}
