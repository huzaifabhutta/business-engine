using System.Runtime.InteropServices;
using App.Site.Logs;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace App.Site.Health;

/// <summary>Answers <see cref="ReadSupportReport"/>.</summary>
/// <param name="database">The file of the database.</param>
/// <param name="logs">Where the logs are.</param>
/// <param name="options">The clock and the disk.</param>
internal sealed class ReadSupportReportHandler(string database, string logs, SiteNodeOptions options) : QueryHandler<ReadSupportReport, SupportReport>
{
    /// <summary>What happened before is rarely the reason for a question of today.</summary>
    public static readonly TimeSpan Reach = TimeSpan.FromDays(7);

    private readonly DateTimeOffset _started = options.Time.GetUtcNow();

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageDevices;

    /// <inheritdoc/>
    protected override Task<SupportReport> HandleAsync(ReadSupportReport query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        Task.Run(() => new SupportReport(
            moment.Context.SiteId, ProgramVersion.Current, RuntimeInformation.OSDescription, _started, options.ReadFreeSpace(database), new FileInfo(database).Length,
            FaultReader.Read(logs, options.Time.GetUtcNow() - Reach, cancel)), cancel);
}
