using Engine.Contracts.Queries;

namespace Modules.Restaurant.Tables;

/// <summary>The tables that are paid and still taken. Whoever paid first is first.</summary>
public sealed record ListPaidTables : IQuery<IReadOnlyList<PaidTable>>;
