using App.Printing;
using Engine.Contracts.Commands;
using Engine.Contracts.Jobs;
using Engine.Contracts.Receipts;
using Engine.Core.Taxes;
using Engine.Runtime;
using Engine.Runtime.Jobs;
using Engine.Runtime.Modules;
using Engine.Runtime.Storage;

namespace App.Site.Printing;

/// <summary>Reads what is to be printed, and saves how far it came.</summary>
/// <param name="database">The database of the site. Only read here.</param>
/// <param name="engine">Saves the state of jobs.</param>
/// <param name="modules">Know the words for the notes on receipts.</param>
/// <param name="site">The site, and the computer that prints.</param>
/// <param name="ids">Gives new IDs.</param>
/// <param name="time">The clock.</param>
/// <param name="nextChange">Ends at the next command at a site.</param>
internal sealed class PrintSource(
    IEngineDatabase database, IEngine engine, ModuleHost modules, PrintSite site, IIdSource ids, TimeProvider time,
    Func<Guid, Task> nextChange)
{
    /// <summary>Ends when something new may have to be printed. Take it before reading, so that nothing in between is missed.</summary>
    public Task NextChangeAsync() => nextChange(site.SiteId);

    /// <summary>Finds the oldest job for some destinations, with the time zone of the site, and whether it is only a test.</summary>
    public async Task<(JobInfo Job, TimeZoneInfo Zone, bool IsTest)?> FindJobAsync(IReadOnlyList<DestinationLink> links, IReadOnlySet<Guid> held, CancellationToken cancel)
    {
        if (links.Count == 0) return null;
        var transaction = await database.BeginReadAsync(site.BusinessId, site.SiteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var waiting = await transaction.Jobs.ReadWaitingAsync(links.Min(l => l.Since), cancel).ConfigureAwait(false);
            var next = waiting.FirstOrDefault(j => !held.Contains(j.JobId) && links.Any(l => l.Destination == j.Content.Destination && l.Since <= j.QueuedAt));
            if (next is null) return null;
            var isTest = (await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false))?.Mode == OperatingMode.Test;
            return (new JobInfo(next.JobId, next.Content, next.State, next.QueuedAt), (await ReadLookAsync(transaction, null, cancel).ConfigureAwait(false)).Zone, isTest);
        }
    }

    /// <summary>Reads how the receipts of the site look.</summary>
    public async Task<ReceiptLook> ReadLookAsync(Receipt receipt, PaperSize paper, CancellationToken cancel)
    {
        var transaction = await database.BeginReadAsync(site.BusinessId, site.SiteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var (zone, words, logo) = await ReadLookAsync(transaction, receipt.Language, cancel).ConfigureAwait(false);
            return new ReceiptLook(paper, zone, words, Logo.TryRead(logo));
        }
    }

    /// <summary>Reads the time on the wall of the site.</summary>
    public async Task<DateTimeOffset> ReadTimeAsync(CancellationToken cancel)
    {
        var transaction = await database.BeginReadAsync(site.BusinessId, site.SiteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
            return TimeZoneInfo.ConvertTime(time.GetUtcNow(), (await ReadLookAsync(transaction, null, cancel).ConfigureAwait(false)).Zone);
    }

    /// <summary>Saves how far a job is.</summary>
    /// <returns>False if it was already that far.</returns>
    public Task<bool> SaveAsync(Guid jobId, JobState state, CancellationToken cancel) => engine.ExecuteAsync(
        new RecordJobState(jobId, state), new CommandContext(ids.Create(), site.BusinessId, site.SiteId, site.NodeId, Guid.Empty, time.GetUtcNow()), cancel);

    private async Task<(TimeZoneInfo Zone, IReadOnlyDictionary<string, string> Words, string? Logo)> ReadLookAsync(
        IEngineTransaction transaction, string? language, CancellationToken cancel)
    {
        var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false) ?? throw new InvalidOperationException("The site has no settings.");
        return (settings.ToBusinessDay().TimeZone, modules.For(settings).Labels.ForScreens(language ?? settings.Language), settings.Receipt?.Logo);
    }
}
