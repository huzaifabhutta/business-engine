using System.Reflection;
using Xunit.Sdk;
using Xunit.v3;

namespace Engine.Storage.Tests;

/// <summary>Runs a test on SQLite and on PostgreSQL.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class CombinatorialKindsAttribute : DataAttribute
{
    public override ValueTask<IReadOnlyCollection<ITheoryDataRow>> GetData(MethodInfo testMethod, DisposalTracker disposalTracker) =>
        ValueTask.FromResult<IReadOnlyCollection<ITheoryDataRow>>([.. Enum.GetValues<DatabaseKind>().Select(k => new TheoryDataRow<DatabaseKind>(k))]);

    public override bool SupportsDiscoveryEnumeration() => true;
}
