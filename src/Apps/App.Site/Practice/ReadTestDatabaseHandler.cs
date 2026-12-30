using Engine.Contracts.Security;
using Engine.Core.Taxes;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace App.Site.Practice;

/// <summary>Answers <see cref="ReadTestDatabase"/>.</summary>
/// <param name="test">Knows it.</param>
internal sealed class ReadTestDatabaseHandler(TestDatabase test) : QueryHandler<ReadTestDatabase, TestDatabaseInfo>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Everyone;

    /// <inheritdoc/>
    protected override Task<TestDatabaseInfo> HandleAsync(ReadTestDatabase query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        Task.FromResult(moment.Settings.Mode == OperatingMode.Test ? new TestDatabaseInfo(TestDatabaseState.Only, null, null) : test.Info);
}
